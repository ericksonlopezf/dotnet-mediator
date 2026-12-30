# Migration Guide: v2.0.0 to v3.0.0

This guide covers all breaking changes, removed packages, debuting subpackages, and architectural upgrades when migrating from `EricksonLopez.Mediator` **v2.0.0** to **v3.0.0**.

---

## 1. Summary of Breaking Changes

| ID | Package | Change | Action Required |
|---|---|---|---|
| **BC-008** | `EricksonLopez.Mediator.Generator` | Parallel notification scope isolation (`REM-05`) | Use thread-safe `Singleton` services or `PublishStrategy.Sequential`, and ensure `IServiceScopeFactory` is registered |
| **BC-009** | `EricksonLopez.Mediator` | `MaxRecursionDepthBehavior` default depth guard (`64`, `REM-03`) | Refactor deep cascades to iterative workflows or configure an explicit `maxDepth` |
| **BC-010** | `EricksonLopez.Mediator` | `StaticMediator.Freeze()` seals static registrations (`REM-04`) | Complete all `Register*Handler` calls before `StaticMediator.Freeze()`; call `Reset()` in test teardown |
| **BC-011** | `EricksonLopez.Mediator.Generator` | Default-enabled `Warning` analyzers `ELM012`, `ELM013`, and `ELM014` | Use `init`-only / `readonly record struct` contracts, DI-managed disposable handlers, and `[assembly: UseGlobalBehavior]` parity |
| **BC-012** | `EricksonLopez.Mediator.Generator` | Conditional `IResultFactory<T>` and `IValidationFailureFactory<T>` emission (`REM-10`) | Reference `EricksonLopez.Mediator.Result` / `EricksonLopez.Validation` explicitly |
| **BC-013** | `EricksonLopez.Mediator.FluentValidation` | Runtime reflection fallback removed & sequential validator execution (`ADR-048`) | Register `IValidationFailureFactory<TResponse>` / `IResultFactory<TResponse>` via `AddEricksonLopezMediator()` or `AddMediatorValidationFailureFactory<TValue>()` |
| **BC-014** | `EricksonLopez.Mediator.Result` / `FluentValidation` / `Caching` / `OpenTelemetry` | Transitive upgrade to `EricksonLopez.Result` `4.0.0` & `EricksonLopez.Result.FluentValidation` `4.0.0` | Upgrade to `EricksonLopez.Result` `4.0.0` and qualify `EricksonLopez.Mediator.Result.IResultFactory<TResponse>` when both namespaces are imported |
| **BC-015** | All runtime & testing packages | Pure `.NET 10 LTS` baseline (`net10.0`, dropping `net8.0` and `net9.0`) | Upgrade consuming projects to `net10.0` (`netstandard2.0` preserved on `EricksonLopez.Mediator.Generator`) |
| **BC-016** | `EricksonLopez.Mediator.Polly` | Package removed (`ADR-036`) | Migrate to `EricksonLopez.Resilience.Mediator` |
| **BC-017** | `EricksonLopez.Mediator.FluentValidation` | `ValidationPipelineBehavior` constructor changed from 2 to 4 optional parameters | Recompile all consumers and any reflection/activator invocations against `3.0.0` |
| **BC-018** | `EricksonLopez.Mediator.Caching` / `FluentValidation` | Upgraded `EricksonLopez.Caching` to `2.0.0` and `FluentValidation` to `12.2.0` | Implement `ICacheProvider.ExistsAsync` on custom providers and align `FluentValidation` to `12.2.0` |
| **BC-019** | `EricksonLopez.Mediator.AspNetCore` | Removed `IL2026` suppression and added `[RequiresDynamicCode]` (`IL3050`) on `MapCommand` / `MapQuery` | Use typed Minimal API delegate lambdas injecting `ISender` in Native AOT / trimmed apps |
| **BC-020** | `EricksonLopez.Mediator.OpenTelemetry` | `OpenTelemetryBehavior` maps `IResultOutcome.IsFailure` to `ActivityStatusCode.Error` and caller cancellation to `Unset` | Update trace assertions and SLO alerting for failed `Result` responses and canceled dispatches |
| **BC-021** | `EricksonLopez.Mediator.Testing` | Uninitialized `default(DelegateNext)` / `default(DelegateNext<TResponse>)` throws `InvalidOperationException` | Construct `DelegateNext` / `DelegateNext<TResponse>` with a callback or constant result |
| **BC-022** | `EricksonLopez.Mediator.Generator` | Public model records refactored from `INamedTypeSymbol` to symbol-free `string` properties (`REM-09`) | Update custom Roslyn generator drivers and test harnesses to symbol-free records and nullable `MediatorModel?` |

---

## 2. Removal of `EricksonLopez.Mediator.Polly` (`BC-016`, `ADR-036`)

`EricksonLopez.Mediator.Polly` (`PollyResilienceBehavior<TRequest, TResponse>`, `UseResiliencePipelineAttribute`, `MediatorPollyExtensions`) was deprecated in `v2.0.0` and **removed in `v3.0.0`** to eliminate direct `Polly.Core` coupling from the Application layer.

```csharp
// Before (v2.0.0)
using System;
using EricksonLopez.Mediator.Polly;
using Microsoft.Extensions.DependencyInjection;
using Polly;
using Polly.Retry;

services.AddMediatorPolly();
services.AddMediatorDefaultResiliencePipeline(builder =>
{
    builder.AddRetry(new RetryStrategyOptions { MaxRetryAttempts = 3 });
});

// After (v3.0.0)
using System;
using EricksonLopez.Resilience.DependencyInjection;
using EricksonLopez.Resilience.Extensions;
using EricksonLopez.Resilience.Mediator.Extensions;
using EricksonLopez.Resilience.Options;
using Microsoft.Extensions.DependencyInjection;

services.AddEricksonLopezResilience(options =>
{
    options.AddPolicy("default", builder =>
    {
        builder
            .AddTimeout(new TimeoutStrategyOptions { Timeout = TimeSpan.FromSeconds(30) })
            .AddResultRetry(opt => { opt.MaxRetryAttempts = 3; });
    });
});
services.AddResiliencePipelineBehavior();
```

---

## 3. Unified Validation Contract & Zero-Reflection `FluentValidation` (`BC-013`, `BC-017`, `ADR-048`)

`ValidationPipelineBehavior<TRequest, TResponse>` is now **100% reflection-free and Native AOT compatible** (`IsAotCompatible=true`).

1. **New Vendor-Neutral Contract Package (`EricksonLopez.Validation`)**:
   - `IValidator<in TRequest>` (`ValidateAsync`)
   - `ValidationResult` (`readonly record struct`)
   - `ValidationFailure` (`readonly record struct`)
   - `IValidationFailureFactory<out TResponse>` (`CreateFailure(ValidationResult)`)
2. **Reflection Fallback Removed (`BC-013`)**:
   - The `v2.0.0` runtime fallback (`typeof(Result<>).MakeGenericType(...)` + `Expression.Lambda(...).Compile()`) has been removed.
   - Validators now execute **sequentially** to protect shared scoped dependencies such as EF Core `DbContext`.
   - When validation fails and no `IValidationFailureFactory<TResponse>` or `IResultFactory<TResponse>` is registered for `TResponse` (except non-generic `EricksonLopez.Result.Result`), `ValidationPipelineBehavior` throws `FluentValidation.ValidationException`.
3. **Binary Constructor Signature Change (`BC-017`)**:
   - `ValidationPipelineBehavior<TRequest, TResponse>` constructor changed from 2 optional parameters to 4 optional parameters (`validators`, `resultFactory`, `validationFailureFactory`, `contractValidators`) without retaining the 2-parameter overload. Recompile all referencing assemblies.
4. **Source-Generated & Explicit Factory Registration**:
   - When referencing both `EricksonLopez.Validation` and `EricksonLopez.Result`, `AddEricksonLopezMediator()` emits compile-time `IValidationFailureFactory<T>` registrations automatically.
   - Without the source generator, register explicit factories:

```csharp
using EricksonLopez.Mediator.FluentValidation;
using Microsoft.Extensions.DependencyInjection;

services.AddMediatorFluentValidation();
services.AddMediatorValidationFailureFactory<OrderDto>();
```

---

## 4. Parallel Notification Scope Isolation (`BC-008`, `REM-05`)

When dispatching notifications marked with `[PublishStrategy(PublishStrategy.Parallel)]`, each generated handler now executes inside an isolated child `AsyncServiceScope` created via `IServiceScopeFactory.CreateAsyncScope()`.

- Ensure `IServiceScopeFactory` is available in your `IServiceProvider` (provided by `Microsoft.Extensions.DependencyInjection`).
- Move cross-handler shared state to thread-safe `Singleton` services, or switch to `[PublishStrategy(PublishStrategy.Sequential)]` if handlers must share a scoped unit of work.

---

## 5. Recursion Depth Guard & `StaticMediator.Freeze()` (`BC-009`, `BC-010`)

- **`MaxRecursionDepthBehavior<TRequest, TResponse>` (`BC-009`)**: Enforces a default maximum dispatch depth of `64` via `MediatorRecursionContext` (`AsyncLocal<int>`), throwing `MediatorRecursionException` on runaway recursion. Configure explicit bounds if deeper valid cascades are intentional.
- **`StaticMediator.Freeze()` (`BC-010`)**: Call `StaticMediator.Freeze()` after startup handler registration to lock static registries against runtime tampering (`InvalidOperationException` on subsequent `Register*Handler` calls). Invoke `StaticMediator.Reset()` in test teardown.

---

## 6. Default-Enabled Analyzers `ELM012`, `ELM013` & `ELM014` (`BC-011`)

- **`ELM012`**: Flags `IDisposable` / `IAsyncDisposable`, `DbContext`, or `[ServiceLifetime(HandlerLifetime.Scoped)]` handlers registered on `StaticMediator`. Resolve disposable or scoped handlers via DI (`IMediator`).
- **`ELM013`**: Flags non-`readonly` structs, mutable `{ get; set; }` properties, non-`readonly` fields, and mutable arrays/collections on CQRS contracts (`ICommand`, `IQuery`, `INotification`, `IStreamRequest`, `IRequest`). Use `init`-only setters, `IReadOnlyList<T>`, or positional `record` / `readonly record struct` contracts.
- **`ELM014`**: When compile-time `[assembly: UseGlobalBehavior(...)]` weaving is active, flags open-generic `IPipelineBehavior<,>` DI registrations (including `AddMediatorFluentValidation`, `AddMediatorCaching`, `AddMediatorCacheInvalidation`, `AddMediatorOpenTelemetry`, and `AddMediatorRateLimiting`) that lack a matching `[assembly: UseGlobalBehavior(...)]` attribute.

---

## 7. Upstream Ecosystem Upgrades (`BC-014`, `BC-018`)

- **`EricksonLopez.Result` `4.0.0` & `EricksonLopez.Result.FluentValidation` `4.0.0` (`BC-014`)**: `EricksonLopez.Mediator.Result`, `EricksonLopez.Mediator.FluentValidation`, `EricksonLopez.Mediator.Caching`, and `EricksonLopez.Mediator.OpenTelemetry` now depend on `EricksonLopez.Result` `4.0.0` (22 upstream breaking changes). Because `EricksonLopez.Result` `4.0.0` introduces `EricksonLopez.Result.IResultFactory<TSelf>`, qualify `global::EricksonLopez.Mediator.Result.IResultFactory<TResponse>` when both namespaces are imported.
- **`EricksonLopez.Caching` `2.0.0` & `FluentValidation` `12.2.0` (`BC-018`)**: `EricksonLopez.Mediator.Caching` depends on `EricksonLopez.Caching` `2.0.0` (9 upstream breaking changes, including `ICacheProvider.ExistsAsync`), and `EricksonLopez.Mediator.FluentValidation` upgrades `FluentValidation` to `12.2.0`.

---

## 8. Native AOT & OpenTelemetry Semantics (`BC-019`, `BC-020`)

- **ASP.NET Core Minimal APIs (`BC-019`)**: `MapCommand` and `MapQuery` in `EricksonLopez.Mediator.AspNetCore` now carry `[RequiresDynamicCode]` without `IL2026` suppression (`IsAotCompatible=false`), emitting `IL2026`/`IL3050` in Native AOT or trimmed builds. Map explicit typed Minimal API lambdas injecting `ISender` for zero-warning Native AOT apps.
- **OpenTelemetry Telemetry (`BC-020`)**: `OpenTelemetryBehavior<TRequest, TResponse>` now records `IResultOutcome` failures (`IsFailure == true`) with `ActivityStatusCode.Error`, `mediator.result.status = "error"`, `mediator.error.code`, and `MediatorMetrics.RecordFailure`. Caller-initiated `OperationCanceledException` sets `ActivityStatusCode.Unset` with `mediator.canceled = true`.

---

## 9. Testing, Generator Models & `.NET 10 LTS` Baseline (`BC-015`, `BC-021`, `BC-022`)

- **Pure `.NET 10 LTS` (`BC-015`)**: All runtime and testing packages target `net10.0` exclusively (`netstandard2.0` preserved on `EricksonLopez.Mediator.Generator`), dropping `net8.0` and `net9.0`.
- **`DelegateNext` Guard (`BC-021`)**: Calling `InvokeAsync()` on an uninitialized `default(DelegateNext)` or `default(DelegateNext<TResponse>)` now throws `InvalidOperationException` instead of `NullReferenceException`.
- **Generator Model Records (`BC-022`)**: Public generator model records (`MediatorModel`, `HandlerDefinition`, `NotificationDefinition`, `BehaviorDefinition`, `PropertyValidation`) now store symbol-free `string` identifiers instead of `INamedTypeSymbol` for incremental caching (`REM-09`), and `MediatorModelBuilder.Build` returns `MediatorModel?`.
