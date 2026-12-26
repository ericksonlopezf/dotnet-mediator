# API Reference — EricksonLopez.Mediator & EricksonLopez.Validation

Canonical Microsoft Learn-style API reference covering the public surface across all 10 `src/` packages of the `dotnet-mediator` ecosystem (`EricksonLopez.Mediator.*`, `EricksonLopez.Validation`, and `EricksonLopez.Mediator.Generator`). Every entry conforms to the 12-section contract specification.

---

## `EricksonLopez.Mediator.ISender.SendCommand<TCommand, TResponse>`

### 1. Signature
```csharp
ValueTask<TResponse> SendCommand<TCommand, TResponse>(
    TCommand command,
    CancellationToken cancellationToken = default)
    where TCommand : ICommand<TResponse>;
```

### 2. Parameters
| Parameter | Type | Description | Invariants / Constraints | Default |
|---|---|---|---|---|
| `command` | `TCommand` | Concrete command implementing `ICommand<TResponse>`. | Cannot be `null` for reference types | None (required) |
| `cancellationToken` | `CancellationToken` | Cooperative cancellation token checked pre-flight and forwarded through behaviors and handler (`default`). | Cooperative cancellation token; checked before I/O or async waits | `default` (`CancellationToken.None`) |

### 3. Returns
`ValueTask<TResponse>` yielding the command handler result without allocating a `Task` on synchronous completions.

### 4. Exceptions & Failure Contracts
- Guard exceptions: `ArgumentNullException` if `command` is `null`; `OperationCanceledException` if `cancellationToken` is already cancelled; `MediatorValidationException` if compile-time `[ValidateRequest]` guards fail; `InvalidOperationException` (`ELM001`) if no handler is registered.
- Domain/operational failures: Prefer returning `Result` or `Result<T>` via `IResultFactory<TResponse>` / `IValidationFailureFactory<TResponse>`.

### 5. Remarks
Monomorphizes dispatch via `Unsafe.As` in `GeneratedMediator` without heap boxing even when `TCommand` is a `readonly struct`. Thread-safe within a single DI `AsyncServiceScope`.

### 6. Basic Example
```csharp
using System.Threading;
using EricksonLopez.Mediator;

var id = await sender.SendCommand<RegisterUserCommand, string>(
    new RegisterUserCommand("alice", "alice@example.com"),
    CancellationToken.None);
```

### 7. Advanced Example
```csharp
using System;
using System.Threading;
using EricksonLopez.Mediator;
using EricksonLopez.Result;

using var cts = new CancellationTokenSource(TimeSpan.FromSeconds(5));
Result<OrderSubmissionResult> res = await sender.SendCommand<SubmitOrderCommand, Result<OrderSubmissionResult>>(
    new SubmitOrderCommand("SKU-01", 2, "Alice Corp"),
    cts.Token);
```

### 8. Best Practices
- Prefer `SendCommand<TCommand, TResponse>` over `Send<TResponse>(ICommand<TResponse>)` whenever the concrete command type is known at compile time.

### 9. Performance Profile
`0 B` heap allocation on synchronous completion hot paths and struct commands (`Unsafe.As` monomorphization + `struct INext<TResponse>`).

### 10. Common Errors
- Passing an `IQuery<TResponse>` fails compilation (`CS0311`); use `SendQuery<TQuery, TResponse>` instead.

### 11. When to Use
All state-mutating CQRS write commands where the concrete command type is statically known.

### 12. When NOT to Use
Do not use for read-only queries (`SendQuery`), streaming (`CreateStream`), or polymorphic interface variables (`Send`).

---

## `EricksonLopez.Mediator.ISender.SendQuery<TQuery, TResponse>`

### 1. Signature
```csharp
ValueTask<TResponse> SendQuery<TQuery, TResponse>(
    TQuery query,
    CancellationToken cancellationToken = default)
    where TQuery : IQuery<TResponse>;
```

### 2. Parameters
| Parameter | Type | Description | Invariants / Constraints | Default |
|---|---|---|---|---|
| `query` | `TQuery` | Concrete query implementing `IQuery<TResponse>`. | Cannot be `null` for reference types | None (required) |
| `cancellationToken` | `CancellationToken` | Cooperative cancellation token checked pre-flight (`default`). | Cooperative cancellation token; checked before I/O or async waits | `default` (`CancellationToken.None`) |

### 3. Returns
`ValueTask<TResponse>` yielding the read projection or DTO without `Task` allocation on cache hits.

### 4. Exceptions & Failure Contracts
- Guard exceptions: `ArgumentNullException` if `query` is `null`; `OperationCanceledException` if cancelled; `InvalidOperationException` (`ELM001`) if unmapped.
- Expected failures: Return `Result<T>` for recoverable lookup or validation failures.

### 5. Remarks
Enforces CQRS read segregation at compile time and integrates directly with `CachingPipelineBehavior<TRequest, TResponse>`.

### 6. Basic Example
```csharp
using System;
using System.Threading;
using EricksonLopez.Mediator;

var user = await sender.SendQuery<GetUserByIdQuery, UserProfileDto?>(
    new GetUserByIdQuery(Guid.NewGuid()),
    CancellationToken.None);
```

### 7. Advanced Example
```csharp
using System.Threading;
using EricksonLopez.Mediator;
using EricksonLopez.Result;

Result<string> catalog = await sender.SendQuery<GetTenantCatalogQuery, Result<string>>(
    new GetTenantCatalogQuery("hardware"),
    CancellationToken.None);
```

### 8. Best Practices
- Keep `IQueryHandler<TQuery, TResponse>` implementations side-effect-free and non-tracking.

### 9. Performance Profile
`0 B` allocation on synchronous or cached `ValueTask<TResponse>` returns.

### 10. Common Errors
- Mutating state inside a query handler violates CQRS invariants and breaks caching assumptions.

### 11. When to Use
All idempotent read queries and DTO projections.

### 12. When NOT to Use
Do not use for state mutations (`SendCommand`) or unbounded record streams (`CreateStream`).

---

## `EricksonLopez.Mediator.ISender.Send<TResponse>`

### 1. Signature
```csharp
ValueTask<TResponse> Send<TResponse>(
    ICommand<TResponse> command,
    CancellationToken cancellationToken = default);

ValueTask<TResponse> Send<TResponse>(
    IQuery<TResponse> query,
    CancellationToken cancellationToken = default);
```

### 2. Parameters
| Parameter | Type | Description | Invariants / Constraints | Default |
|---|---|---|---|---|
| `command` / `query` | `ICommand<TResponse>` / `IQuery<TResponse>` | Polymorphic request instance; cannot be `null`. | Polymorphic request instance; cannot be `null` | None (required) |
| `cancellationToken` | `CancellationToken` | Cooperative cancellation token (`default`). | Cooperative cancellation token; checked before I/O or async waits | `default` (`CancellationToken.None`) |

### 3. Returns
`ValueTask<TResponse>` representing the asynchronous handler result.

### 4. Exceptions & Failure Contracts
- Guard exceptions: `ArgumentNullException`, `OperationCanceledException`, `MediatorValidationException`, or `InvalidOperationException` (`ELM001`).

### 5. Remarks
Routes via generated `switch (request)` pattern matching in `GeneratedMediator` without runtime reflection. Boxing occurs if a value-type struct is passed as an interface parameter.

### 6. Basic Example
```csharp
using System.Threading;
using EricksonLopez.Mediator;

var ok = await mediator.Send(new ProcessPaymentCommand("ACC-1", 100m), CancellationToken.None);
```

### 7. Advanced Example
```csharp
using System.Threading;
using System.Threading.Tasks;
using EricksonLopez.Mediator;

static ValueTask<TResponse> DispatchPolymorphic<TResponse>(
    ISender sender,
    ICommand<TResponse> command,
    CancellationToken ct)
    => sender.Send(command, ct);
```

### 8. Best Practices
- Use `SendCommand` / `SendQuery` for `readonly struct` requests to avoid interface boxing.

### 9. Performance Profile
`~21 ns` total dispatch latency with `0 B` allocation for reference-type commands/queries on synchronous paths.

### 10. Common Errors
- Passing a `struct` command to `Send` causes 24–48 B heap boxing; switch to `SendCommand<TCommand, TResponse>`.

### 11. When to Use
Polymorphic helpers, generic adapters, or standard class/record requests.

### 12. When NOT to Use
Avoid for `struct` requests in ultra-low-allocation loops; use `SendCommand` / `SendQuery` or `StaticMediator`.

---

## `EricksonLopez.Mediator.ISender.CreateStream<TResponse>`

### 1. Signature
```csharp
IAsyncEnumerable<TResponse> CreateStream<TResponse>(
    IStreamRequest<TResponse> request,
    CancellationToken cancellationToken = default);
```

### 2. Parameters
| Parameter | Type | Description | Invariants / Constraints | Default |
|---|---|---|---|---|
| `request` | `IStreamRequest<TResponse>` | Non-null stream request contract. | Non-null stream request contract | None (required) |
| `cancellationToken` | `CancellationToken` | Cancellation token checked pre-flight and linked via `[EnumeratorCancellation]`. | Cooperative cancellation token; checked before I/O or async waits | `default` (`CancellationToken.None`) |

### 3. Returns
`IAsyncEnumerable<TResponse>` streaming elements lazily as produced.

### 4. Exceptions & Failure Contracts
- Guard exceptions: `ArgumentNullException` if `request` is `null`; `OperationCanceledException` if cancelled; `InvalidOperationException` (`ELM009`) if unmapped.

### 5. Remarks
Dispatches directly to `IStreamRequestHandler<TRequest, TResponse>` via `GeneratedMediator` switch matching without buffering full collections.

### 6. Basic Example
```csharp
using System.Threading;
using EricksonLopez.Mediator;

await foreach (var value in sender.CreateStream(new NumberStreamQuery(5, 0), CancellationToken.None))
{
    System.Console.WriteLine(value);
}
```

### 7. Advanced Example
```csharp
using System;
using System.Threading;
using EricksonLopez.Mediator;

using var cts = new CancellationTokenSource(TimeSpan.FromSeconds(10));
await foreach (var item in sender.CreateStream(new NumberStreamQuery(100, 5), cts.Token).ConfigureAwait(false))
{
    if (item > 500) break;
}
```

### 8. Best Practices
- Annotate handler `CancellationToken` parameters with `[EnumeratorCancellation]`.

### 9. Performance Profile
Constant `O(1)` memory footprint per yielded item; avoids intermediate list allocations.

### 10. Common Errors
- Calling `.ToListAsync()` defeats streaming backpressure and buffers all elements in memory.

### 11. When to Use
Large exports, live feeds, and cursor-based progressive reads.

### 12. When NOT to Use
Single-row or small DTO queries (`SendQuery`).

---

## `EricksonLopez.Mediator.IPublisher.Publish<TNotification>`

### 1. Signature
```csharp
ValueTask Publish<TNotification>(
    TNotification notification,
    CancellationToken cancellationToken = default)
    where TNotification : INotification;
```

### 2. Parameters
| Parameter | Type | Description | Invariants / Constraints | Default |
|---|---|---|---|---|
| `notification` | `TNotification` | Non-null notification implementing `INotification`. | Non-null notification implementing `INotification` | None (required) |
| `cancellationToken` | `CancellationToken` | Cooperative cancellation token (`default`). | Cooperative cancellation token; checked before I/O or async waits | `default` (`CancellationToken.None`) |

### 3. Returns
`ValueTask` completing when all subscribers finish under the active `PublishStrategy`.

### 4. Exceptions & Failure Contracts
- Guard exceptions: `ArgumentNullException`, `OperationCanceledException`.
- Subscriber failures: `Sequential` fails fast; `SequentialAggregateExceptions` and `Parallel` collect failures into `NotificationHandlerAggregateException`.

### 5. Remarks
Honors `[PublishStrategy]` and `[NotificationOrder]` deterministically. Under `PublishStrategy.Parallel`, `GeneratedMediator` executes each handler in an isolated child `AsyncServiceScope`.

### 6. Basic Example
```csharp
using System;
using System.Threading;
using EricksonLopez.Mediator;

await publisher.Publish(new OrderPlacedDomainEvent(Guid.NewGuid(), 99.5m, "a@b.com"), CancellationToken.None);
```

### 7. Advanced Example
```csharp
using System;
using System.Threading;
using EricksonLopez.Mediator;

try
{
    await publisher.Publish(new CriticalSystemEvent("Node CPU > 95%"), CancellationToken.None);
}
catch (NotificationHandlerAggregateException aggEx)
{
    Console.WriteLine($"Captured {aggEx.HandlerExceptions.Count} handler failures.");
}
```

### 8. Best Practices
- Decorate critical audit notifications with `[PublishStrategy(PublishStrategy.SequentialAggregateExceptions)]` and order subscribers with `[NotificationOrder(int)]`.

### 9. Performance Profile
`0 B` loop allocation in `Sequential` mode (`GeneratedMediator` and `StaticMediator` array snapshots).

### 10. Common Errors
- Assuming `Parallel` shares a single scoped `DbContext`; each parallel handler receives its own isolated `AsyncServiceScope`.

### 11. When to Use
1-to-N domain events and decoupled side effects.

### 12. When NOT to Use
Do not use when a response value is required (`SendCommand`/`SendQuery`), or for durable cross-process delivery (`EricksonLopez.Outbox`).

---

## `EricksonLopez.Mediator.StaticMediator`

### 1. Signature
```csharp
public static class StaticMediator
{
    public static bool IsFrozen { get; }
    public static void Freeze();
    public static void RegisterCommandHandler<TCommand, TResponse>(ICommandHandler<TCommand, TResponse> handler) where TCommand : ICommand<TResponse>;
    public static void RegisterQueryHandler<TQuery, TResponse>(IQueryHandler<TQuery, TResponse> handler) where TQuery : IQuery<TResponse>;
    public static void RegisterNotificationHandler<TNotification>(INotificationHandler<TNotification> handler) where TNotification : INotification;
    public static ValueTask<TResponse> SendCommand<TCommand, TResponse>(TCommand command, CancellationToken cancellationToken = default) where TCommand : ICommand<TResponse>;
    public static ValueTask<TResponse> SendQuery<TQuery, TResponse>(TQuery query, CancellationToken cancellationToken = default) where TQuery : IQuery<TResponse>;
    public static ValueTask Publish<TNotification>(TNotification notification, CancellationToken cancellationToken = default) where TNotification : INotification;
    public static void Reset();
}
```

### 2. Parameters
| Parameter | Type | Description | Invariants / Constraints | Default |
|---|---|---|---|---|
| `handler` | `ICommandHandler<,>` / `IQueryHandler<,>` / `INotificationHandler<>` | Non-null singleton-lived handler instance registered before `Freeze()`. | Non-null singleton-lived handler instance registered before `Freeze()` | None (required) |
| `command` / `query` / `notification` | `TCommand` / `TQuery` / `TNotification` | Non-null message instance to dispatch. | Non-null message instance to dispatch | None (required) |
| `cancellationToken` | `CancellationToken` | Cooperative cancellation token checked pre-flight (`default`). | Cooperative cancellation token; checked before I/O or async waits | `default` (`CancellationToken.None`) |

### 3. Returns
`ValueTask<TResponse>` for commands/queries; `ValueTask` for `Publish`; `bool` for `IsFrozen`.

### 4. Exceptions & Failure Contracts
- Guard exceptions: `ArgumentNullException`, `OperationCanceledException`, `InvalidOperationException` (`ELM015` when registering after `Freeze()`, or missing handler).
- Analyzers: `ELM012` warns at compile time if a disposable or scoped-dependency handler is registered with `StaticMediator`.

### 5. Remarks
Thread-safe process-wide registry using `System.Threading.Lock` for mutations and lock-free `ConcurrentDictionary` / `object[]` snapshots for dispatch. Call `Freeze()` after startup bootstrap.

### 6. Basic Example
```csharp
using System.Threading;
using EricksonLopez.Mediator;

StaticMediator.Reset();
StaticMediator.RegisterCommandHandler(new ServerlessProcessCommandHandler());
StaticMediator.Freeze();
var res = await StaticMediator.SendCommand<ServerlessProcessCommand, string>(
    new ServerlessProcessCommand("ping"), CancellationToken.None);
```

### 7. Advanced Example
```csharp
using System.Threading;
using EricksonLopez.Mediator;

StaticMediator.Reset();
StaticMediator.RegisterNotificationHandler(new FirstOrderedSubscriber());
StaticMediator.RegisterNotificationHandler(new SecondOrderedSubscriber());
StaticMediator.Freeze();
await StaticMediator.Publish(new OrderedAuditNotification("Boot"), CancellationToken.None);
```

### 8. Best Practices
- Always call `StaticMediator.Freeze()` after startup registration in production and `StaticMediator.Reset()` in unit test teardown.

### 9. Performance Profile
Sub-microsecond lookup with `0 B` heap allocation during `Publish` and `SendCommand`/`SendQuery`.

### 10. Common Errors
- Registering handlers holding `DbContext` or `IDisposable` resources (`ELM012`), causing captive-dependency leaks.

### 11. When to Use
Serverless functions, embedded CLIs, and AOT microservices that do not allocate a DI container.

### 12. When NOT to Use
Multi-tenant web APIs needing scoped DI services and `IPipelineBehavior` chains (`IMediator`).

---

## `EricksonLopez.Mediator.Unit`

### 1. Signature
```csharp
public readonly struct Unit : IEquatable<Unit>, IComparable<Unit>, IComparable
{
    public static ref readonly Unit Value { get; }
    public int CompareTo(Unit other);
    public bool Equals(Unit other);
    public override string ToString();
    public static bool operator ==(Unit first, Unit second);
    public static bool operator !=(Unit first, Unit second);
    public static bool operator <(Unit left, Unit right);
    public static bool operator <=(Unit left, Unit right);
    public static bool operator >(Unit left, Unit right);
    public static bool operator >=(Unit left, Unit right);
}
```

### 2. Parameters
| Parameter | Type | Description | Invariants / Constraints | Default |
|---|---|---|---|---|
| `first`, `second`, `left`, `right`, `other` | `Unit` | Singleton void value operands. | Must satisfy contract type and state invariants | None (required) |

### 3. Returns
`Unit.Value` returns `ref readonly Unit`; comparison operators return `bool`; `CompareTo` returns `0`; `ToString()` returns `"()"`.

### 4. Exceptions & Failure Contracts
None; all operations are pure and total.

### 5. Remarks
Provided alongside `IRequest`, `IRequest<TResponse>`, `IRequestHandler<TRequest>`, and `IRequestHandler<TRequest, TResponse>` for MediatR compatibility.

### 6. Basic Example
```csharp
using System.Threading.Tasks;
using EricksonLopez.Mediator;

ValueTask<Unit> result = ValueTask.FromResult(Unit.Value);
```

### 7. Advanced Example
```csharp
using EricksonLopez.Mediator;

bool same = Unit.Value == new Unit() && Unit.Value <= new Unit();
```

### 8. Best Practices
- Use `Unit` for MediatR migration; prefer `ICommand<Result>` or `ICommand<bool>` in greenfield services.

### 9. Performance Profile
`0 B` heap allocation (`readonly struct` singleton).

### 10. Common Errors
- Returning `default(ValueTask<Unit>)` is equivalent to `Unit.Value`, but explicit `ValueTask.FromResult(Unit.Value)` improves clarity.

### 11. When to Use
Migrating `IRequest` handlers from MediatR.

### 12. When NOT to Use
Greenfield commands where `EricksonLopez.Result.Result` better models expected outcomes.

---

## `EricksonLopez.Mediator.Behaviors.MaxRecursionDepthBehavior<TRequest, TResponse>`

### 1. Signature
```csharp
public sealed class MaxRecursionDepthBehavior<TRequest, TResponse> : IPipelineBehavior<TRequest, TResponse>
{
    public const int DefaultMaxDepth = 64;
    public int MaxDepth { get; init; }
    public MaxRecursionDepthBehavior();
    public MaxRecursionDepthBehavior(int maxDepth);
    public ValueTask<TResponse> Handle<TNext>(TRequest request, TNext next, CancellationToken cancellationToken) where TNext : struct, INext<TResponse>;
}
```

### 2. Parameters
| Parameter | Type | Description | Invariants / Constraints | Default |
|---|---|---|---|---|
| `maxDepth` | `int` | Maximum allowed recursive dispatch depth; must be `> 0` (defaults to `DefaultMaxDepth = 64`). | Maximum allowed recursive dispatch depth; must be `> 0` (defaults to `DefaultMaxDepth = 64`) | `DefaultMaxDepth = 64` |
| `request` | `TRequest` | Inbound request instance. | Must satisfy contract type and state invariants | None (required) |
| `next` | `TNext` | Struct continuation (`where TNext : struct, INext<TResponse>`). | Must satisfy contract type and state invariants | None (required) |
| `cancellationToken` | `CancellationToken` | Checked pre-flight before depth increment. | Cooperative cancellation token; checked before I/O or async waits | None (required) |

### 3. Returns
`ValueTask<TResponse>` from the downstream pipeline.

### 4. Exceptions & Failure Contracts
- Guard exceptions: `ArgumentOutOfRangeException` if `maxDepth <= 0`; `OperationCanceledException` if cancelled; `MediatorRecursionException` (`ELM014`) when `MediatorRecursionContext.CurrentDepth >= MaxDepth`.

### 5. Remarks
Uses `MediatorRecursionContext` (`AsyncLocal<int>`) with a `try/finally` decrement so recursion tracking remains isolated across async tasks.

### 6. Basic Example
```csharp
using EricksonLopez.Mediator;
using EricksonLopez.Mediator.Behaviors;

[assembly: UseGlobalBehavior(typeof(MaxRecursionDepthBehavior<,>), order: -100)]
```

### 7. Advanced Example
```csharp
using System.Threading;
using EricksonLopez.Mediator.Behaviors;
using EricksonLopez.Mediator.Testing;

MediatorRecursionContext.Reset();
var guard = new MaxRecursionDepthBehavior<StaticPingCommand, string>(maxDepth: 4);
await guard.Handle(new StaticPingCommand("ok"), new DelegateNext<string>("OK"), CancellationToken.None);
```

### 8. Best Practices
- Register globally with a negative `order` (outermost) so cyclic command-to-command cascades fail fast before exhausting native stack memory.

### 9. Performance Profile
Single `AsyncLocal<int>` increment/decrement per dispatch; `0 B` managed heap allocation.

### 10. Common Errors
- Passing `maxDepth <= 0` throws `ArgumentOutOfRangeException`.

### 11. When to Use
Any system where handlers dispatch nested commands or queries via `ISender`.

### 12. When NOT to Use
Pipelines with strictly non-reentrant leaf handlers where static call graphs guarantee zero recursion.

---

## `EricksonLopez.Mediator.HealthChecks.MediatorHealthCheck`

### 1. Signature
```csharp
public sealed class MediatorHealthCheck : IHealthCheck
{
    public MediatorHealthCheck(ISender? sender = null);
    public Task<HealthCheckResult> CheckHealthAsync(HealthCheckContext context, CancellationToken cancellationToken = default);
}

public static class MediatorHealthCheckExtensions
{
    public static IServiceCollection AddMediatorHealthCheck(this IServiceCollection services);
}
```

### 2. Parameters
| Parameter | Type | Description | Invariants / Constraints | Default |
|---|---|---|---|---|
| `sender` | `ISender?` | Optional `ISender` resolved from DI (`null` yields `context.Registration?.FailureStatus ?? HealthStatus.Degraded`). | Optional; may be `null` | `null` |
| `context` | `HealthCheckContext` | ASP.NET Core health check execution context. | Must satisfy contract type and state invariants | None (required) |
| `services` | `IServiceCollection` | Service collection target for `AddMediatorHealthCheck()`. | Non-null reference required (`ArgumentNullException` if `null`) | None (required) |

### 3. Returns
`Task<HealthCheckResult>` (`Healthy` if `sender` is non-null; otherwise `Degraded` or configured `FailureStatus`).

### 4. Exceptions & Failure Contracts
`ArgumentNullException` if `services` is `null` in `AddMediatorHealthCheck`.

### 5. Remarks
Validates DI wiring of `ISender` without executing business handlers.

### 6. Basic Example
```csharp
using Microsoft.Extensions.DependencyInjection;

services.AddEricksonLopezMediator();
services.AddMediatorHealthCheck();
```

### 7. Advanced Example
```csharp
using EricksonLopez.Mediator.HealthChecks;
using Microsoft.Extensions.Diagnostics.HealthChecks;

var check = new MediatorHealthCheck(sender: null);
var result = await check.CheckHealthAsync(new HealthCheckContext());
```

### 8. Best Practices
- Call `AddMediatorHealthCheck()` after `AddEricksonLopezMediator()`.

### 9. Performance Profile
`0 B` allocation on healthy checks (`Task.FromResult` cached result).

### 10. Common Errors
- Registering `MediatorHealthCheck` without calling `AddEricksonLopezMediator()`, causing persistent `Degraded` health status.

### 11. When to Use
Kubernetes `/healthz` readiness probes and Aspire health checks.

### 12. When NOT to Use
Do not use to verify downstream database or broker connectivity (use dedicated store health checks).

---

## `EricksonLopez.Validation.IValidator<TRequest>` & `IValidationFailureFactory<TResponse>`

### 1. Signature
```csharp
public interface IValidator<in TRequest>
{
    ValueTask<ValidationResult> ValidateAsync(TRequest request, CancellationToken cancellationToken = default);
}

public interface IValidationFailureFactory<out TResponse>
{
    TResponse CreateFailure(ValidationResult validationResult);
}
```

### 2. Parameters
| Parameter | Type | Description | Invariants / Constraints | Default |
|---|---|---|---|---|
| `request` | `TRequest` | Request instance to validate. | Must satisfy contract type and state invariants | None (required) |
| `cancellationToken` | `CancellationToken` | Cooperative cancellation token (`default`). | Cooperative cancellation token; checked before I/O or async waits | `default` (`CancellationToken.None`) |
| `validationResult` | `ValidationResult` | Non-valid outcome containing one or more `ValidationFailure` entries. | Non-valid outcome containing one or more `ValidationFailure` entries | None (required) |

### 3. Returns
`ValueTask<ValidationResult>` for `ValidateAsync`; strongly typed `TResponse` for `CreateFailure`.

### 4. Exceptions & Failure Contracts
Implementations should return `ValidationResult.Failure(...)` for expected input violations rather than throwing exceptions.

### 5. Remarks
Pure BCL-only Native AOT contracts (`ADR-048`) with zero dependency on `FluentValidation` or `EricksonLopez.Result`.

### 6. Basic Example
```csharp
using System.Threading;
using System.Threading.Tasks;
using EricksonLopez.Validation;

public sealed class SimpleValidator : IValidator<string>
{
    public ValueTask<ValidationResult> ValidateAsync(string request, CancellationToken cancellationToken = default)
        => ValueTask.FromResult(string.IsNullOrWhiteSpace(request)
            ? ValidationResult.Failure(new ValidationFailure("Value", "Required."))
            : ValidationResult.Success);
}
```

### 7. Advanced Example
```csharp
using EricksonLopez.Result;
using EricksonLopez.Validation;

public sealed class CustomResultFactory : IValidationFailureFactory<Result<int>>
{
    public Result<int> CreateFailure(ValidationResult validationResult)
        => Result<int>.Failure(Error.Validation("Validation.Failed", validationResult.Failures[0].ErrorMessage));
}
```

### 8. Best Practices
- Keep domain/application validators dependent solely on `EricksonLopez.Validation` when avoiding third-party coupling.

### 9. Performance Profile
`0 B` allocation when returning `ValidationResult.Success` (`ValueTask<ValidationResult>`).

### 10. Common Errors
- Forgetting to register `AddMediatorValidationFailureFactory<TValue>()` or `AddEricksonLopezMediator()` for `Result<TValue>` responses.

### 11. When to Use
Clean Architecture Application layer validation contracts and AOT-safe pipeline short-circuiting.

### 12. When NOT to Use
Simple property-level null/range checks on DTOs where `[ValidateRequest]` attributes suffice.

---

## `EricksonLopez.Validation.ValidationResult` & `ValidationFailure`

### 1. Signature
```csharp
public readonly record struct ValidationFailure
{
    public ValidationFailure(string propertyName, string errorMessage, string? errorCode = null, object? attemptedValue = null);
    public string PropertyName { get; }
    public string ErrorMessage { get; }
    public string? ErrorCode { get; }
    public object? AttemptedValue { get; }
}

public readonly record struct ValidationResult
{
    public ValidationResult(IReadOnlyList<ValidationFailure> failures);
    public static ValidationResult Success { get; }
    public bool IsValid { get; }
    public IReadOnlyList<ValidationFailure> Failures { get; }
    public static ValidationResult Failure(params ValidationFailure[] failures);
    public static ValidationResult Failure(IReadOnlyList<ValidationFailure> failures);
}
```

### 2. Parameters
| Parameter | Type | Description | Invariants / Constraints | Default |
|---|---|---|---|---|
| `propertyName` | `string` | Property name (`string.Empty` for model-level failures); cannot be `null`. | Property name (`string.Empty` for model-level failures); cannot be `null` | None (required) |
| `errorMessage` | `string` | Human-readable error message; cannot be null or whitespace. | Human-readable error message; cannot be null or whitespace | None (required) |
| `errorCode` | `string?` | Optional machine-readable error code (`null`). | Optional; may be `null` | `null` |
| `attemptedValue` | `object?` | Optional attempted input value (`null`). | Optional; may be `null` | `null` |
| `failures` | `ValidationFailure[]` / `IReadOnlyList<ValidationFailure>` | Non-empty collection for `Failure(...)`; non-null for constructor. | Non-empty collection for `Failure(...)`; non-null for constructor | None (required) |

### 3. Returns
Immutable `ValidationFailure` or `ValidationResult` `readonly record struct` with structural equality over `Failures`.

### 4. Exceptions & Failure Contracts
- Guard exceptions: `ArgumentNullException` if `propertyName`, `errorMessage`, or `failures` is `null`; `ArgumentException` if `errorMessage` is whitespace or `Failure(...)` receives an empty collection.

### 5. Remarks
`default(ValidationResult)` equals `ValidationResult.Success` (`IsValid == true`, `Failures.Count == 0`).

### 6. Basic Example
```csharp
using EricksonLopez.Validation;

var ok = ValidationResult.Success;
var fail = ValidationResult.Failure(new ValidationFailure("Email", "Invalid email format.", "User.InvalidEmail"));
```

### 7. Advanced Example
```csharp
using System.Collections.Generic;
using EricksonLopez.Validation;

var list = new List<ValidationFailure>
{
    new("Sku", "SKU is required.", "Order.SkuRequired", ""),
    new("Quantity", "Quantity must be positive.", "Order.InvalidQty", 0)
};
ValidationResult combined = ValidationResult.Failure(list);
```

### 8. Best Practices
- Pass `ValidationResult.Success` on valid requests to avoid array allocations.

### 9. Performance Profile
`0 B` allocation on `ValidationResult.Success`; single defensive array copy on non-empty failures.

### 10. Common Errors
- Calling `ValidationResult.Failure()` with zero failures throws `ArgumentException`.

### 11. When to Use
All `EricksonLopez.Validation.IValidator<T>` implementations and error mappers.

### 12. When NOT to Use
Do not use as an application service return type; wrap into `EricksonLopez.Result.Result<T>` at the pipeline boundary.

---

## `EricksonLopez.Mediator.AspNetCore.MediatorEndpointRouteBuilderExtensions`

### 1. Signature
```csharp
[RequiresUnreferencedCode("Minimal API route delegate binding uses reflection in ASP.NET Core.")]
[RequiresDynamicCode("Minimal API route delegate generation requires dynamic code unless RequestDelegateGenerator is active.")]
public static RouteHandlerBuilder MapCommand<TCommand, TResponse>(this IEndpointRouteBuilder endpoints, string pattern) where TCommand : ICommand<TResponse>;

[RequiresUnreferencedCode("Minimal API route delegate binding uses reflection in ASP.NET Core.")]
[RequiresDynamicCode("Minimal API route delegate generation requires dynamic code unless RequestDelegateGenerator is active.")]
public static RouteHandlerBuilder MapCommand<TCommand, TResponse>(this IEndpointRouteBuilder endpoints, string pattern, string httpMethod) where TCommand : ICommand<TResponse>;

[RequiresUnreferencedCode("Minimal API route delegate binding uses reflection in ASP.NET Core.")]
[RequiresDynamicCode("Minimal API route delegate generation requires dynamic code unless RequestDelegateGenerator is active.")]
public static RouteHandlerBuilder MapQuery<TQuery, TResponse>(this IEndpointRouteBuilder endpoints, string pattern) where TQuery : IQuery<TResponse>;
```

### 2. Parameters
| Parameter | Type | Description | Invariants / Constraints | Default |
|---|---|---|---|---|
| `endpoints` | `IEndpointRouteBuilder` | Non-null ASP.NET Core route builder. | Non-null ASP.NET Core route builder | None (required) |
| `pattern` | `string` | Non-null URL route pattern (e.g., `"/api/orders"`). | Non-null URL route pattern (e.g., `"/api/orders"`) | None (required) |
| `httpMethod` | `string` | Non-null HTTP verb (`"POST"`, `"PUT"`, `"DELETE"`, etc.). | Non-null HTTP verb (`"POST"`, `"PUT"`, `"DELETE"`, etc.) | None (required) |

### 3. Returns
`RouteHandlerBuilder` for chaining authorization, OpenAPI metadata, or endpoint filters.

### 4. Exceptions & Failure Contracts
`ArgumentNullException` if `endpoints`, `pattern`, or `httpMethod` is `null`.

### 5. Remarks
Annotated `[RequiresUnreferencedCode]` and `[RequiresDynamicCode]` because ASP.NET Core Minimal API parameter binding uses reflection unless ASP.NET Core's `RequestDelegateGenerator` is enabled.

### 6. Basic Example
```csharp
using EricksonLopez.Mediator.AspNetCore;

app.MapCommand<TriggerAuditCommand, bool>("/api/audit");
app.MapQuery<CheckStatusQuery, string>("/api/status");
```

### 7. Advanced Example
```csharp
using EricksonLopez.Mediator.AspNetCore;
using Microsoft.AspNetCore.Builder;

app.MapCommand<TriggerAuditCommand, bool>("/api/audit", "PUT")
   .WithName("UpdateAudit")
   .RequireAuthorization();
```

### 8. Best Practices
- Use typed lambda endpoints (`app.MapPost(..., (TCommand cmd, ISender sender, CancellationToken ct) => ...)`) in strict Native AOT hosts.

### 9. Performance Profile
Zero-reflection mediator dispatch (`ISender.SendCommand` / `SendQuery`) once Minimal API route binding completes.

### 10. Common Errors
- Triggering `IL2026` / `IL3050` warnings when compiling with `<PublishAot>true</PublishAot>`.

### 11. When to Use
Rapid Minimal API exposure of CQRS commands and queries in JIT-hosted ASP.NET Core apps.

### 12. When NOT to Use
Pure Native AOT endpoints requiring zero `[RequiresUnreferencedCode]` suppression.

---

## `EricksonLopez.Mediator.Caching.CachingPipelineBehavior<TRequest, TResponse>` & `CacheInvalidationPipelineBehavior<TRequest, TResponse>`

### 1. Signature
```csharp
public sealed class CachingPipelineBehavior<TRequest, TResponse> : IPipelineBehavior<TRequest, TResponse>
{
    public CachingPipelineBehavior(ICacheProvider? cacheProvider = null, ITenantCacheContext? tenantContext = null);
    public ValueTask<TResponse> Handle<TNext>(TRequest request, TNext next, CancellationToken cancellationToken) where TNext : struct, INext<TResponse>;
}

public sealed class CacheInvalidationPipelineBehavior<TRequest, TResponse> : IPipelineBehavior<TRequest, TResponse>
{
    public CacheInvalidationPipelineBehavior(ICacheProvider? cacheProvider = null, ITenantCacheContext? tenantContext = null, Action<Exception, string>? onInvalidationFailure = null);
    public ValueTask<TResponse> Handle<TNext>(TRequest request, TNext next, CancellationToken cancellationToken) where TNext : struct, INext<TResponse>;
}

public static class CachingMediatorExtensions
{
    public static IServiceCollection AddMediatorCaching(this IServiceCollection services);
    public static IServiceCollection AddMediatorCacheInvalidation(this IServiceCollection services);
}
```

### 2. Parameters
| Parameter | Type | Description | Invariants / Constraints | Default |
|---|---|---|---|---|
| `cacheProvider` | `ICacheProvider?` | Optional cache provider (`null` passes through without caching/eviction). | Optional; may be `null` | `null` |
| `tenantContext` | `ITenantCacheContext?` | Optional tenant or `ITenantCompanyCacheContext` for key/prefix isolation. | Optional; may be `null` | `null` |
| `onInvalidationFailure` | `Action<Exception, string>?` | Optional diagnostic callback invoked when post-commit eviction encounters an error. | Optional; may be `null` | `null` |
| `services` | `IServiceCollection` | Service collection target for `AddMediatorCaching()` / `AddMediatorCacheInvalidation()`. | Non-null reference required (`ArgumentNullException` if `null`) | None (required) |

### 3. Returns
`ValueTask<TResponse>` (cached value on hit, or downstream handler result).

### 4. Exceptions & Failure Contracts
- `CachingPipelineBehavior` skips caching failed/uninitialized `IResultOutcome` responses; propagates `InvalidOperationException` if tenant/company key formatting fails closed.
- `CacheInvalidationPipelineBehavior` catches post-commit cache provider exceptions and caller post-commit cancellations so committed writes never fail due to cache outages.

### 5. Remarks
Supports `ICacheableRequest`, `[Cacheable(durationSeconds)]`, `IInvalidateCacheRequest`, and `IInvalidatesQueryCache`.

### 6. Basic Example
```csharp
using EricksonLopez.Mediator.Caching;

services.AddMediatorCaching();
services.AddMediatorCacheInvalidation();
```

### 7. Advanced Example
```csharp
using EricksonLopez.Mediator.Caching;

var invBehavior = new CacheInvalidationPipelineBehavior<RefreshTenantCatalogCommand, Result<bool>>(
    cacheProvider,
    tenantCompanyContext,
    onInvalidationFailure: (ex, prefix) => System.Console.WriteLine($"Evict failed for {prefix}: {ex.Message}"));
```

### 8. Best Practices
- Pair `CacheInvalidationPipelineBehavior` with `ITenantCompanyCacheContext` in multi-tenant, multi-company systems.

### 9. Performance Profile
O(1) cache lookup on hits; avoids downstream handler allocation and DB queries.

### 10. Common Errors
- Registering `ICacheProvider` without `ITenantCompanyCacheContext` when handlers expect company-scoped isolation.

### 11. When to Use
Read-heavy CQRS queries (`ICacheableRequest`) and write commands invalidating logical scopes (`IInvalidateCacheRequest`, `IInvalidatesQueryCache`).

### 12. When NOT to Use
Per-user ephemeral queries with unique parameters that yield near-zero cache hit ratios.

---

## `EricksonLopez.Mediator.Caching.TenantCacheKeyFormatter` & `TenantCompanyCacheKeyFormatter`

### 1. Signature
```csharp
public static class TenantCacheKeyFormatter
{
    public static string FormatQueryKey(string? tenantId, Type requestType, string cacheKey);
    public static string ScopeKey(string? tenantId, string rawKey);
}

public static class TenantCompanyCacheKeyFormatter
{
    public static string Format(string? tenantId, string? companyId, string scope, string key);
    public static string FormatQueryKey(string? tenantId, string? companyId, Type requestType, string cacheKey);
    public static string FormatPrefix(string? tenantId, string? companyId, string? scope = null);
}
```

### 2. Parameters
| Parameter | Type | Description | Invariants / Constraints | Default |
|---|---|---|---|---|
| `tenantId` | `string?` | Tenant identifier (fail-closed in `TenantCompanyCacheKeyFormatter`: cannot be null/whitespace/`Guid.Empty`/`:`/control chars). | Tenant identifier (fail-closed in `TenantCompanyCacheKeyFormatter`: cannot be null/whitespace/`Guid.Empty`/`:`/control chars) | None (required) |
| `companyId` | `string?` | Company identifier (fail-closed in `TenantCompanyCacheKeyFormatter`). | Optional; may be `null` | None (required) |
| `requestType` | `Type` | Non-null mediator request `Type`. | Non-null mediator request `Type` | None (required) |
| `scope` | `string` / `string?` | Logical cache scope (`"query"`, `"catalog"`, etc.). | Optional; may be `null` | `null` |
| `cacheKey` / `key` / `rawKey` | `string` | Entry key or raw prefix; non-null and non-whitespace where required. | Entry key or raw prefix; non-null and non-whitespace where required | None (required) |

### 3. Returns
Canonical formatted cache key or prefix string (`tenant:{tid}:company:{cid}:{scope}:{key}`).

### 4. Exceptions & Failure Contracts
- Guard exceptions: `ArgumentNullException`, `ArgumentException`, and `InvalidOperationException` on missing context, `Guid.Empty`, `:` delimiters, control characters, or cross-tenant escape prefixes.

### 5. Remarks
Uses `ReadOnlySpan<char>` trimming with zero intermediate string trim allocations.

### 6. Basic Example
```csharp
using EricksonLopez.Mediator.Caching;

string key = TenantCacheKeyFormatter.FormatQueryKey("t1", typeof(GetCachedCatalogQuery), "books");
string scoped = TenantCacheKeyFormatter.ScopeKey("t1", "catalog:books");
```

### 7. Advanced Example
```csharp
using EricksonLopez.Mediator.Caching;

string fullKey = TenantCompanyCacheKeyFormatter.Format("t1", "c1", "catalog", "books");
string queryKey = TenantCompanyCacheKeyFormatter.FormatQueryKey("t1", "c1", typeof(GetTenantCatalogQuery), "books");
string prefix = TenantCompanyCacheKeyFormatter.FormatPrefix("t1", "c1", "query");
```

### 8. Best Practices
- Always construct distributed cache keys and invalidation prefixes through these formatters rather than manual string interpolation.

### 9. Performance Profile
Single interpolated string allocation using `ReadOnlySpan<char>` validation.

### 10. Common Errors
- Passing `Guid.Empty.ToString()` as `tenantId` or `companyId` to `TenantCompanyCacheKeyFormatter`, which fails closed with `InvalidOperationException`.

### 11. When to Use
Any multi-tenant or multi-company cache key generation and prefix eviction.

### 12. When NOT to Use
Single-tenant non-isolated caches where `ICacheableRequest.CacheKey` suffices directly.

---

## `EricksonLopez.Mediator.FluentValidation.ValidationPipelineBehavior<TRequest, TResponse>` & `MediatorFluentValidationExtensions`

### 1. Signature
```csharp
public sealed class ValidationPipelineBehavior<TRequest, TResponse> : IPipelineBehavior<TRequest, TResponse>
{
    public ValidationPipelineBehavior(
        IEnumerable<FluentValidation.IValidator<TRequest>>? validators = null,
        IResultFactory<TResponse>? resultFactory = null,
        EricksonLopez.Validation.IValidationFailureFactory<TResponse>? validationFailureFactory = null,
        IEnumerable<EricksonLopez.Validation.IValidator<TRequest>>? contractValidators = null);

    public ValueTask<TResponse> Handle<TNext>(TRequest request, TNext next, CancellationToken cancellationToken) where TNext : struct, INext<TResponse>;
}

public static class MediatorFluentValidationExtensions
{
    public static IServiceCollection AddMediatorFluentValidation(this IServiceCollection services);
    [RequiresUnreferencedCode("Assembly scanning relies on dynamic reflection. Use AddMediatorFluentValidationValidator<TValidator, TRequest>() for Native AOT compatibility.")]
    public static IServiceCollection AddMediatorFluentValidatorsFromAssembly(this IServiceCollection services, Assembly assembly, ServiceLifetime lifetime = ServiceLifetime.Scoped);
    public static IServiceCollection AddMediatorFluentValidationValidator<TValidator, TRequest>(this IServiceCollection services, ServiceLifetime lifetime = ServiceLifetime.Scoped) where TValidator : class, FluentValidation.IValidator<TRequest>;
    public static IServiceCollection AddMediatorValidationValidator<TValidator, TRequest>(this IServiceCollection services, ServiceLifetime lifetime = ServiceLifetime.Scoped) where TValidator : class, EricksonLopez.Validation.IValidator<TRequest>;
    public static IServiceCollection AddMediatorValidationFailureFactory<TValue>(this IServiceCollection services);
}
```

### 2. Parameters
| Parameter | Type | Description | Invariants / Constraints | Default |
|---|---|---|---|---|
| `validators` | `IEnumerable<FluentValidation.IValidator<TRequest>>?` | Optional FluentValidation validators. | Optional; may be `null` | `null` |
| `resultFactory` | `IResultFactory<TResponse>?` | Optional `Error`-based failure factory. | Optional; may be `null` | `null` |
| `validationFailureFactory` | `IValidationFailureFactory<TResponse>?` | Optional `ValidationResult`-based failure factory. | Optional; may be `null` | `null` |
| `contractValidators` | `IEnumerable<EricksonLopez.Validation.IValidator<TRequest>>?` | Optional vendor-neutral `EricksonLopez.Validation` validators. | Optional; may be `null` | `null` |
| `services` | `IServiceCollection` | Non-null DI container builder. | Non-null DI container builder | None (required) |
| `assembly` | `Assembly` | Non-null assembly to scan (JIT only). | Non-null assembly to scan (JIT only) | None (required) |
| `lifetime` | `ServiceLifetime` | DI registration lifetime (`ServiceLifetime.Scoped` default). | Must satisfy contract type and state invariants | `ServiceLifetime.Scoped` |

### 3. Returns
`ValueTask<TResponse>` (either short-circuited failure response or downstream handler outcome).

### 4. Exceptions & Failure Contracts
- Short-circuit precedence: `IValidationFailureFactory<TResponse>` -> `IResultFactory<TResponse>` -> non-generic `Result.Failure` -> throws `FluentValidation.ValidationException`.
- Sensitive property names (`password`, `token`, `secret`, `apikey`, etc.) are redacted as `"[REDACTED]"` in mapped `Error` metadata.

### 5. Remarks
Executes validators sequentially to keep scoped `DbContext` instances thread-safe; performs zero runtime reflection (`MakeGenericType` / `Expression.Compile` removed in `v3.0.0`).

### 6. Basic Example
```csharp
using Microsoft.Extensions.DependencyInjection;

services.AddMediatorFluentValidation();
services.AddMediatorValidationValidator<CreateInvoiceContractValidator, CreateInvoiceV3Command>();
services.AddMediatorValidationFailureFactory<Guid>();
```

### 7. Advanced Example
```csharp
using EricksonLopez.Mediator.FluentValidation;
using EricksonLopez.Result;

var mapperError = validationResult.ToError();
var unified = fvValidationResult.ToUnifiedResult();
var factory = new ResultValidationFailureFactory<Guid>();
Result<Guid> failure = factory.CreateFailure(unified);
```

### 8. Best Practices
- Use `AddMediatorFluentValidationValidator` / `AddMediatorValidationValidator` and `AddMediatorValidationFailureFactory` in Native AOT deployments.

### 9. Performance Profile
Zero runtime reflection (`ADR-048`); zero allocation when no failures occur.

### 10. Common Errors
- Using `AddMediatorFluentValidatorsFromAssembly` in `<PublishAot>true</PublishAot>` projects triggers `IL2026`.

### 11. When to Use
Complex cross-property or async database-backed request validation.

### 12. When NOT to Use
Simple single-property null/range guards (`[ValidateRequest]` attributes).

---

## `EricksonLopez.Mediator.OpenTelemetry.OpenTelemetryBehavior<TRequest, TResponse>` & `OpenTelemetryNotificationBehavior<TNotification>`

### 1. Signature
```csharp
public sealed class OpenTelemetryBehavior<TRequest, TResponse> : IPipelineBehavior<TRequest, TResponse>
{
    public OpenTelemetryBehavior();
    public OpenTelemetryBehavior(MediatorOpenTelemetryOptions? options = null);
    public OpenTelemetryBehavior(MediatorSloOptions sloOptions);
    public OpenTelemetryBehavior(MediatorOpenTelemetryOptions options, MediatorSloOptions sloOptions);
    public ValueTask<TResponse> Handle<TNext>(TRequest request, TNext next, CancellationToken cancellationToken) where TNext : struct, INext<TResponse>;
}

public sealed class OpenTelemetryNotificationBehavior<TNotification> : INotificationBehavior<TNotification> where TNotification : INotification
{
    public ValueTask Handle<TNext>(TNotification notification, TNext next, CancellationToken cancellationToken) where TNext : struct, INext;
}

public static class ServiceCollectionExtensions
{
    public static IServiceCollection AddMediatorOpenTelemetry(this IServiceCollection services, Action<MediatorOpenTelemetryOptions>? configure = null);
}
```

### 2. Parameters
| Parameter | Type | Description | Invariants / Constraints | Default |
|---|---|---|---|---|
| `options` | `MediatorOpenTelemetryOptions?` | Activity source name, `EnrichActivity`, `Slo`, and `RecordErrorDescriptions` settings. | Optional; may be `null` | `null` |
| `sloOptions` | `MediatorSloOptions` | Non-null availability and latency SLO thresholds (`LatencyP99Ms` default `500.0`). | Non-null availability and latency SLO thresholds (`LatencyP99Ms` default `500.0`) | None (required) |
| `configure` | `Action<MediatorOpenTelemetryOptions>?` | Optional configuration callback in `AddMediatorOpenTelemetry`. | Optional; may be `null` | `null` |

### 3. Returns
`ValueTask<TResponse>` for `OpenTelemetryBehavior`; `ValueTask` for `OpenTelemetryNotificationBehavior`.

### 4. Exceptions & Failure Contracts
- Guard exceptions: `ArgumentNullException` if `sloOptions` or `services` is `null`; rethrows caller cancellations (`ActivityStatusCode.Unset`) and unhandled exceptions (`Activity.AddException` + `MediatorMetrics.RecordFailure`).
- Functional failures: Inspects `IResultOutcome.IsFailure` and sets `ActivityStatusCode.Error` plus `mediator.error.code`.

### 5. Remarks
Caches up to 256 `ActivitySource` instances and pre-caches `RequestName`, `RequestFullName`, and `ResponseFullName` per closed generic instantiation (`ADR-030`). `MediatorMetrics` emits under `MeterName = "EricksonLopez.Mediator"` with `MeterVersion = "2.0.0"` (preserved compile-time ABI constant across `3.0.0` packages).

### 6. Basic Example
```csharp
using EricksonLopez.Mediator.OpenTelemetry;

services.AddMediatorOpenTelemetry(options =>
{
    options.ActivitySourceName = "MyApp.Mediator";
    options.RecordErrorDescriptions = false;
});
```

### 7. Advanced Example
```csharp
using EricksonLopez.Mediator.OpenTelemetry;

var slo = new MediatorSloOptions { LatencyP99Ms = 250.0, AvailabilityTarget = 0.9995 };
var behavior = new OpenTelemetryBehavior<StaticPingCommand, string>(
    new MediatorOpenTelemetryOptions { ActivitySourceName = "MyApp.Slo", Slo = slo },
    slo);
```

### 8. Best Practices
- Set `RecordErrorDescriptions = false` in PII-sensitive environments so error messages are omitted from exported spans.

### 9. Performance Profile
`0 B` tracing overhead when no `ActivityListener` is attached; pre-cached metadata strings.

### 10. Common Errors
- Registering more than 256 distinct dynamic `ActivitySourceName` values falls back to `DefaultActivitySource`.

### 11. When to Use
Production distributed tracing and SLO latency monitoring across mediator requests and notifications.

### 12. When NOT to Use
Micro-benchmarks measuring raw dispatch overhead without telemetry listeners.

---

## `EricksonLopez.Mediator.RateLimiting.RateLimitingBehavior<TRequest, TResponse>`

### 1. Signature
```csharp
public sealed class RateLimitingBehavior<TRequest, TResponse> : IPipelineBehavior<TRequest, TResponse>
{
    public RateLimitingBehavior(RateLimiter? rateLimiter = null);
    public ValueTask<TResponse> Handle<TNext>(TRequest request, TNext next, CancellationToken cancellationToken) where TNext : struct, INext<TResponse>;
}

public sealed class RateLimitExceededException : Exception
{
    public TimeSpan? RetryAfter { get; }
    public RateLimitExceededException(string message, TimeSpan? retryAfter = null);
}

public static class RateLimitingMediatorExtensions
{
    public static IServiceCollection AddMediatorRateLimiting(this IServiceCollection services);
}
```

### 2. Parameters
| Parameter | Type | Description | Invariants / Constraints | Default |
|---|---|---|---|---|
| `rateLimiter` | `RateLimiter?` | Optional BCL `RateLimiter` (`null` passes through without throttling). | Optional; may be `null` | `null` |
| `message` | `string` | Rejection description. | Non-null reference required (`ArgumentNullException` if `null`) | None (required) |
| `retryAfter` | `TimeSpan?` | Optional retry delay metadata from `MetadataName.RetryAfter`. | Optional; may be `null` | `null` |

### 3. Returns
`ValueTask<TResponse>` after acquiring and deterministically disposing a 1-permit `RateLimitLease`.

### 4. Exceptions & Failure Contracts
Throws `RateLimitExceededException` with `RetryAfter` when `lease.IsAcquired` is `false`.

### 5. Remarks
Built exclusively on `System.Threading.RateLimiting` with 100% Native AOT compatibility.

### 6. Basic Example
```csharp
using EricksonLopez.Mediator.RateLimiting;

services.AddMediatorRateLimiting();
```

### 7. Advanced Example
```csharp
using System.Threading.RateLimiting;
using EricksonLopez.Mediator.RateLimiting;

using var limiter = new ConcurrencyLimiter(new ConcurrencyLimiterOptions { PermitLimit = 4, QueueLimit = 0 });
var behavior = new RateLimitingBehavior<GenerateReportCommand, string>(limiter);
```

### 8. Best Practices
- Configure bounded `QueueLimit` values and map `RateLimitExceededException.RetryAfter` to HTTP `429 Too Many Requests`.

### 9. Performance Profile
Single `AcquireAsync(1)` lease acquisition and deterministic `using` disposal.

### 10. Common Errors
- Registering `AddMediatorRateLimiting()` without registering a `RateLimiter` singleton silently bypasses throttling.

### 11. When to Use
In-process concurrency caps and per-operation burst throttling.

### 12. When NOT to Use
Cluster-wide distributed rate limiting across multiple nodes (use `EricksonLopez.RateLimiting`).

---

## `EricksonLopez.Mediator.Result.InputSafetyPipelineBehavior<TRequest, TResponse>` & `InputSafetyScanner`

### 1. Signature
```csharp
public interface IResultFactory<out TResponse>
{
    TResponse CreateFailure(Error error);
}

public sealed class InputSafetyPipelineBehavior<TRequest, TResponse> : IPipelineBehavior<TRequest, TResponse>
    where TRequest : notnull
{
    public InputSafetyPipelineBehavior(
        IResultFactory<TResponse>? resultFactory = null,
        Func<Type, bool>? shouldRecurse = null,
        int maxScanDepth = InputSafetyScanner.DefaultMaxScanDepth);

    public ValueTask<TResponse> Handle<TNext>(TRequest request, TNext next, CancellationToken cancellationToken) where TNext : struct, INext<TResponse>;
}

public static partial class InputSafetyScanner
{
    public const int DefaultMaxScanDepth = 4;
    public static bool TryFindUnsafeInput(object? value, out Error error, int maxDepth = DefaultMaxScanDepth, Func<Type, bool>? shouldRecurse = null);
    public static bool TryValidateString(string? value, out Error error);
    public static bool IsScalar(Type type);
}
```

### 2. Parameters
| Parameter | Type | Description | Invariants / Constraints | Default |
|---|---|---|---|---|
| `resultFactory` | `IResultFactory<TResponse>?` | Optional factory to return `Result<T>.Failure` without throwing. | Optional; may be `null` | `null` |
| `shouldRecurse` | `Func<Type, bool>?` | Optional predicate controlling nested object traversal. | Optional; may be `null` | `null` |
| `maxScanDepth` / `maxDepth` | `int` | Maximum graph recursion depth (`DefaultMaxScanDepth = 4`). | Maximum graph recursion depth (`DefaultMaxScanDepth = 4`) | None (required) |
| `value` | `object?` / `string?` | Root DTO or string to scan. | Optional; may be `null` | None (required) |
| `error` | `out Error` | Populated with `Input.ControlCharacters` or `Input.UnsafeMarkup` on violation. | Output variable assigned on completion | None (required) |

### 3. Returns
`ValueTask<TResponse>` (failure response or `next.InvokeAsync()`); `bool` for `TryFindUnsafeInput`, `TryValidateString`, and `IsScalar`.

### 4. Exceptions & Failure Contracts
- Short-circuits via `IResultFactory<TResponse>.CreateFailure(error)` or `Result.Failure(error)`; throws `MediatorValidationException` if neither applies.
- `ArgumentNullException` if `IsScalar(null!)` is called.

### 5. Remarks
Uses source-generated `[GeneratedRegex]` with a 1000 ms timeout and a `ReferenceEqualityComparer` visited set to guard against cyclic object graphs.

### 6. Basic Example
```csharp
using EricksonLopez.Mediator.Result;
using EricksonLopez.Result;

bool isBad = InputSafetyScanner.TryValidateString("<script>alert(1)</script>", out Error err);
```

### 7. Advanced Example
```csharp
using EricksonLopez.Mediator.Result;

var behavior = new InputSafetyPipelineBehavior<CreateInvoiceV3Command, Result<Guid>>(
    resultFactory,
    shouldRecurse: type => !InputSafetyScanner.IsScalar(type),
    maxScanDepth: InputSafetyScanner.DefaultMaxScanDepth);
```

### 8. Best Practices
- Pair with `IResultFactory<TResponse>` (emitted by `AddEricksonLopezMediator()`) so unsafe payloads return structured `Error` outcomes without exception overhead.

### 9. Performance Profile
Caches reflected public properties per `Type` in a static `ConcurrentDictionary`; `O(1)` lookup on cached scalar types.

### 10. Common Errors
- Expecting `InputSafetyScanner` to replace parameterized SQL or output HTML encoding; it is a defense-in-depth inbound boundary guard.

### 11. When to Use
Public APIs accepting arbitrary text payloads destined for persistence or web views.

### 12. When NOT to Use
Raw binary or intentional HTML CMS authoring endpoints where `<script>` or markup tags are legitimate (customize `shouldRecurse` or exclude those commands).

---

## `EricksonLopez.Mediator.Testing.FakeMediator`, `DelegateNext`, & `MediatorPipelineParityVerifier`

### 1. Signature
```csharp
public sealed class FakeMediator : IMediator
{
    public IReadOnlyList<object> ReceivedRequests { get; }
    public IReadOnlyList<object> ReceivedNotifications { get; }
    public FakeMediator SetupCommand<TCommand, TResponse>(Func<TCommand, TResponse> handler) where TCommand : ICommand<TResponse>;
    public FakeMediator SetupCommand<TCommand, TResponse>(Func<TCommand, CancellationToken, ValueTask<TResponse>> handler) where TCommand : ICommand<TResponse>;
    public FakeMediator SetupQuery<TQuery, TResponse>(Func<TQuery, TResponse> handler) where TQuery : IQuery<TResponse>;
    public FakeMediator SetupQuery<TQuery, TResponse>(Func<TQuery, CancellationToken, ValueTask<TResponse>> handler) where TQuery : IQuery<TResponse>;
    public FakeMediator SetupNotification<TNotification>(Action<TNotification> handler) where TNotification : INotification;
    public FakeMediator SetupNotification<TNotification>(Func<TNotification, CancellationToken, ValueTask> handler) where TNotification : INotification;
    public FakeMediator SetupStream<TRequest, TResponse>(Func<TRequest, CancellationToken, IAsyncEnumerable<TResponse>> handler) where TRequest : IStreamRequest<TResponse>;
    public IReadOnlyList<TRequest> ReceivedRequestsOf<TRequest>();
    public IReadOnlyList<TNotification> ReceivedNotificationsOf<TNotification>();
    public void ShouldHaveReceived<TRequest>();
    public void ShouldHaveReceived<TRequest>(Func<TRequest, bool> predicate);
    public void ShouldNotHaveReceived<TRequest>();
    public int ReceivedCount<TRequest>();
    public void Reset();
}

public static class MediatorPipelineParityVerifier
{
    public static void AssertParity(Assembly applicationAssembly, IServiceCollection services, IReadOnlyList<Type>? expectedOrderedOpenGenericBehaviors = null);
    public static void AssertGlobalBehaviorsMatchServiceRegistrations(Assembly applicationAssembly, IServiceCollection services, IReadOnlyList<Type>? expectedOrderedOpenGenericBehaviors = null);
}
```

### 2. Parameters
| Parameter | Type | Description | Invariants / Constraints | Default |
|---|---|---|---|---|
| `handler` | `Func<...>` / `Action<...>` | Non-null test callback delegate. | Non-null test callback delegate | None (required) |
| `predicate` | `Func<TRequest, bool>` | Non-null assertion filter for `ShouldHaveReceived`. | Non-null assertion filter for `ShouldHaveReceived` | None (required) |
| `applicationAssembly` | `Assembly` | Non-null assembly declaring `[UseGlobalBehavior]`. | Non-null assembly declaring `[UseGlobalBehavior]` | None (required) |
| `services` | `IServiceCollection` | Non-null service collection declaring open-generic `IPipelineBehavior<,>` descriptors. | Non-null service collection declaring open-generic `IPipelineBehavior<,>` descriptors | None (required) |
| `expectedOrderedOpenGenericBehaviors` | `IReadOnlyList<Type>?` | Optional expected ordered open-generic behavior sequence. | Optional; may be `null` | `null` |

### 3. Returns
`FakeMediator` returns `this` on `Setup*` methods; `AssertParity` returns `void` on pass.

### 4. Exceptions & Failure Contracts
- `FakeAssertionException` on failed `ShouldHaveReceived` / `ShouldNotHaveReceived` / `AssertParity` checks.
- `ArgumentNullException`, `OperationCanceledException`, `InvalidOperationException` (unconfigured handler in `FakeMediator` or uninitialized `default(DelegateNext)`).

### 5. Remarks
100% reflection-free test doubles compatible with Native AOT smoke tests.

### 6. Basic Example
```csharp
using System.Threading;
using EricksonLopez.Mediator.Testing;

var fake = new FakeMediator();
fake.SetupCommand<RegisterUserCommand, string>(c => $"USR_{c.Username}");
var id = await fake.SendCommand<RegisterUserCommand, string>(new RegisterUserCommand("alice", "a@b.com"), CancellationToken.None);
fake.ShouldHaveReceived<RegisterUserCommand>(c => c.Username == "alice");
```

### 7. Advanced Example
```csharp
using EricksonLopez.Mediator.Testing;

MediatorPipelineParityVerifier.AssertParity(
    typeof(Program).Assembly,
    services,
    expectedOrderedOpenGenericBehaviors: [typeof(RateLimitingBehavior<,>)]);
```

### 8. Best Practices
- Call `fake.Reset()` between tests if sharing fixtures, and include `MediatorPipelineParityVerifier.AssertParity` in architecture tests.

### 9. Performance Profile
In-memory `ConcurrentDictionary` / `ConcurrentQueue` storage with zero dynamic proxy generation.

### 10. Common Errors
- Invoking `new DelegateNext<string>()` via `default` without initializing a continuation throws `InvalidOperationException`.

### 11. When to Use
Unit tests for endpoints, application services, standalone behaviors (`DelegateNext`), and DI/attribute parity checks.

### 12. When NOT to Use
Never register `FakeMediator` in production `Program.cs` DI containers.

---

## `EricksonLopez.Mediator.Generator` (`GeneratedMediator` & `AddEricksonLopezMediator`)

### 1. Signature
```csharp
namespace Microsoft.Extensions.DependencyInjection
{
    public static class GeneratedMediatorExtensions
    {
        public static IServiceCollection AddEricksonLopezMediator(
            this IServiceCollection services,
            ServiceLifetime lifetime = ServiceLifetime.Scoped);
    }
}

namespace EricksonLopez.Mediator.Generated
{
    public sealed class GeneratedMediator : IMediator
    {
        public GeneratedMediator(IServiceProvider serviceProvider);
        public static ValueTask<TResponse> SendCommandStatic<TCommand, TResponse>(TCommand command, CancellationToken cancellationToken = default) where TCommand : ICommand<TResponse>;
        public static ValueTask<TResponse> SendQueryStatic<TQuery, TResponse>(TQuery query, CancellationToken cancellationToken = default) where TQuery : IQuery<TResponse>;
        public static ValueTask PublishStatic<TNotification>(TNotification notification, CancellationToken cancellationToken = default) where TNotification : INotification;
    }
}
```

### 2. Parameters
| Parameter | Type | Description | Invariants / Constraints | Default |
|---|---|---|---|---|
| `services` | `IServiceCollection` | Target DI container collection. | Non-null reference required (`ArgumentNullException` if `null`) | None (required) |
| `lifetime` | `ServiceLifetime` | Lifetime for `IMediator`, `ISender`, and `IPublisher` (`ServiceLifetime.Scoped` default per `ADR-037`). | Must satisfy contract type and state invariants | `ServiceLifetime.Scoped` |
| `serviceProvider` | `IServiceProvider` | Scoped or root service provider resolving handlers and behaviors. | Non-null reference required (`ArgumentNullException` if `null`) | None (required) |

### 3. Returns
`IServiceCollection` for fluent chaining; `ValueTask<TResponse>` / `ValueTask` for static dispatch methods.

### 4. Exceptions & Failure Contracts
Compile-time diagnostics `ELM001`–`ELM014` catch missing/duplicate handlers, bad signatures, open generic handlers, behavior order conflicts, captive static dependencies, mutable message contracts, and DI/attribute parity gaps before runtime.

### 5. Remarks
Reference `EricksonLopez.Mediator.Generator` with `OutputItemType="Analyzer" ReferenceOutputAssembly="false"`. Automatically emits `ResultFactory_*` when `EricksonLopez.Mediator.Result` is referenced and `ValidationFailureFactory_*` when `EricksonLopez.Validation` is referenced.

### 6. Basic Example
```csharp
using Microsoft.Extensions.DependencyInjection;

services.AddEricksonLopezMediator();
```

### 7. Advanced Example
```csharp
using System.Threading;
using EricksonLopez.Mediator.Generated;

string pong = await GeneratedMediator.SendCommandStatic<StaticPingCommand, string>(
    new StaticPingCommand("ok"),
    CancellationToken.None);
```

### 8. Best Practices
- Keep `AddEricksonLopezMediator()` at default `ServiceLifetime.Scoped` in web apps so handlers can safely inject scoped dependencies (`ADR-037`).

### 9. Performance Profile
O(1) incremental Roslyn caching (`EquatableArray<T>`); zero runtime reflection or assembly scanning.

### 10. Common Errors
- Referencing `EricksonLopez.Mediator.Generator` without `OutputItemType="Analyzer"` causes `AddEricksonLopezMediator` to be missing at compile time.

### 11. When to Use
Every project consuming `EricksonLopez.Mediator` with DI or compile-time diagnostics.

### 12. When NOT to Use
Do not reference runtime assemblies from `EricksonLopez.Mediator.Generator`; it is a `netstandard2.0` compile-time analyzer/generator only.
