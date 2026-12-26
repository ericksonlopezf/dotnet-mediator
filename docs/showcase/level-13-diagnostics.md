# Level 13: Diagnostics, SLO Telemetry, Multi-Company Cache Isolation & Coverage Gate

This level mirrors [`samples/EricksonLopez.Mediator.Samples/Levels/Level13_DiagnosticsAndCoverageGate.cs`](../../samples/EricksonLopez.Mediator.Samples/Levels/Level13_DiagnosticsAndCoverageGate.cs), covering Roslyn diagnostics (`ELM001`–`ELM015`), OpenTelemetry SLOs, multi-company cache key isolation, recursion guards, and static generator dispatch.

---

## 1. OpenTelemetry Distributed Tracing, SLOs & Notification Metrics

Configure `MediatorOpenTelemetryOptions` and `MediatorSloOptions` with `AddMediatorOpenTelemetry`:

```csharp
using EricksonLopez.Mediator.OpenTelemetry;

var sloOptions = new MediatorSloOptions
{
    MeterName = "EricksonLopez.Mediator.SloDemo",
    AvailabilityTarget = 0.9995,
    LatencyP95Ms = 150.0,
    LatencyP99Ms = 400.0
};

services.AddMediatorOpenTelemetry(options =>
{
    options.ActivitySourceName = "EricksonLopez.Mediator.SloDemo";
    options.RecordErrorDescriptions = false;
    options.Slo = sloOptions;
});
```

| Metric / Tag | Kind | Description |
|---|---|---|
| `mediator.requests.total` | `Counter<long>` | Total `Send` dispatches |
| `mediator.notifications.total` | `Counter<long>` | Total `Publish` dispatches via `OpenTelemetryNotificationBehavior` |
| `mediator.requests.failures` | `Counter<long>` | Failed dispatches (`IResultOutcome` failure or unhandled exception) |
| `mediator.request.duration` | `Histogram<double>` (`ms`) | Request duration in milliseconds |
| `mediator.slo.latency_p99_breached` | `Activity` Tag | Set to `true` when latency exceeds `MediatorSloOptions.LatencyP99Ms` |

---

## 2. Fail-Closed Multi-Company Cache Isolation

`TenantCacheKeyFormatter` and `TenantCompanyCacheKeyFormatter` enforce deterministic `tenant:{tid}:company:{cid}:{scope}:{key}` isolation and fail closed on missing identifiers, `Guid.Empty`, `:` delimiters, or cross-tenant escape prefixes. `CacheInvalidationPipelineBehavior` performs fail-safe post-commit eviction for `IInvalidateCacheRequest` and `IInvalidatesQueryCache`.

---

## 3. Recursion Depth Guard & Roslyn Diagnostics (`ELM001`–`ELM015`)

- `MaxRecursionDepthBehavior<TRequest, TResponse>` tracks `AsyncLocal<int>` depth in `MediatorRecursionContext` and throws `MediatorRecursionException` beyond `MaxDepth` (default `64`).
- `GeneratedMediator.SendCommandStatic`, `SendQueryStatic`, and `PublishStatic` expose compile-time static dispatch bridges to `StaticMediator`.
- Roslyn analyzers enforce `ELM001`–`ELM014` at build time, while `StaticMediator.Freeze()` enforces `ELM015` at runtime.
