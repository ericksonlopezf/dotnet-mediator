# Performance Principles & Low-Latency Architecture

This guide explains how `EricksonLopez.Mediator` achieves sub-nanosecond dispatch latency, zero managed heap allocations on hot paths, and Native AOT efficiency.

---

## 1. Zero-Allocation Struct Pipelines (`INext<TResponse>`)

Traditional mediator pipelines use delegate closures (`Func<Task<TResponse>>` or `RequestHandlerDelegate`), allocating 48–128 bytes on the managed heap per request.

Every request pipeline middleware in `EricksonLopez.Mediator` implements `where TNext : struct, INext<TResponse>`. Struct continuations are allocated directly on the call stack or stored in CPU registers, resulting in **0 B managed heap allocations**:

```csharp
public class TimingBehavior<TRequest, TResponse> : IPipelineBehavior<TRequest, TResponse>
{
    public async ValueTask<TResponse> Handle<TNext>(TRequest request, TNext next, CancellationToken cancellationToken)
        where TNext : struct, INext<TResponse> // Zero allocation: unboxed struct passed by value
    {
        // ...
        return await next.InvokeAsync().ConfigureAwait(false);
    }
}
```

### Best Practices
- Always constrain `TNext` with `where TNext : struct, INext<TResponse>` (or `where TNext : struct, INext` for notifications).
- Avoid boxing `next` into an interface variable inside the behavior.

---

## 2. Direct Value Method Invocation

The Roslyn source generator generates static method dispatchers that call concrete handler `Handle()` methods directly, completely bypassing `System.Reflection.MethodInfo.Invoke` and runtime boxing conversions.

For class requests, `mediator.Send(cmd)` achieves **0 B** managed heap allocations on the synchronous fast path (when the handler returns a synchronously completed `ValueTask<TResponse>` and all behaviors use unboxed `struct INext<TResponse>` continuations without heap-allocating state machines). For value-type struct commands and queries, invoke generic `mediator.SendCommand<TCommand, TResponse>(cmd)` or `mediator.SendQuery<TQuery, TResponse>(query)` directly to avoid boxing into `ICommand<TResponse>` or `IQuery<TResponse>` at the call site.

---

## 3. Handler & Behavior Lifetimes (`[ServiceLifetime]`)

By default, handlers and behaviors are registered with the DI lifetime passed to `AddEricksonLopezMediator(...)` (`Scoped` by default per ADR-037, or explicit `[ServiceLifetime]` overrides):

```csharp
// Stateless handlers: Register as Singleton to eliminate DI instantiation overhead
[ServiceLifetime(HandlerLifetime.Singleton)]
public class FastCalculationHandler : ICommandHandler<CalculateCommand, int>
{
    public ValueTask<int> Handle(CalculateCommand command, CancellationToken cancellationToken)
        => new(command.X + command.Y);
}
```

| Lifetime | When to Use | Memory Overhead |
|---|---|---|
| `Singleton` | Stateless handlers, pure computation, static caches, logging behaviors | **0 B** per request |
| `Scoped` | Handlers injecting `DbContext`, unit of work, tenant context | Managed by `IServiceScope` |
| `Transient` | Handlers with per-request transient state | Instantiated per dispatch |

---

## 4. Prefer `ValueTask<T>` Over `Task<T>`

All mediator handlers return `ValueTask<TResponse>`:
- If a result is immediately available or cached: `return ValueTask.FromResult(cachedValue);` or `return new ValueTask<TResponse>(value);`
- This avoids allocating a `Task<T>` reference object on the managed heap.

---

## 5. Native AOT Compilation (`Partial` Overall)

The core packages (`EricksonLopez.Mediator`, `EricksonLopez.Validation`, `EricksonLopez.Mediator.Caching`, `EricksonLopez.Mediator.OpenTelemetry`, `EricksonLopez.Mediator.RateLimiting`, `EricksonLopez.Mediator.Result`) contain **0 runtime reflection calls**, making them fully compatible with Native AOT publishing (`EX-AOT-PARTIAL` applies only to `EricksonLopez.Mediator.AspNetCore` Minimal API route binding and `AddMediatorFluentValidatorsFromAssembly` in `EricksonLopez.Mediator.FluentValidation`):

```xml
<PropertyGroup>
  <PublishAot>true</PublishAot>
</PropertyGroup>
```

When building under Native AOT:
- Source generator dispatch switches are compiled directly to native machine code jumps (`jmp` / `switch`).
- Struct pipeline invocations are fully inlined by RyuJIT.
- Startup time is instantaneous (0 assembly scanning, 0 runtime JIT compilation).
