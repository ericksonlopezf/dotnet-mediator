# Changelog

All notable changes to this project will be documented in this file.

The format is based on [Keep a Changelog](https://keepachangelog.com/en/1.1.0/),
and this project adheres to [Semantic Versioning](https://semver.org/spec/v2.0.0.html).

## [Unreleased]

## [3.0.0] - 2026-12-27
### Added
- **Debuting Package `EricksonLopez.Validation` (`ADR-048`):** Added BCL-only, Native AOT-compatible validation contracts (`IValidator<in TRequest>`, `ValidationResult`, `ValidationFailure`, `IValidationFailureFactory<out TResponse>`) decoupled from `FluentValidation`.
- **Debuting NuGet Release `EricksonLopez.Mediator.Caching`:** Published `EricksonLopez.Mediator.Caching` with `CachingPipelineBehavior<TRequest, TResponse>`, `CacheInvalidationPipelineBehavior<TRequest, TResponse>`, `IInvalidatesQueryCache`, `ITenantCacheContext`, `ITenantCompanyCacheContext`, `TenantCacheKeyFormatter`, `TenantCompanyCacheKeyFormatter`, and `AddMediatorCacheInvalidation()`.
- **`DependencyInjectionGenerator` `IValidationFailureFactory<T>` Emission (`ADR-048`):** Emits compile-time `ValidationFailureFactory` implementations for `Result` and `Result<T>` responses when `EricksonLopez.Validation` and `EricksonLopez.Result` are referenced.
- **`ResultValidationFailureFactory` & `ValidationErrorMapper`:** Added `ResultValidationFailureFactory`, `ResultValidationFailureFactory<TValue>`, `ValidationErrorMapper`, `AddMediatorValidationValidator<TValidator, TRequest>()`, and `AddMediatorValidationFailureFactory<TValue>()` in `EricksonLopez.Mediator.FluentValidation`.
- **`InputSafetyScanner` & `InputSafetyPipelineBehavior<TRequest, TResponse>`:** Added control-character and markup-injection guardrails in `EricksonLopez.Mediator.Result`.
- **`MediatorRecursionContext` & `MaxRecursionDepthBehavior<TRequest, TResponse>` (`REM-03`):** Added ambient `AsyncLocal<int>` recursion tracking and `MediatorRecursionException` (`ELM014`) with a default maximum depth of `64`.
- **`StaticMediator.Freeze()` & `IsFrozen` (`REM-04`):** Added startup registry sealing (`ELM015`) and `[PublishStrategy]` / `[NotificationOrder]` support to `StaticMediator.Publish`.
- **`NotificationOrderAttribute`:** Added explicit priority ordering (`int Order`, FIFO tie-breaking) for `INotificationHandler<TNotification>` subscribers.
- **`OpenTelemetryNotificationBehavior<TNotification>`, `MediatorSloOptions` & `MediatorMetrics` Constants:** Added notification instrumentation, SLO latency thresholds (`LatencyP95Ms`, `LatencyP99Ms`), `RecordErrorDescriptions` toggle, and public instrument/name properties on `MediatorMetrics`.
- **`MediatorPipelineParityVerifier`:** Added DI vs `[UseGlobalBehavior]` parity verification helper in `EricksonLopez.Mediator.Testing`, plus synchronous `FakeMediator.SetupNotification<TNotification>(Action<TNotification>)`.
- **Roslyn Analyzers `ELM012`, `ELM013` & `ELM014`:** Added compile-time analyzers for `StaticMediator` captive/disposable handlers (`ELM012`), CQRS contract mutability (`ELM013`), and DI vs `[UseGlobalBehavior]` registration parity (`ELM014`).

### Changed
- **Zero-Allocation Struct Command/Query Dispatch (`REM-02`):** Value-type struct requests dispatched via `SendCommand` or `SendQuery` execute through generic static invokers with `Unsafe.As` monomorphization, achieving 0 B heap allocation on the hot path.
- **Nested Type Identifier Resolution (`REM-01`):** `MediatorModelBuilder.GetSafeStructName` traverses `ContainingType` ancestors and disambiguates collisions to prevent `CS0101`/`CS0111` errors in Vertical Slice Architecture.
- **OpenTelemetry Hot-Path Optimization & DI Auto-Registration (`REM-06`):** `OpenTelemetryBehavior` statically caches `ActivityDisplayName` and gates tag enrichment on `activity.IsAllDataRequested`, bounds `ActivitySourceCache` to `256` entries, and `AddMediatorOpenTelemetry()` registers `OpenTelemetryBehavior<,>` and `OpenTelemetryNotificationBehavior<>` via `TryAddEnumerable`.
- **DI Behavior Registration Idempotency:** Updated `AddMediatorCaching()`, `AddMediatorFluentValidation()`, and `AddMediatorRateLimiting()` to use `TryAddEnumerable` so multiple pipeline behaviors compose cleanly instead of first-wins `TryAddTransient` suppression.
- **Roslyn Incremental Generator Caching (`REM-09`, `REM-10`):** Refactored `MediatorSourceGenerator` and `MediatorModelBuilder` to symbol-free equatable records (`MediatorGeneratorResult`, `DiagnosticInfo`, `EquatableArray<T>.Empty`, `ToArray()`), deterministic sorting, and chunked switch dispatch (`MaxSwitchChunkSize = 500`).

### Removed
- **Removed `EricksonLopez.Mediator.Polly` (`ADR-036`):** Removed the deprecated Polly v8 wrapper package (`PollyResilienceBehavior<TRequest, TResponse>`, `UseResiliencePipelineAttribute`, `MediatorPollyExtensions`) and the `Polly.Core` dependency in favor of `EricksonLopez.Resilience.Mediator`.
- **Removed Legacy Target Frameworks:** Dropped `net8.0` and `net9.0` target frameworks across all runtime and test projects; `net10.0` is the sole runtime TFM (`netstandard2.0` preserved on `EricksonLopez.Mediator.Generator`).

### Breaking Changes

- **BC-008: Parallel Notification Scope Isolation (`REM-05`)**
  - **Component**: `DispatcherGenerator` (`src/EricksonLopez.Mediator.Generator/DispatcherGenerator.cs:808-820`)
  - **Previous State**: Parallel notification handlers resolved dependencies from the caller's ambient `IServiceProvider` scope, sharing scoped dependencies across concurrent threads.
  - **Current State**: In generated dispatch code for `[PublishStrategy(PublishStrategy.Parallel)]`, each notification handler executes inside an isolated child `AsyncServiceScope` created via `IServiceScopeFactory.CreateAsyncScope()`.
  - **Impact**: Handlers expecting to mutate or observe shared scoped services across parallel subscribers now interact with isolated instances; containers lacking `IServiceScopeFactory` throw `InvalidOperationException`.
  - **Migration**: Store shared cross-handler state in thread-safe `Singleton` services, or switch to `PublishStrategy.Sequential` when shared scoped state is required.
    ```csharp
    // Before
    using System;
    using System.Threading;
    using System.Threading.Tasks;
    using EricksonLopez.Mediator;

    [PublishStrategy(PublishStrategy.Parallel)]
    public sealed record OrderPlacedNotification(Guid OrderId) : INotification;

    public sealed class AuditNotificationHandler(ScopedDbContext db) : INotificationHandler<OrderPlacedNotification>
    {
        public ValueTask Handle(OrderPlacedNotification notification, CancellationToken ct)
        {
            db.AuditEntries.Add(notification.OrderId);
            return ValueTask.CompletedTask;
        }
    }

    // After
    using System;
    using System.Threading;
    using System.Threading.Tasks;
    using EricksonLopez.Mediator;

    [PublishStrategy(PublishStrategy.Sequential)]
    public sealed record OrderPlacedNotification(Guid OrderId) : INotification;

    public sealed class AuditNotificationHandler(ISingletonAuditSink auditSink) : INotificationHandler<OrderPlacedNotification>
    {
        public ValueTask Handle(OrderPlacedNotification notification, CancellationToken ct)
            => auditSink.RecordEventAsync(notification.OrderId, ct);
    }
    ```

- **BC-009: Recursion Depth Guard via `MaxRecursionDepthBehavior<TRequest, TResponse>` (`REM-03`)**
  - **Component**: `MaxRecursionDepthBehavior<TRequest, TResponse>` (`src/EricksonLopez.Mediator/Behaviors/MaxRecursionDepthBehavior.cs:13-74`)
  - **Previous State**: Recursive or cascading mediator dispatches executed without built-in depth bounds until native thread stack exhaustion (`StackOverflowException`).
  - **Current State**: Introduces `MaxRecursionDepthBehavior<TRequest, TResponse>` enforcing `DefaultMaxDepth = 64` via `MediatorRecursionContext` and throwing `MediatorRecursionException` (`ELM014`) when `CurrentDepth >= MaxDepth`.
  - **Impact**: Deeply recursive or cyclic handler cascades exceeding 64 levels fail fast at runtime with `MediatorRecursionException` when the recursion guard behavior is registered.
  - **Migration**: Refactor self-dispatch cascades to iterative loops, or configure an explicit `maxDepth` when registering `MaxRecursionDepthBehavior<TRequest, TResponse>`.
    ```csharp
    // Before
    using System.Threading;
    using System.Threading.Tasks;
    using EricksonLopez.Mediator;
    using EricksonLopez.Result;

    public sealed record ProcessBatchCommand(int RemainingItems) : ICommand<Result>;

    public sealed class CascadingHandler(ISender sender) : ICommandHandler<ProcessBatchCommand, Result>
    {
        public async ValueTask<Result> Handle(ProcessBatchCommand cmd, CancellationToken ct)
        {
            if (cmd.RemainingItems > 0)
            {
                return await sender.SendCommand<ProcessBatchCommand, Result>(
                    new ProcessBatchCommand(cmd.RemainingItems - 1), ct);
            }
            return Result.Success();
        }
    }
    ```

    ```csharp
    // After
    using System.Threading;
    using System.Threading.Tasks;
    using EricksonLopez.Mediator;
    using EricksonLopez.Mediator.Behaviors;
    using EricksonLopez.Result;
    using Microsoft.Extensions.DependencyInjection;

    services.AddTransient(typeof(IPipelineBehavior<,>),
        _ => new MaxRecursionDepthBehavior<ProcessBatchCommand, Result>(maxDepth: 128));

    public sealed class IterativeBatchHandler : ICommandHandler<ProcessBatchCommand, Result>
    {
        public ValueTask<Result> Handle(ProcessBatchCommand cmd, CancellationToken ct)
        {
            for (int remaining = cmd.RemainingItems; remaining > 0; remaining--)
            {
                ct.ThrowIfCancellationRequested();
            }
            return ValueTask.FromResult(Result.Success());
        }
    }
    ```

- **BC-010: Post-Freeze Registration Lock on `StaticMediator.Freeze()` (`REM-04`, `THREAT-01`)**
  - **Component**: `StaticMediator` (`src/EricksonLopez.Mediator/StaticMediator.cs:49-187`)
  - **Previous State**: `StaticMediator` permitted calling `RegisterCommandHandler`, `RegisterQueryHandler`, and `RegisterNotificationHandler` at any point during process lifetime.
  - **Current State**: Calling `StaticMediator.Freeze()` permanently seals static handler registries (`IsFrozen == true`); subsequent `Register*Handler` calls throw `InvalidOperationException` (`ELM015`).
  - **Impact**: Code attempting dynamic registration or handler replacement after `StaticMediator.Freeze()` throws `InvalidOperationException`.
  - **Migration**: Complete all static handler registrations during application startup before invoking `StaticMediator.Freeze()`, and invoke `StaticMediator.Reset()` in test cleanup.
    ```csharp
    // Before
    using EricksonLopez.Mediator;

    StaticMediator.RegisterCommandHandler(new InitialCommandHandler());
    // Later during request handling:
    StaticMediator.RegisterCommandHandler(new DynamicOverrideHandler());

    // After
    using EricksonLopez.Mediator;

    StaticMediator.RegisterCommandHandler(new InitialCommandHandler());
    StaticMediator.Freeze();
    // In test cleanup:
    StaticMediator.Reset();
    ```

- **BC-011: Default-Enabled Compile-Time Roslyn Analyzers `ELM012`, `ELM013`, and `ELM014`**
  - **Component**: `DiagnosticDescriptors` (`src/EricksonLopez.Mediator.Generator/Analyzers/DiagnosticDescriptors.cs:141-175`)
  - **Previous State**: Disposable or scoped handlers in `StaticMediator`, mutable properties/fields/collections on CQRS contracts, and DI open-generic pipeline behaviors missing `[assembly: UseGlobalBehavior]` compiled without warnings.
  - **Current State**: `ELM012` (captive/disposable handlers in `StaticMediator`), `ELM013` (mutable CQRS contracts or non-`readonly` message structs), and `ELM014` (DI open-generic behaviors omitted from `[UseGlobalBehavior]`) are enabled at `Warning` severity by default.
  - **Impact**: Projects built with `<TreatWarningsAsErrors>true</TreatWarningsAsErrors>` fail compilation on `ELM012`, `ELM013`, or `ELM014` violations.
  - **Migration**: Use `init`-only setters, `IReadOnlyList<T>`, or `readonly record struct` on message contracts, resolve disposable handlers via DI `IMediator`, and pair DI behaviors with `[assembly: UseGlobalBehavior]`.
    ```csharp
    // Before
    using System;
    using EricksonLopez.Mediator;
    using EricksonLopez.Result;

    public sealed record UpdatePriceCommand : ICommand<Result>
    {
        public Guid ProductId { get; set; }
        public decimal NewPrice { get; set; }
    }

    // After
    using System;
    using EricksonLopez.Mediator;
    using EricksonLopez.Result;

    public sealed record UpdatePriceCommand(Guid ProductId, decimal NewPrice) : ICommand<Result>;
    ```

- **BC-012: Conditional `IResultFactory<T>` and `IValidationFailureFactory<T>` Emission in `DependencyInjectionGenerator` (`REM-10`, `ADR-048`)**
  - **Component**: `DependencyInjectionGenerator` (`src/EricksonLopez.Mediator.Generator/DependencyInjectionGenerator.cs:78-165`)
  - **Previous State**: The generator unconditionally emitted `ResultFactory_*` helpers whenever response type names matched `Result`.
  - **Current State**: Emission of `ResultFactory_*` and `ValidationFailureFactory_*` is strictly gated on `EricksonLopez.Mediator.Result.IResultFactory<T>` and `EricksonLopez.Validation.IValidationFailureFactory<T>` (plus `EricksonLopez.Result.Error`) being present in compilation metadata.
  - **Impact**: Projects relying on generated short-circuit factories without referencing `EricksonLopez.Mediator.Result` or `EricksonLopez.Validation` fail to resolve `IResultFactory<T>` / `IValidationFailureFactory<T>` from DI.
  - **Migration**: Reference `EricksonLopez.Mediator.Result` (and `EricksonLopez.Validation` for validation failure factories) in projects requiring generated factories.
    ```xml
    <!-- Before -->
    <ItemGroup>
      <PackageReference Include="EricksonLopez.Mediator" Version="2.0.0" />
    </ItemGroup>

    <!-- After -->
    <ItemGroup>
      <PackageReference Include="EricksonLopez.Mediator" Version="3.0.0" />
      <PackageReference Include="EricksonLopez.Mediator.Result" Version="3.0.0" />
      <PackageReference Include="EricksonLopez.Validation" Version="3.0.0" />
    </ItemGroup>
    ```

- **BC-013: Zero-Reflection `ValidationPipelineBehavior<TRequest, TResponse>` and Sequential Validator Execution (`ADR-048`)**
  - **Component**: `ValidationPipelineBehavior<TRequest, TResponse>` (`src/EricksonLopez.Mediator.FluentValidation/ValidationPipelineBehavior.cs:95-171`)
  - **Previous State**: `ValidationPipelineBehavior` executed validators concurrently via `Task.WhenAll` and fell back to runtime reflection (`typeof(Result<>).MakeGenericType(...)` and `Expression.Lambda(...).Compile()`) when `IResultFactory<TResponse>` was omitted.
  - **Current State**: Removed the runtime reflection fallback and switched validator execution to sequential order. Validation failures on `Result<T>` without a registered `IValidationFailureFactory<TResponse>` or `IResultFactory<TResponse>` now throw `FluentValidation.ValidationException` (non-generic `Result` short-circuits directly without reflection).
  - **Impact**: Calling `ValidationPipelineBehavior` for `Result<T>` without an explicit factory registration or `AddEricksonLopezMediator()` source generation throws `ValidationException` on invalid requests; validators sharing scoped `DbContext` no longer run concurrently.
  - **Migration**: Register `IValidationFailureFactory<TResponse>` via `AddEricksonLopezMediator()` or `AddMediatorValidationFailureFactory<TValue>()`, or register `IResultFactory<TResponse>`.
    ```csharp
    // Before
    using EricksonLopez.Mediator.FluentValidation;
    using Microsoft.Extensions.DependencyInjection;

    services.AddMediatorFluentValidation();
    services.AddMediatorFluentValidationValidator<CreateOrderValidator, CreateOrderCommand>();
    // Relied on runtime MakeGenericType reflection for Result<OrderDto>

    // After
    using EricksonLopez.Mediator.FluentValidation;
    using Microsoft.Extensions.DependencyInjection;

    services.AddMediatorFluentValidation();
    services.AddMediatorFluentValidationValidator<CreateOrderValidator, CreateOrderCommand>();
    services.AddMediatorValidationFailureFactory<OrderDto>();
    ```

- **BC-014: Transitive Major Upgrade to `EricksonLopez.Result` `4.0.0` and `EricksonLopez.Result.FluentValidation` `4.0.0`**
  - **Component**: `Directory.Packages.props` (`Directory.Packages.props:12-13`), `EricksonLopez.Mediator.Result`, `EricksonLopez.Mediator.FluentValidation`, `EricksonLopez.Mediator.Caching`, `EricksonLopez.Mediator.OpenTelemetry`
  - **Previous State**: Consumed `EricksonLopez.Result` `3.0.0` and `EricksonLopez.Result.FluentValidation` `3.0.0`; `EricksonLopez.Mediator.OpenTelemetry` had no `EricksonLopez.Result` dependency.
  - **Current State**: Upgraded `EricksonLopez.Result` and `EricksonLopez.Result.FluentValidation` to `4.0.0` (propagating 22 upstream breaking changes, including the new `EricksonLopez.Result.IResultFactory<TSelf>` type that collides by simple name with `EricksonLopez.Mediator.Result.IResultFactory<TResponse>`).
  - **Impact**: Consuming applications pinned to `EricksonLopez.Result` `3.x` fail NuGet restore (`NU1605`) or encounter `CS0104` ambiguity on `IResultFactory<>` when both `EricksonLopez.Result` and `EricksonLopez.Mediator.Result` are imported.
  - **Migration**: Upgrade `EricksonLopez.Result` and `EricksonLopez.Result.FluentValidation` to `4.0.0`, and qualify `EricksonLopez.Mediator.Result.IResultFactory<TResponse>` where both namespaces are in scope.
    ```csharp
    // Before
    using EricksonLopez.Mediator.Result;
    using EricksonLopez.Result;

    public sealed class CustomFactory : IResultFactory<Result<OrderDto>>
    {
        public Result<OrderDto> CreateFailure(Error error) => Result.Failure<OrderDto>(error);
    }

    // After
    using EricksonLopez.Result;

    public sealed class CustomFactory
        : global::EricksonLopez.Mediator.Result.IResultFactory<Result<OrderDto>>
    {
        public Result<OrderDto> CreateFailure(Error error) => Result.Failure<OrderDto>(error);
    }
    ```

- **BC-015: Pure `.NET 10 LTS` Runtime Target Framework Baseline (`net10.0`)**
  - **Component**: `EricksonLopez.Mediator.csproj` and all runtime/test `.csproj` files (`src/EricksonLopez.Mediator/EricksonLopez.Mediator.csproj:4`)
  - **Previous State**: Published runtime packages multi-targeted `net8.0`, `net9.0`, and `net10.0`.
  - **Current State**: Removed `net8.0` and `net9.0` target frameworks from all runtime and testing packages (`EricksonLopez.Mediator.Generator` remains `netstandard2.0` for Roslyn host compatibility).
  - **Impact**: Projects targeting `net8.0` or `net9.0` cannot restore `3.0.0` packages (`NU1202`).
  - **Migration**: Retarget consuming projects to `net10.0` before upgrading to `EricksonLopez.Mediator*` `3.0.0`.
    ```xml
    <!-- Before -->
    <PropertyGroup>
      <TargetFrameworks>net8.0;net9.0;net10.0</TargetFrameworks>
    </PropertyGroup>

    <!-- After -->
    <PropertyGroup>
      <TargetFramework>net10.0</TargetFramework>
    </PropertyGroup>
    ```

- **BC-016: Removal of `EricksonLopez.Mediator.Polly` Package (`ADR-036`)**
  - **Component**: `EricksonLopez.Mediator.slnx` (`EricksonLopez.Mediator.slnx:6-19`), `Directory.Packages.props`
  - **Previous State**: `EricksonLopez.Mediator.Polly` shipped in `v2.0.0` exposing `PollyResilienceBehavior<TRequest, TResponse>`, `UseResiliencePipelineAttribute`, and `MediatorPollyExtensions` (`AddMediatorPolly()`).
  - **Current State**: Completely removed `EricksonLopez.Mediator.Polly` and its `Polly.Core` dependency from the solution and NuGet distribution.
  - **Impact**: Projects referencing `EricksonLopez.Mediator.Polly` fail NuGet restore (`NU1101`) and compilation (`CS0246`).
  - **Migration**: Remove `EricksonLopez.Mediator.Polly` and adopt `EricksonLopez.Resilience.Mediator`.
    ```csharp
    // Before
    using System;
    using EricksonLopez.Mediator.Polly;
    using Microsoft.Extensions.DependencyInjection;
    using Polly.Retry;

    services.AddMediatorPolly();
    services.AddMediatorDefaultResiliencePipeline(b =>
        b.AddRetry(new RetryStrategyOptions { MaxRetryAttempts = 3 }));

    // After
    using System;
    using EricksonLopez.Resilience;
    using EricksonLopez.Resilience.DependencyInjection;
    using EricksonLopez.Resilience.Mediator;
    using Microsoft.Extensions.DependencyInjection;

    services.AddEricksonLopezResilience(o => o.AddPolicy("default", b =>
        b.AddTimeout(TimeSpan.FromSeconds(30)).AddResultRetry(r => r.MaxRetryAttempts = 3)));
    services.AddResilienceMediatorBehavior();
    ```

- **BC-017: Binary Constructor Signature Change on `ValidationPipelineBehavior<TRequest, TResponse>` (`ADR-048`)**
  - **Component**: `ValidationPipelineBehavior<TRequest, TResponse>` (`src/EricksonLopez.Mediator.FluentValidation/ValidationPipelineBehavior.cs:81-91`)
  - **Previous State**: Exposed a 2-parameter constructor `(IEnumerable<IValidator<TRequest>>? validators = null, IResultFactory<TResponse>? resultFactory = null)`.
  - **Current State**: Replaced with a 4-parameter constructor adding `IValidationFailureFactory<TResponse>? validationFailureFactory = null` and `IEnumerable<EricksonLopez.Validation.IValidator<TRequest>>? contractValidators = null` without preserving a 2-parameter binary overload.
  - **Impact**: Precompiled assemblies built against `2.0.0` invoking the 2-parameter constructor throw `MissingMethodException` at runtime.
  - **Migration**: Recompile all consuming assemblies against `3.0.0` and pass the updated constructor arguments when instantiating directly.
    ```csharp
    // Before
    using EricksonLopez.Mediator.FluentValidation;
    using EricksonLopez.Mediator.Result;
    using FluentValidation;

    var behavior = new ValidationPipelineBehavior<CreateOrderCommand, Result<OrderDto>>(
        validators,
        resultFactory);

    // After
    using EricksonLopez.Mediator.FluentValidation;
    using EricksonLopez.Mediator.Result;
    using EricksonLopez.Validation;

    var behavior = new ValidationPipelineBehavior<CreateOrderCommand, Result<OrderDto>>(
        validators: fvValidators,
        resultFactory: resultFactory,
        validationFailureFactory: failureFactory,
        contractValidators: contractValidators);
    ```

- **BC-018: Upstream Major Upgrade to `EricksonLopez.Caching` `2.0.0` and `FluentValidation` `12.2.0`**
  - **Component**: `Directory.Packages.props` (`Directory.Packages.props:8-14`)
  - **Previous State**: Referenced `EricksonLopez.Caching` `1.0.0` and `FluentValidation` `12.1.1`.
  - **Current State**: Upgraded `EricksonLopez.Caching` to `2.0.0` (propagating 9 upstream breaking changes, including abstract `ICacheProvider.ExistsAsync` and fail-closed `HybridCacheProvider` defaults) and `FluentValidation` to `12.2.0`.
  - **Impact**: Custom `ICacheProvider` implementations fail compilation (`CS0535`) until `ExistsAsync` is implemented, and consumers pinned to `EricksonLopez.Caching` `1.x` fail restore (`NU1605`).
  - **Migration**: Upgrade `EricksonLopez.Caching` to `2.0.0` and `FluentValidation` to `12.2.0`, and implement `ExistsAsync` on custom `ICacheProvider` classes.
    ```csharp
    // Before
    using System.Threading;
    using System.Threading.Tasks;
    using EricksonLopez.Caching;
    using EricksonLopez.Result;

    public sealed class CustomCacheProvider : ICacheProvider
    {
        public ValueTask<Result<T?>> GetAsync<T>(string key, CancellationToken ct = default) => default;
        public ValueTask<Result> SetAsync<T>(string key, T value, CacheEntryOptions? options = null, CancellationToken ct = default) => default;
        public ValueTask<Result> RemoveAsync(string key, CancellationToken ct = default) => default;
        public ValueTask<Result> RemoveByPrefixAsync(string prefix, CancellationToken ct = default) => default;
        public ValueTask<Result> RemoveByTagAsync(string tag, CancellationToken ct = default) => default;
    }

    // After
    using System.Threading;
    using System.Threading.Tasks;
    using EricksonLopez.Caching;
    using EricksonLopez.Result;

    public sealed class CustomCacheProvider : ICacheProvider
    {
        public ValueTask<Result<T?>> GetAsync<T>(string key, CancellationToken ct = default) => default;
        public ValueTask<Result> SetAsync<T>(string key, T value, CacheEntryOptions? options = null, CancellationToken ct = default) => default;
        public ValueTask<Result> RemoveAsync(string key, CancellationToken ct = default) => default;
        public ValueTask<Result> RemoveByPrefixAsync(string prefix, CancellationToken ct = default) => default;
        public ValueTask<Result> RemoveByTagAsync(string tag, CancellationToken ct = default) => default;
        public ValueTask<Result<bool>> ExistsAsync(string key, CancellationToken ct = default)
            => ValueTask.FromResult(Result.Success(false));
    }
    ```

- **BC-019: Native AOT `[RequiresDynamicCode]` Enforcement and Suppression Removal on `EricksonLopez.Mediator.AspNetCore`**
  - **Component**: `MediatorEndpointRouteBuilderExtensions` (`src/EricksonLopez.Mediator.AspNetCore/MediatorEndpointRouteBuilderExtensions.cs:28-76`)
  - **Previous State**: `MapCommand<TCommand, TResponse>` (both overloads) and `MapQuery<TQuery, TResponse>` carried `[UnconditionalSuppressMessage("Trimming", "IL2026:RequiresUnreferencedCode", ...)]` without `[RequiresDynamicCode]`, and the project did not set `<IsAotCompatible>false</IsAotCompatible>`.
  - **Current State**: Removed the `IL2026` suppression, added `[RequiresDynamicCode]` alongside `[RequiresUnreferencedCode]` on all three Minimal API mapping methods, and set `<IsAotCompatible>false</IsAotCompatible>` / `<IsTrimmable>false</IsTrimmable>`.
  - **Impact**: Projects published with `<PublishAot>true</PublishAot>` or `<PublishTrimmed>true</PublishTrimmed>` and `<TreatWarningsAsErrors>true</TreatWarningsAsErrors>` fail compilation with `IL2026` and `IL3050` when invoking `MapCommand` or `MapQuery`.
  - **Migration**: Replace `MapCommand`/`MapQuery` calls in Native AOT applications with explicit typed Minimal API lambdas injecting `ISender`.
    ```csharp
    // Before
    using EricksonLopez.Mediator.AspNetCore;
    using Microsoft.AspNetCore.Builder;

    app.MapCommand<CreateOrderCommand, Guid>("/api/orders");
    app.MapQuery<GetOrderQuery, OrderDto?>("/api/orders/{id:guid}");

    // After
    using System;
    using System.Threading;
    using EricksonLopez.Mediator;
    using Microsoft.AspNetCore.Builder;
    using Microsoft.AspNetCore.Http;

    app.MapPost("/api/orders", static async (CreateOrderCommand cmd, ISender sender, CancellationToken ct)
        => Results.Ok(await sender.SendCommand<CreateOrderCommand, Guid>(cmd, ct)));
    app.MapGet("/api/orders/{id:guid}", static async (Guid id, ISender sender, CancellationToken ct)
        => Results.Ok(await sender.SendQuery<GetOrderQuery, OrderDto?>(new GetOrderQuery(id), ct)));
    ```

- **BC-020: `OpenTelemetryBehavior` `IResultOutcome` Failure Status and Canceled Request Span Semantics**
  - **Component**: `OpenTelemetryBehavior<TRequest, TResponse>` (`src/EricksonLopez.Mediator.OpenTelemetry/OpenTelemetryBehavior.cs:157-177`)
  - **Previous State**: `OpenTelemetryBehavior` marked every non-throwing handler completion (including failed `Result`/`Result<T>` values) with `ActivityStatusCode.Ok`, and recorded caller-canceled `OperationCanceledException` as `ActivityStatusCode.Error` + `AddException` + `RecordFailure`; `ActivitySourceCache` was unbounded.
  - **Current State**: Failed `IResultOutcome` responses (`IsFailure == true`) now set `mediator.result.status = "error"`, `mediator.error.code`, `ActivityStatusCode.Error`, and invoke `MediatorMetrics.RecordFailure`. Caller-initiated `OperationCanceledException` sets `mediator.canceled = true` and `ActivityStatusCode.Unset` without recording a failure. Custom `ActivitySourceCache` entries are capped at `256`.
  - **Impact**: Distributed tracing assertions, error-rate metrics, and alerting dashboards now count returned `Result` failures as span errors/failures and exclude caller cancellations.
  - **Migration**: Update OpenTelemetry test assertions and alert filters to expect `ActivityStatusCode.Error` on `IResultOutcome.IsFailure` and `ActivityStatusCode.Unset` on canceled dispatches, and configure `MediatorOpenTelemetryOptions.RecordErrorDescriptions = false` to suppress descriptions in sensitive environments.
    ```csharp
    // Before
    using EricksonLopez.Mediator.OpenTelemetry;
    using Microsoft.Extensions.DependencyInjection;

    // Failed Result<T> produced ActivityStatusCode.Ok and 0 failuresRecorded
    services.AddMediatorOpenTelemetry(options =>
    {
        options.ActivitySourceName = "Orders.Service";
    });

    // After
    using EricksonLopez.Mediator.OpenTelemetry;
    using Microsoft.Extensions.DependencyInjection;

    // Failed IResultOutcome produces ActivityStatusCode.Error and increments RequestFailureCounter;
    // optionally redact error descriptions from span status:
    services.AddMediatorOpenTelemetry(options =>
    {
        options.ActivitySourceName = "Orders.Service";
        options.RecordErrorDescriptions = false;
    });
    ```

- **BC-021: `DelegateNext` and `DelegateNext<TResponse>` Uninitialized `default` Struct Guard**
  - **Component**: `DelegateNext` / `DelegateNext<TResponse>` (`src/EricksonLopez.Mediator.Testing/DelegateNext.cs:37-46`, `src/EricksonLopez.Mediator.Testing/DelegateNextOfT.cs:39-48`)
  - **Previous State**: Calling `InvokeAsync()` on `default(DelegateNext)` or `default(DelegateNext<TResponse>)` threw `NullReferenceException` when dereferencing the null continuation delegate.
  - **Current State**: Calling `InvokeAsync()` on an uninitialized `default` struct throws `InvalidOperationException` with an explicit initialization diagnostic message.
  - **Impact**: Tests asserting `NullReferenceException` on `default(DelegateNext)` or `default(DelegateNext<TResponse>)` fail until updated to `InvalidOperationException` or properly constructed instances.
  - **Migration**: Construct `DelegateNext` / `DelegateNext<TResponse>` using a delegate or constant result, or assert `InvalidOperationException` for `default` values.
    ```csharp
    // Before
    using System;
    using EricksonLopez.Mediator.Testing;
    using Xunit;

    DelegateNext<int> uninitialized = default;
    await Assert.ThrowsAsync<NullReferenceException>(() => uninitialized.InvokeAsync().AsTask());

    // After
    using System;
    using EricksonLopez.Mediator.Testing;
    using Xunit;

    DelegateNext<int> uninitialized = default;
    await Assert.ThrowsAsync<InvalidOperationException>(() => uninitialized.InvokeAsync().AsTask());

    var validNext = new DelegateNext<int>(42);
    int value = await validNext.InvokeAsync();
    ```

- **BC-022: Symbol-Free Public Model Refactoring in `EricksonLopez.Mediator.Generator`**
  - **Component**: `MediatorModel`, `HandlerDefinition`, `NotificationDefinition`, `BehaviorDefinition`, `PropertyValidation`, `MediatorModelBuilder` (`src/EricksonLopez.Mediator.Generator/MediatorModel.cs:17-27`)
  - **Previous State**: Public generator record models exposed Roslyn `INamedTypeSymbol` properties/constructors, and `MediatorModelBuilder.Build(Compilation, List<INamedTypeSymbol>, SourceProductionContext)` returned non-nullable `MediatorModel`.
  - **Current State**: Replaced `INamedTypeSymbol` properties/parameters with fully qualified `string` identifiers across `MediatorModel`, `HandlerDefinition`, `NotificationDefinition`, and `BehaviorDefinition`, added optional metadata parameters (`RequestSafeName`, `NotificationSafeName`, `HasResultFactoryContract`, `HasValidationFailureFactoryContract`, `IsGuid`, `HasLength`, `HasCount`), and updated `MediatorModelBuilder.Build` to return `MediatorModel?`.
  - **Impact**: Custom Roslyn generator test drivers or external tooling constructing or pattern-matching generator model records directly fail compilation (`CS1503`, `CS0029`, `CS8602`).
  - **Migration**: Pass fully qualified type name strings (`SymbolDisplayFormat.FullyQualifiedFormat`) to generator model records and handle `null` returns from `MediatorModelBuilder.Build`.
    ```csharp
    // Before
    using EricksonLopez.Mediator.Generator;

    var behavior = new BehaviorDefinition(behaviorSymbol, "Transient");
    MediatorModel model = MediatorModelBuilder.Build(compilation, types, context);

    // After
    using EricksonLopez.Mediator.Generator;
    using Microsoft.CodeAnalysis;

    var behavior = new BehaviorDefinition(
        behaviorSymbol.ToDisplayString(SymbolDisplayFormat.FullyQualifiedFormat),
        "Transient");
    MediatorModel? model = MediatorModelBuilder.Build(compilation, types, context);
    ```

## [2.0.0] - 2026-09-24

### Added

- **`EricksonLopez.Mediator.Caching` (`ADR-038`):** Source-added query caching and invalidation pipeline behaviors (`CachingPipelineBehavior<TRequest, TResponse>`, `CacheableAttribute`, `ICacheableRequest`, `IInvalidateCacheRequest`, `AddMediatorCaching()`); NuGet package distribution debuts in `3.0.0`.
- **MediatR Compatibility Primitives:** Added optional migration contracts (`IRequest<TResponse>`, `IRequest`, `IRequestHandler<TRequest, TResponse>`, `IRequestHandler<TRequest>`, `Unit`) to enable incremental migration from legacy MediatR codebases.

### Deprecated

- **`EricksonLopez.Mediator.Polly` (`ADR-036`):** Marked all public types (`PollyResilienceBehavior<TRequest, TResponse>`, `UseResiliencePipelineAttribute`, `MediatorPollyExtensions`) with `[Obsolete(error: false)]` in favor of `EricksonLopez.Resilience.Mediator`.
- **`StaticMediator.Send` (`ADR-032`):** Marked polymorphic `Send<TResponse>(ICommand<TResponse>, CancellationToken)` and `Send<TResponse>(IQuery<TResponse>, CancellationToken)` with `[Obsolete(error: false)]` in favor of `SendCommand<TCommand, TResponse>()` and `SendQuery<TQuery, TResponse>()`.

### Breaking Changes

- **BC-001: Scoped Mediator by Default (`ADR-037`)**
  - **Component**: `DependencyInjectionGenerator` (`src/EricksonLopez.Mediator.Generator/DependencyInjectionGenerator.cs:45`)
  - **Previous State**: `AddEricksonLopezMediator` registered `IMediator`, `ISender`, `IPublisher`, and handlers as `ServiceLifetime.Singleton` by default.
  - **Current State**: Changed default service lifetime in `AddEricksonLopezMediator(this IServiceCollection services, ServiceLifetime lifetime = ServiceLifetime.Scoped)` to `ServiceLifetime.Scoped`.
  - **Impact**: Resolving `IMediator`, `ISender`, or `IPublisher` from the root `IServiceProvider` or within a `Singleton` service throws `InvalidOperationException` under `ValidateScopes=true`, and binary signature changed to 2 parameters.
  - **Migration**: Pass `services.AddEricksonLopezMediator(ServiceLifetime.Singleton)` for stateless singleton usage, or resolve `IMediator` from an active scope and recompile callers.
    ```csharp
    // Before
    using Microsoft.Extensions.DependencyInjection;

    services.AddEricksonLopezMediator();
    var mediator = rootServiceProvider.GetRequiredService<IMediator>();

    // After
    using Microsoft.Extensions.DependencyInjection;

    services.AddEricksonLopezMediator(ServiceLifetime.Singleton);
    // Or resolve from an active scope:
    await using var scope = rootServiceProvider.CreateAsyncScope();
    var mediator = scope.ServiceProvider.GetRequiredService<IMediator>();
    ```

- **BC-002: Sealed Source Generator Class (`MediatorSourceGenerator`)**
  - **Component**: `MediatorSourceGenerator` (`src/EricksonLopez.Mediator.Generator/MediatorSourceGenerator.cs:14`)
  - **Previous State**: `MediatorSourceGenerator` was declared unsealed.
  - **Current State**: Added `sealed` modifier (`public sealed class MediatorSourceGenerator : IIncrementalGenerator`).
  - **Impact**: Consumers, test suites, or tooling attempting to inherit from `MediatorSourceGenerator` fail compilation with `CS0509`.
  - **Migration**: Use composition rather than inheritance; direct subclassing of the incremental generator is unsupported.
    ```csharp
    // Before
    using EricksonLopez.Mediator.Generator;

    public class CustomMediatorGenerator : MediatorSourceGenerator { }

    // After
    using Microsoft.CodeAnalysis;
    using EricksonLopez.Mediator.Generator;

    [Generator]
    public sealed class CustomMediatorGenerator : IIncrementalGenerator
    {
        private readonly MediatorSourceGenerator _inner = new();
        public void Initialize(IncrementalGeneratorInitializationContext context) => _inner.Initialize(context);
    }
    ```

- **BC-003: Result Pattern Dependency Major Upgrade (`EricksonLopez.Result` `3.0.0`)**
  - **Component**: `Directory.Packages.props` (`Directory.Packages.props:12-13`)
  - **Previous State**: `EricksonLopez.Mediator.Result` depended on `EricksonLopez.Result` `2.0.0`.
  - **Current State**: Upgraded `EricksonLopez.Result` and `EricksonLopez.Result.FluentValidation` dependencies to `3.0.0`.
  - **Impact**: Consuming projects referencing `EricksonLopez.Mediator.Result` alongside `EricksonLopez.Result` `2.x` encounter `NU1605` downgrade errors.
  - **Migration**: Upgrade consuming projects to `EricksonLopez.Result` `3.0.0` or higher.
    ```xml
    <!-- Before -->
    <PackageVersion Include="EricksonLopez.Result" Version="2.0.0" />

    <!-- After -->
    <PackageVersion Include="EricksonLopez.Result" Version="3.0.0" />
    ```

- **BC-004: DI Registration Idempotency with `TryAdd`**
  - **Component**: `DependencyInjectionGenerator` (`src/EricksonLopez.Mediator.Generator/DependencyInjectionGenerator.cs:47-54`)
  - **Previous State**: Generated DI code emitted `services.Add{Lifetime}<T>()` for handlers, behaviors, and `IResultFactory<T>`.
  - **Current State**: Emits `services.TryAdd{Lifetime}<T>()` for idempotent service registration.
  - **Impact**: Custom handlers or behaviors registered before `AddEricksonLopezMediator()` take precedence, and duplicate registrations are skipped.
  - **Migration**: Register overriding descriptors intentionally before calling `AddEricksonLopezMediator()`, or append additional descriptors explicitly afterward.
    ```csharp
    // Before
    using Microsoft.Extensions.DependencyInjection;

    services.AddEricksonLopezMediator();
    services.AddScoped<ICommandHandler<CreateOrderCommand, Guid>, CustomHandler>(); // Overwrote generated entry

    // After
    using Microsoft.Extensions.DependencyInjection;

    services.AddScoped<ICommandHandler<CreateOrderCommand, Guid>, CustomHandler>();
    services.AddEricksonLopezMediator(); // Preserves pre-registered descriptor via TryAdd
    ```

- **BC-005: `FakeMediator` Pre-Flight Cancellation and Null Validation**
  - **Component**: `FakeMediator` (`src/EricksonLopez.Mediator.Testing/FakeMediator.cs:154-212`)
  - **Previous State**: Pre-canceled `CancellationToken` instances and `null` requests were accepted without throwing in `FakeMediator`.
  - **Current State**: `Send`, `SendCommand`, `SendQuery`, `Publish`, and `CreateStream` immediately invoke `cancellationToken.ThrowIfCancellationRequested()` and `ArgumentNullException.ThrowIfNull(request)`.
  - **Impact**: Test suites passing pre-canceled tokens or `null` requests to `FakeMediator` throw `OperationCanceledException` or `ArgumentNullException`.
  - **Migration**: Pass active tokens (`CancellationToken.None`) and non-null request instances in test setups, or assert `OperationCanceledException` when testing cancellation.
    ```csharp
    // Before
    using System.Threading;
    using EricksonLopez.Mediator.Testing;

    var fake = new FakeMediator();
    using var cts = new CancellationTokenSource();
    cts.Cancel();
    await fake.SendCommand<PingCommand, string>(new PingCommand(), cts.Token);

    // After
    using System;
    using System.Threading;
    using EricksonLopez.Mediator.Testing;
    using Xunit;

    var fake = new FakeMediator();
    using var cts = new CancellationTokenSource();
    cts.Cancel();
    await Assert.ThrowsAsync<OperationCanceledException>(
        () => fake.SendCommand<PingCommand, string>(new PingCommand(), cts.Token).AsTask());
    ```

- **BC-006: `StaticMediator` Pre-Flight Cancellation Validation**
  - **Component**: `StaticMediator` (`src/EricksonLopez.Mediator/StaticMediator.cs:239-323`)
  - **Previous State**: `StaticMediator` looked up handlers before checking `CancellationToken` state.
  - **Current State**: `SendCommand`, `SendQuery`, and `Publish` invoke `cancellationToken.ThrowIfCancellationRequested()` prior to handler lookup.
  - **Impact**: Dispatches with a pre-canceled token throw `OperationCanceledException` immediately before checking handler registration.
  - **Migration**: Pass non-canceled `CancellationToken` instances and expect `OperationCanceledException` when cancellation is signaled.
    ```csharp
    // Before
    using System;
    using System.Threading;
    using EricksonLopez.Mediator;

    using var cts = new CancellationTokenSource();
    cts.Cancel();
    // Previously threw InvalidOperationException when no handler was registered

    // After
    using System;
    using System.Threading;
    using EricksonLopez.Mediator;
    using Xunit;

    using var cts = new CancellationTokenSource();
    cts.Cancel();
    await Assert.ThrowsAsync<OperationCanceledException>(
        () => StaticMediator.SendCommand<PingCommand, string>(new PingCommand(), cts.Token).AsTask());
    ```

- **BC-007: Deprecation of `EricksonLopez.Mediator.Polly` (`ADR-036`)**
  - **Component**: `PollyResilienceBehavior<TRequest, TResponse>` (`docs/adr/036-deprecation-mediator-polly-in-favor-of-resilience-mediator.md:41-48`)
  - **Previous State**: Public types in `EricksonLopez.Mediator.Polly` compiled without obsolescence warnings.
  - **Current State**: Marked `PollyResilienceBehavior<TRequest, TResponse>`, `UseResiliencePipelineAttribute`, and `MediatorPollyExtensions` with `[Obsolete(error: false)]`.
  - **Impact**: Projects built with `<TreatWarningsAsErrors>true</TreatWarningsAsErrors>` fail compilation with `CS0618`.
  - **Migration**: Migrate to `EricksonLopez.Resilience.Mediator`, or temporarily suppress `CS0618` during transition.
    ```csharp
    // Before
    using EricksonLopez.Mediator.Polly;
    using Microsoft.Extensions.DependencyInjection;

    services.AddMediatorPolly();

    // After
    using EricksonLopez.Resilience.DependencyInjection;
    using EricksonLopez.Resilience.Mediator;
    using Microsoft.Extensions.DependencyInjection;

    services.AddEricksonLopezResilience(_ => { });
    services.AddResilienceMediatorBehavior();
    ```

### Changed

- **`EricksonLopez.Mediator.Generator` (`ADR-037`):** Updated `AddEricksonLopezMediator(this IServiceCollection services, ServiceLifetime lifetime = ServiceLifetime.Scoped)` to default to `ServiceLifetime.Scoped` instead of `Singleton`.
- **Showcase (`EricksonLopez.Mediator.Samples`):** Replaced `EricksonLopez.Mediator.Polly` usage in `Level6_ErrorHandling` with `EricksonLopez.Mediator.RateLimiting`.
- **`docs/showcase-specification.md`:** Updated `Mediator.Polly` status per `ADR-036` and aligned `IStreamRequest<T>` type references.

## [1.0.0] - 2026-08-27

### Added
- **Core Interfaces & CQRS:** `IMediator`, `ISender`, `IPublisher`, `ICommand<T>`, `IQuery<T>`, `INotification`, `IStreamRequest<T>`, `ICommandHandler<T, R>`, `IQueryHandler<T, R>`, `INotificationHandler<T>`, `IStreamRequestHandler<T, R>`, and `StaticMediator`.
- **Zero-Allocation Struct Pipelines:** Compile-time monomorphized execution using `IPipelineBehavior<TRequest, TResponse>`, `INotificationBehavior<TNotification>`, and nested `struct` continuations (`INext<T>`, `INext`).
- **Multi-Targeting Ecosystem:** Full multi-targeting for `.NET 8.0` (LTS), `.NET 9.0` (STS), and `.NET 10.0` across all runtime and extension packages, with `netstandard2.0` support for the Roslyn Generator.
- **Roslyn Incremental Source Generator:** Compile-time dispatch tables, monomorphized pipelines, and DI registration (`services.AddEricksonLopezMediator()`) without runtime reflection or dynamic code emit.
- **Notification Strategies:** Sequential execution (default), parallel fan-out (`[PublishStrategy(PublishStrategy.Parallel)]`), and exception-aggregating sequential dispatch (`[PublishStrategy(PublishStrategy.SequentialAggregateExceptions)]`).
- **IDE Roslyn Diagnostics (`ELM001`–`ELM011`):** Real-time compiler diagnostics detecting missing handlers, duplicate handlers, invalid signatures, generic ambiguities, missing notifications, and behavior ordering conflicts.
- **ASP.NET Core Integration (`EricksonLopez.Mediator.AspNetCore`):** Native Minimal API endpoint mappings via `MapCommand` and `MapQuery`.
- **OpenTelemetry Observability (`EricksonLopez.Mediator.OpenTelemetry`):** Out-of-the-box distributed tracing with `ActivitySource` and execution metrics via `Meter`.
- **Polly Resilience Integration (`EricksonLopez.Mediator.Polly`):** Resilience pipelines (Retry, Circuit Breaker, Timeout, Hedging) powered by Polly v8 via `[UseResiliencePipeline]` and `AddMediatorPolly()`.
- **Rate Limiting (`EricksonLopez.Mediator.RateLimiting`):** Concurrency and throughput control with `System.Threading.RateLimiting`, emitting `RateLimitExceededException` with `RetryAfter` metadata.
- **Result Pattern Integration (`EricksonLopez.Mediator.Result`):** Dedicated AOT-safe short-circuiting integration package with `IResultFactory<TResponse>`.
- **FluentValidation Integration (`EricksonLopez.Mediator.FluentValidation`):** High-performance pipeline validation short-circuiting via `ValidationPipelineBehavior<TRequest, TResponse>` and `AddMediatorFluentValidation()`.
- **Health Checks (`EricksonLopez.Mediator`):** Built-in mediator readiness health checks via `AddMediatorHealthCheck()` and `MediatorHealthCheck`.
- **Testing Utilities (`EricksonLopez.Mediator.Testing`):** Test doubles including `FakeMediator`, assertion helpers (`ShouldHaveReceived<T>`, `ReceivedRequestsOf<T>`), and `DelegateNext` continuations.

### Breaking Changes
- **BC-101: Result Pattern Decoupling (`EricksonLopez.Mediator.Result`)**
  - **Component**: `IResultFactory<TResponse>` (`EricksonLopez.Mediator.Result`)
  - **Previous State**: `IResultFactory<TResponse>` and `EricksonLopez.Result` were bundled directly inside `EricksonLopez.Mediator`.
  - **Current State**: Extracted into the dedicated `EricksonLopez.Mediator.Result` satellite package.
  - **Impact**: Projects referencing `IResultFactory<TResponse>` solely via `EricksonLopez.Mediator` fail compilation with `CS0246`.
  - **Migration**: Install `EricksonLopez.Mediator.Result` and add `using EricksonLopez.Mediator.Result;`.
    ```csharp
    // Before
    using EricksonLopez.Mediator;

    // After
    using EricksonLopez.Mediator;
    using EricksonLopez.Mediator.Result;
    ```

- **BC-102: Package Replacement (`EricksonLopez.Mediator.Validation` to `EricksonLopez.Mediator.FluentValidation`)**
  - **Component**: `EricksonLopez.Mediator.FluentValidation`
  - **Previous State**: FluentValidation integration shipped under package ID `EricksonLopez.Mediator.Validation`.
  - **Current State**: Package renamed to `EricksonLopez.Mediator.FluentValidation`.
  - **Impact**: Package restore or upgrade workflows referencing `EricksonLopez.Mediator.Validation` fail to resolve `1.0.0+`.
  - **Migration**: Replace `<PackageReference Include="EricksonLopez.Mediator.Validation" />` with `<PackageReference Include="EricksonLopez.Mediator.FluentValidation" />`.
    ```xml
    <!-- Before -->
    <PackageReference Include="EricksonLopez.Mediator.Validation" Version="0.9.0" />

    <!-- After -->
    <PackageReference Include="EricksonLopez.Mediator.FluentValidation" Version="1.0.0" />
    ```

- **BC-103: Validation Pipeline Renaming (`ValidationPipelineBehavior<TRequest, TResponse>`)**
  - **Component**: `ValidationPipelineBehavior<TRequest, TResponse>`, `AddMediatorFluentValidation`
  - **Previous State**: Exposed `ValidationBehavior<TRequest, TResponse>` and `AddMediatorValidation()`.
  - **Current State**: Renamed to `ValidationPipelineBehavior<TRequest, TResponse>` and `AddMediatorFluentValidation()`.
  - **Impact**: Compile-time breaking change (`CS0246` / `CS1061`) for consumers referencing the legacy class or extension method.
  - **Migration**: Update DI configuration from `services.AddMediatorValidation()` to `services.AddMediatorFluentValidation()`.
    ```csharp
    // Before
    using Microsoft.Extensions.DependencyInjection;

    services.AddMediatorValidation();

    // After
    using Microsoft.Extensions.DependencyInjection;

    services.AddMediatorFluentValidation();
    ```

- **BC-104: Rate Limiting Exception Model (`RateLimitExceededException`)**
  - **Component**: `RateLimitingBehavior<TRequest, TResponse>` (`EricksonLopez.Mediator.RateLimiting`)
  - **Previous State**: Rate limit rejections threw generic `InvalidOperationException` without structured retry metadata.
  - **Current State**: Throws `RateLimitExceededException` carrying `RetryAfter` (`TimeSpan?`) metadata.
  - **Impact**: Exception handling middleware catching `InvalidOperationException` for rate limit rejections does not match `RateLimitExceededException`.
  - **Migration**: Update exception handling middleware to catch `RateLimitExceededException` and map `RetryAfter` to HTTP `429` status codes.
    ```csharp
    // Before
    using System;

    try { await sender.Send(cmd, ct); }
    catch (InvalidOperationException) { /* handled rate limit */ }

    // After
    using EricksonLopez.Mediator.RateLimiting;

    try { await sender.Send(cmd, ct); }
    catch (RateLimitExceededException ex) { /* map ex.RetryAfter to HTTP 429 */ }
    ```

### Removed
- Removed legacy package `EricksonLopez.Mediator.Validation` from solution and distribution channels.
- Removed transitive dependency on `EricksonLopez.Result` from core `EricksonLopez.Mediator`.

[Unreleased]: https://github.com/ericksonlopezf/dotnet-mediator/compare/v3.0.0...HEAD
[3.0.0]: https://github.com/ericksonlopezf/dotnet-mediator/compare/v2.0.0...v3.0.0
[2.0.0]: https://github.com/ericksonlopezf/dotnet-mediator/compare/v1.0.0...v2.0.0
[1.0.0]: https://github.com/ericksonlopezf/dotnet-mediator/releases/tag/v1.0.0
