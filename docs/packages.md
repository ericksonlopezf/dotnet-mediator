# Packages Overview — EricksonLopez.Mediator

`EricksonLopez.Mediator` is engineered as a modular suite of specialized packages. Each package adheres strictly to Single Responsibility and zero-allocation runtime paths. Native AOT compatibility varies by package — see individual entries for details.


---

## 1. `EricksonLopez.Mediator` (Core)
The foundational library providing core CQRS interfaces (`ISender`, `IPublisher`, `IMediator`, `ICommand<T>`, `IQuery<T>`, `INotification`, `IStreamRequest<T>`), handler contracts (`ICommandHandler`, `IQueryHandler`, `INotificationHandler`, `IStreamRequestHandler`), pipeline behavior contracts (`IPipelineBehavior`, `INotificationBehavior`), struct continuation tokens (`INext<T>`, `INext`), attributes, and the `StaticMediator` high-performance direct dispatcher.

- **TargetFramework**: `net10.0`
- **Dependencies**: `Microsoft.Extensions.DependencyInjection.Abstractions`, `Microsoft.Extensions.Diagnostics.HealthChecks.Abstractions`
- **AOT Readiness**: 100% Native AOT compatible (0 trim warnings)

```bash
dotnet add package EricksonLopez.Mediator
```

---

## 2. `EricksonLopez.Mediator.Generator` (Source Generator)
Roslyn Incremental Source Generator and Analyzer. Analyzes your project syntax trees at compile time to construct monomorphized switch dispatchers, generate `AddEricksonLopezMediator()` DI registration methods, and enforce architectural invariants via compiler diagnostics (`ELM001` through `ELM014`, paired with the `ELM015` runtime guard on `StaticMediator.Freeze()`).

- **TargetFramework**: `netstandard2.0` (Roslyn analyzer component)
- **Dependencies**: `Microsoft.CodeAnalysis.CSharp` (PrivateAssets=all)
- **AOT Readiness**: N/A (Build-time analyzer)

```xml
<PackageReference Include="EricksonLopez.Mediator.Generator" OutputItemType="Analyzer" ReferenceOutputAssembly="false" />
```

---

## 3. `EricksonLopez.Mediator.AspNetCore` (Minimal APIs)
Provides strongly-typed endpoint route mapping extensions for ASP.NET Core Minimal APIs (`MapCommand`, `MapQuery`), connecting HTTP endpoints directly to mediator dispatch without controller boilerplate.

- **TargetFramework**: `net10.0`
- **Dependencies**: `EricksonLopez.Mediator`, `Microsoft.AspNetCore.App` (FrameworkReference)
- **AOT Readiness**: ❌ Incompatible (`IsAotCompatible=false`, `EnableTrimAnalyzer=false`). All three public Minimal API extension methods (`MapCommand`, `MapQuery`) carry both `[RequiresUnreferencedCode]` and `[RequiresDynamicCode]`. Use typed Minimal API delegate lambdas injecting `ISender` in `PublishAot=true` applications.

```bash
dotnet add package EricksonLopez.Mediator.AspNetCore
```

---

## 4. `EricksonLopez.Mediator.OpenTelemetry` (Observability)
Zero-overhead distributed tracing and metrics integration. Emits OpenTelemetry `Activity` spans and `Meter` instruments with pre-cached type metadata, eliminating runtime reflection in telemetry hot paths.

- **TargetFramework**: `net10.0`
- **Dependencies**: `EricksonLopez.Mediator`, `OpenTelemetry.Api`, `Microsoft.Extensions.DependencyInjection.Abstractions`
- **AOT Readiness**: 100% Native AOT compatible

```bash
dotnet add package EricksonLopez.Mediator.OpenTelemetry
```

---

## 5. `EricksonLopez.Validation` (Vendor-Neutral Validation Contracts)
Vendor-neutral, BCL-only validation contract abstractions (`IValidator<in TRequest>`, `ValidationResult`, `ValidationFailure`, `IValidationFailureFactory<out TResponse>`) introduced under `ADR-048`. Enables Application layers and behaviors to validate commands/queries without taking a hard dependency on `FluentValidation` or reflection.

- **TargetFramework**: `net10.0`
- **Dependencies**: None (BCL-only)
- **AOT Readiness**: 100% Native AOT compatible (0 trim/AOT warnings)

```bash
dotnet add package EricksonLopez.Validation
```

---

## 6. `EricksonLopez.Mediator.RateLimiting` (Rate Limiting)
High-throughput in-process rate limiting pipeline behavior built directly on `System.Threading.RateLimiting`. Protects handlers against burst traffic and resource starvation.

- **TargetFramework**: `net10.0`
- **Dependencies**: `EricksonLopez.Mediator`, `System.Threading.RateLimiting`, `Microsoft.Extensions.DependencyInjection.Abstractions`
- **AOT Readiness**: 100% Native AOT compatible

```bash
dotnet add package EricksonLopez.Mediator.RateLimiting
```

---

## 7. `EricksonLopez.Mediator.Result` (Result Pattern Integration)
Provides `IResultFactory<TResponse>` bridging the mediator pipeline with `EricksonLopez.Result` for exception-free validation, failure propagation, and pipeline short-circuiting.

- **TargetFramework**: `net10.0`
- **Dependencies**: `EricksonLopez.Mediator`, `EricksonLopez.Result`
- **AOT Readiness**: 100% Native AOT compatible

```bash
dotnet add package EricksonLopez.Mediator.Result
```

---

## 8. `EricksonLopez.Mediator.Testing` (Unit Testing Double)
Provides the official `FakeMediator` test double and `DelegateNext` continuations. Allows unit tests to verify request dispatching, setup stub responses, and assert notifications without spinning up an `IServiceProvider`.

- **TargetFramework**: `net10.0`
- **Dependencies**: `EricksonLopez.Mediator`
- **AOT Readiness**: Test-only library

```bash
dotnet add package EricksonLopez.Mediator.Testing
```

---

## 9. `EricksonLopez.Mediator.FluentValidation` (FluentValidation Pipeline)
Zero-reflection FluentValidation and `EricksonLopez.Validation` contract integration (`ADR-048`). Provides `ValidationPipelineBehavior<TRequest, TResponse>`, `ResultValidationFailureFactory`, `ResultValidationFailureFactory<TValue>`, `ValidationErrorMapper`, and DI extensions (`AddMediatorFluentValidation()`, `AddMediatorFluentValidationValidator<TValidator, TRequest>()`, `AddMediatorValidationValidator<TValidator, TRequest>()`, `AddMediatorValidationFailureFactory<TValue>()`, `AddMediatorFluentValidatorsFromAssembly()`).

- **TargetFramework**: `net10.0`
- **Dependencies**: `EricksonLopez.Mediator`, `EricksonLopez.Mediator.Result`, `EricksonLopez.Result.FluentValidation`, `EricksonLopez.Validation`, `Microsoft.Extensions.DependencyInjection.Abstractions`
- **AOT Readiness**: ⚠️ Partial (`EX-AOT-PARTIAL`): `ValidationPipelineBehavior<TRequest, TResponse>`, `IValidationFailureFactory<TResponse>`, and explicit `AddMediatorFluentValidationValidator` / `AddMediatorValidationValidator` registrations are 100% Native AOT compatible (0 runtime reflection). Assembly scanning (`AddMediatorFluentValidatorsFromAssembly`) is explicitly annotated with `[RequiresUnreferencedCode]`.

```bash
dotnet add package EricksonLopez.Mediator.FluentValidation
```

---

## 10. `EricksonLopez.Mediator.Caching` (Response Caching Pipeline)
Transparent response caching and cache invalidation pipeline behavior for `EricksonLopez.Mediator`. Integrates directly with `EricksonLopez.Caching` to provide stampede-protected multi-tier caching (in-memory and distributed) with 100% Native AOT compatibility (ADR-038).

- **TargetFramework**: `net10.0`
- **Dependencies**: `EricksonLopez.Mediator`, `EricksonLopez.Caching`, `EricksonLopez.Result`
- **AOT Readiness**: ✅ 100% Native AOT compatible (0 trim warnings)

Key features:
- `ICacheableRequest`: Defines cache key, TTL, and cache options on query requests.
- `[Cacheable]`: Declarative attribute for automatic query result caching.
- `IInvalidateCacheRequest`: Evicts specific cache keys or key prefixes upon successful command execution.
- `CachingPipelineBehavior<TRequest, TResponse>`: Zero-allocation struct continuation middleware.

```bash
dotnet add package EricksonLopez.Mediator.Caching
```
