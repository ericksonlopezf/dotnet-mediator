# Migration Guide: Moving from MediatR to EricksonLopez.Mediator

## 1. Executive Summary
Migrating from MediatR to `EricksonLopez.Mediator` brings:
- **Zero-allocation** pipeline execution (from ~480 B per request down to 0 B).
- **10x - 40x higher throughput** and sub-nanosecond dispatch latency.
- Full **Native AOT compilation** and trimming safety.
- Separation of CQRS semantics (`ICommand<T>` vs `IQuery<T>`).

## 2. API Mapping Reference

| MediatR Construct | EricksonLopez.Mediator Equivalent | Key Difference |
|---|---|---|
| `IRequest<TResponse>` | `ICommand<TResponse>` / `IQuery<TResponse>` | Explicit CQRS semantic separation |
| `IRequestHandler<TReq, TRes>` | `ICommandHandler<TCmd, TRes>` / `IQueryHandler<TQry, TRes>` | Pure CQRS contracts |
| `INotification` | `INotification` | Identical publish-subscribe semantics |
| `INotificationHandler<T>` | `INotificationHandler<T>` | Sequential by default with parallel support |
| `IPipelineBehavior<TReq, TRes>` | `IPipelineBehavior<TReq, TRes>` | Uses `struct INext<TRes>` instead of `RequestHandlerDelegate<TRes>` |
| `services.AddMediatR(...)` | `services.AddEricksonLopezMediator()` | Zero assembly scanning; compile-time generated |

## 3. Step-by-Step Migration

### Step 1: Replace Package References
```xml
<!-- Remove -->
<PackageReference Include="MediatR" />

<!-- Add -->
<PackageReference Include="EricksonLopez.Mediator" />
<PackageReference Include="EricksonLopez.Mediator.Generator" OutputItemType="Analyzer" ReferenceOutputAssembly="false" />
```

### Step 2: Update Request & Handler Signatures
Change `Task<TResponse>` returns to `ValueTask<TResponse>` or `ValueTask<Result<TResponse>>`:

```csharp
// Before (MediatR)
public class GetOrderQuery : IRequest<OrderDto> { }
public class GetOrderHandler : IRequestHandler<GetOrderQuery, OrderDto>
{
    public Task<OrderDto> Handle(GetOrderQuery request, CancellationToken ct) => Task.FromResult(new OrderDto());
}

// After (EricksonLopez.Mediator)
public readonly record struct GetOrderQuery(Guid Id) : IQuery<Result<OrderDto>>;
public sealed class GetOrderHandler : IQueryHandler<GetOrderQuery, Result<OrderDto>>
{
    public ValueTask<Result<OrderDto>> Handle(GetOrderQuery query, CancellationToken ct) =>
        ValueTask.FromResult(Result<OrderDto>.Success(new OrderDto()));
}

public static class OrderQueryCaller
{
    public static async ValueTask<Result<OrderDto>> RunAsync(IMediator mediator, Guid id, CancellationToken ct)
    {
        // Use SendQuery / SendCommand to guarantee 0 B allocation when using value-type struct messages:
        return await mediator.SendQuery<GetOrderQuery, Result<OrderDto>>(new GetOrderQuery(id), ct);
    }
}
```

### Step 3: Register in Dependency Injection
```csharp
// Program.cs
builder.Services.AddEricksonLopezMediator();
```
