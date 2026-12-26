# Best Practices — EricksonLopez.Mediator

A reference guide for writing correct, performant, and maintainable code with `EricksonLopez.Mediator`.

---

## 1. CQRS Contract Design

### DO: Use strict ICommand / IQuery segregation

```csharp
// Correct: Explicit intent
public sealed record CreateOrderCommand(string CustomerId, decimal Total) : ICommand<OrderResult>;
public sealed record GetOrderByIdQuery(Guid OrderId) : IQuery<OrderDto?>;
```

### DON'T: Use ICommand for read operations

```csharp
// Wrong: Commands must mutate state, not read it
public sealed record GetUserCommand(Guid UserId) : ICommand<UserDto>; // BAD
```

---

## 2. Handler Design

### DO: Keep handlers focused on a single responsibility

```csharp
// Correct: Handler delegates cross-cutting concerns to behaviors
public sealed class CreateOrderCommandHandler : ICommandHandler<CreateOrderCommand, OrderResult>
{
    private readonly IOrderRepository _repo;

    public CreateOrderCommandHandler(IOrderRepository repo) => _repo = repo;

    public async ValueTask<OrderResult> Handle(CreateOrderCommand command, CancellationToken ct)
    {
        var order = Order.Create(command.CustomerId, command.Total);
        await _repo.AddAsync(order, ct);
        return new OrderResult(order.Id, "Created");
    }
}
```

### DON'T: Embed validation, logging, or retry logic inside handlers

Cross-cutting concerns belong in IPipelineBehavior<TRequest, TResponse> — not in the handler itself.

---

## 3. Pipeline Behavior Order

### DO: Assign explicit, unique order values

```csharp
[assembly: UseGlobalBehavior(typeof(OpenTelemetryBehavior<,>), order: 0)]    // Outermost (EricksonLopez.Mediator.OpenTelemetry)
[assembly: UseGlobalBehavior(typeof(LoggingBehavior<,>), order: 1)]          // Second
[assembly: UseGlobalBehavior(typeof(ValidationPipelineBehavior<,>), order: 2)] // Inner
```

Order semantics: **lower = outermost** (first to receive, last to return).

### DON'T: Duplicate order values

Two behaviors with the same order produce ELM008 and nondeterministic execution.

---

## 4. Struct Pipeline Constraints

### DO: Always constrain the TNext generic parameter

```csharp
public sealed class MyBehavior<TRequest, TResponse> : IPipelineBehavior<TRequest, TResponse>
{
    public async ValueTask<TResponse> Handle<TNext>(
        TRequest request, TNext next, CancellationToken cancellationToken)
        where TNext : struct, INext<TResponse> // <- REQUIRED for zero-allocation
    {
        // ...
        return await next.InvokeAsync().ConfigureAwait(false);
    }
}
```

### DON'T: Store TNext as an interface variable

```csharp
// Wrong: boxes the struct onto the heap
INext<TResponse> boxed = next; // BAD — defeats zero-allocation design
return await boxed.InvokeAsync();
```

---

## 5. Handler Lifetimes

### DO: Use Singleton for stateless handlers

```csharp
[ServiceLifetime(HandlerLifetime.Singleton)]
public sealed class StatelessCalculationHandler : ICommandHandler<CalculateCommand, int>
{
    // No instance state — safe for Singleton
    public ValueTask<int> Handle(CalculateCommand cmd, CancellationToken ct)
        => new(cmd.X + cmd.Y);
}
```

### DO: Use Scoped for handlers with DbContext dependencies

```csharp
[ServiceLifetime(HandlerLifetime.Scoped)]
public sealed class CreateProductHandler : ICommandHandler<CreateProductCommand, Guid>
{
    private readonly AppDbContext _db; // Scoped — correct per-request lifetime
    public CreateProductHandler(AppDbContext db) => _db = db;
    //...
}
```

---

## 6. Notification Design

### DO: Choose PublishStrategy deliberately

```csharp
// High-throughput fan-out: all handlers run concurrently
[PublishStrategy(PublishStrategy.Parallel)]
public sealed record OrderShippedEvent(Guid OrderId) : INotification;

// Critical path: collect all failures, never short-circuit
[PublishStrategy(PublishStrategy.SequentialAggregateExceptions)]
public sealed record PaymentFailedEvent(Guid OrderId) : INotification;
```

### DO: Handle NotificationHandlerAggregateException when using SequentialAggregateExceptions

```csharp
try
{
    await publisher.Publish(new PaymentFailedEvent(orderId), ct);
}
catch (NotificationHandlerAggregateException aggEx)
{
    foreach (var ex in aggEx.HandlerExceptions)
        logger.LogError(ex, "Notification handler failed.");
}
```

---

## 7. Validation

### DO: Apply [ValidateRequest] early, close to the request definition

```csharp
[ValidateRequest]
public sealed record CreateAccountCommand(
    [property: ValidateNotEmpty] string Username,
    [property: ValidateRegex(".+@.+")] string Email,
    [property: ValidateLength(8, 128)] string Password) : ICommand<bool>;
```

### DON'T: Mix [ValidateRequest] with IResultFactory<T> without null checks

If IResultFactory<TResponse> is not registered in DI, the behavior falls back to throwing MediatorValidationException. Always ensure the factory is registered or guard accordingly.

---

## 8. Testing

### DO: Use FakeMediator for service-level unit tests

```csharp
var fake = new FakeMediator();
fake.SetupCommand<PlaceOrderCommand, OrderResult>(cmd =>
    new OrderResult(Guid.NewGuid(), "Confirmed"));

var service = new CheckoutService(fake);
await service.CheckoutAsync(new CartDto());

fake.ShouldHaveReceived<PlaceOrderCommand>(c => c.CustomerId == "CUST-001");
```

### DO: Use DelegateNext<T> for isolated behavior unit tests

```csharp
var behavior = new ValidationPipelineBehavior<CreateUserCommand, bool>();
var next = new DelegateNext<bool>(true); // constant result stub
var request = new CreateUserCommand("alice", "alice@example.com");

var result = await behavior.Handle(request, next, CancellationToken.None);
Assert.True(result);
```

---

## 9. StaticMediator

### DO: Isolate test collections and call Reset() between test cases when using StaticMediator

Because `StaticMediator` maintains process-wide static state, concurrent test runners executing parallel test classes can cause state collisions or race conditions. Always isolate test classes that call `StaticMediator.Reset()` using an xUnit test collection:

```csharp
[Collection("StaticMediator")]
public sealed class MyStaticMediatorTests : IDisposable
{
    public MyStaticMediatorTests() => StaticMediator.Reset();
    public void Dispose() => StaticMediator.Reset();

    [Fact]
    public async Task Test_Serverless_Handler()
    {
        StaticMediator.RegisterCommandHandler(new MyHandler());
        var result = await StaticMediator.SendCommand<MyCommand, MyResult>(new MyCommand());
        Assert.NotNull(result);
    }
}
```

### DO: Invoke StaticMediator.Freeze() after application startup

In high-performance microservices and serverless functions using `StaticMediator`, invoke `StaticMediator.Freeze()` after registering all static handlers during startup. Freezing seals the internal handler dictionaries and causes any subsequent tampering or hijacking attempts (`BREAK-002`, `BREAK-011`) to immediately throw `InvalidOperationException`.

```csharp
// Program.cs startup:
StaticMediator.RegisterCommandHandler(new FastOrderCommandHandler());
StaticMediator.RegisterQueryHandler(new FastOrderQueryHandler());
StaticMediator.Freeze(); // Registry is now immutable
```

### DO: Obey Analyzer ELM012 for Scoped and Disposable Dependencies

Never register handlers in `StaticMediator` that implement `IDisposable`/`IAsyncDisposable` or inject scoped dependencies like EF Core `DbContext`. StaticMediator retains handlers as process-wide singletons without disposal lifecycles. Analyzer `ELM012` will flag this at build time.

### DON'T: Use StaticMediator in DI-enabled environments

StaticMediator bypasses scoped lifetime, DbContext management, and IServiceProvider. For DI environments, inject IMediator, ISender, or IPublisher.

---

## 10. Native AOT

### DO: Publish with PublishAot=true and test before deployment

```xml
<PropertyGroup>
  <PublishAot>true</PublishAot>
</PropertyGroup>
```

### DON'T: Add any runtime reflection inside handlers or behaviors

Any call to Type.GetType(), Assembly.GetTypes(), Activator.CreateInstance(), or MakeGenericMethod() inside a handler or behavior will fail under Native AOT trimming.

---

## 11. Recursive Dispatch and Stack Safety

### DO: Protect pipelines with MaxRecursionDepthBehavior

Add `MaxRecursionDepthBehavior<TRequest, TResponse>` to your pipeline to automatically trap runaway recursive dispatches before they exhaust the native thread stack:

```csharp
using EricksonLopez.Mediator.Behaviors;

[assembly: UseGlobalBehavior(typeof(MaxRecursionDepthBehavior<,>), order: 0)]
```

When recursion depth exceeds the configured limit (default: 64), `MediatorRecursionException` is thrown cleanly without terminating the process.

### DO: Yield execution (`await Task.Yield()`) during deep recursive dispatch

Synchronous completions (such as pure `ValueTask<T>(result)`) executing in deeply recursive self-dispatching chains consume native call stack frames on the calling thread. If recursion depth exceeds the call stack budget (typically ~1,000 synchronous frames on x64), a fatal `StackOverflowException` occurs.

Break synchronous execution chains by yielding to the asynchronous thread pool:

```csharp
public async ValueTask<int> Handle(RecursiveCommand cmd, CancellationToken ct)
{
    if (cmd.Remaining <= 0) return 0;

    // Yield native stack frame to prevent stack exhaustion on deep recursion
    await Task.Yield();
    return await _mediator.Send(cmd with { Remaining = cmd.Remaining - 1 }, ct);
}
```

### DON'T: Execute unbounded synchronous recursive loops inside handlers or FakeMediator setups

Favor iterative loops or explicit asynchronous yielding rather than direct synchronous self-recursion.
