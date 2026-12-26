# Functional Domain Map & Invariant Topology — EricksonLopez.Mediator & EricksonLopez.Validation

This document models the end-to-end execution architecture of the dual-family `dotnet-mediator` repository (**Archetype II — Mediation, Cross-Cutting State, Security, Resilience & Data**) derived strictly from the AST inventory in [`api-inventory.md`](api-inventory.md).

---

## 1. End-to-End Archetype II Execution Flow

```mermaid
flowchart LR
    S1["1. Application Entry & Context Resolution (ISender / MapCommand / StaticMediator / ITenantCacheContext)"] --> S2["2. Pipeline Interception & Guards (OpenTelemetry / RateLimiting / InputSafety / Validation)"]
    S2 --> S3["3. Resource Acquisition & Key Isolation (RateLimiter Lease / TenantCompanyCacheKeyFormatter / Cache Hit)"]
    S3 --> S4["4. Core Execution & Fan-Out (ICommandHandler / IQueryHandler / IStreamRequestHandler / PublishStrategy)"]
    S4 --> S5["5. Telemetry, Post-Commit Eviction & Wrapping (MediatorMetrics / CacheInvalidation / IResultFactory)"]
    S5 --> S6["6. Deterministic Release & Disposal (RateLimitLease / AsyncServiceScope / MediatorRecursionContext)"]
```

```mermaid
flowchart TD
    subgraph Entry["1. Application Entry & Context Resolution"]
        HTTP["Minimal APIs (MapCommand, MapQuery)"]
        AppCaller["Application Services (IMediator, ISender, IPublisher)"]
        Serverless["Zero-DI Serverless (StaticMediator, GeneratedMediator.SendCommandStatic)"]
        TenantCtx["Tenant & Company Context (ITenantCacheContext, ITenantCompanyCacheContext)"]
    end

    subgraph Guard["2. Pipeline Interception & Policy / Validation Guards"]
        CompileVal["Generated Guard ([ValidateRequest], MediatorValidationException)"]
        OTel["OpenTelemetryBehavior (ActivitySource, MediatorSloOptions)"]
        RateLimit["RateLimitingBehavior (System.Threading.RateLimiting.RateLimiter)"]
        RecGuard["MaxRecursionDepthBehavior (MediatorRecursionContext)"]
        InputSafe["InputSafetyPipelineBehavior (InputSafetyScanner)"]
        Validation["ValidationPipelineBehavior (EricksonLopez.Validation + FluentValidation)"]
        StructNext["Zero-Allocation Struct Chain (INext&lt;TResponse&gt; / INext)"]
    end

    subgraph Resource["3. Resource Acquisition & Key Isolation"]
        Lease["RateLimiter.AcquireAsync(1) Lease"]
        KeyFmt["TenantCacheKeyFormatter / TenantCompanyCacheKeyFormatter"]
        CacheRead["CachingPipelineBehavior (ICacheProvider.GetAsync)"]
    end

    subgraph Core["4. Core Handler Execution & Fan-Out"]
        CmdH["ICommandHandler&lt;TCommand, TResponse&gt;"]
        QryH["IQueryHandler&lt;TQuery, TResponse&gt;"]
        StrH["IStreamRequestHandler&lt;TRequest, TResponse&gt;"]
        ReqH["IRequestHandler&lt;TRequest, TResponse&gt; (MediatR Compat)"]
        NotifH["INotificationHandler&lt;TNotification&gt; ([PublishStrategy], [NotificationOrder])"]
    end

    subgraph Outcome["5. Telemetry, Post-Commit Eviction & Wrapping"]
        ResultWrap["IResultFactory&lt;TResponse&gt; / IValidationFailureFactory&lt;TResponse&gt;"]
        Evict["CacheInvalidationPipelineBehavior (IInvalidatesQueryCache / IInvalidateCacheRequest)"]
        Metrics["MediatorMetrics (RequestCounter, RequestFailureCounter, RequestDurationHistogram)"]
    end

    subgraph Cleanup["6. Deterministic Release & Disposal"]
        LeaseDisp["RateLimitLease.Dispose()"]
        ScopeDisp["AsyncServiceScope.DisposeAsync()"]
        RecDec["MediatorRecursionContext Decrement"]
        Freeze["StaticMediator.Freeze()"]
    end

    HTTP --> AppCaller
    AppCaller --> CompileVal
    Serverless --> CmdH & QryH & NotifH
    TenantCtx --> KeyFmt
    CompileVal --> StructNext
    StructNext --> OTel --> RateLimit --> RecGuard --> InputSafe --> Validation --> CacheRead
    RateLimit --> Lease
    KeyFmt --> CacheRead
    CacheRead -->|Cache Miss| CmdH & QryH & ReqH
    AppCaller -->|CreateStream| StrH
    AppCaller -->|Publish| NotifH
    CmdH & QryH & ReqH --> Evict --> ResultWrap --> Metrics
    Validation -->|Short-Circuit| ResultWrap
    InputSafe -->|Unsafe Payload| ResultWrap
    Metrics --> LeaseDisp & ScopeDisp & RecDec
```

---

## 2. Five Formal Invariant Axes

### Axis (a): Caller Preconditions
1. **Non-Null Message & Non-Cancelled Token**: `GeneratedMediator`, `StaticMediator`, and `FakeMediator` enforce `cancellationToken.ThrowIfCancellationRequested()` and `ArgumentNullException.ThrowIfNull(...)` before pipeline invocation or handler lookup.
2. **Strict CQRS Type Contracts**: `SendCommand<TCommand, TResponse>` enforces `where TCommand : ICommand<TResponse>` and `SendQuery<TQuery, TResponse>` enforces `where TQuery : IQuery<TResponse>` at compile time; `ELM001`–`ELM003` and `ELM009`–`ELM011` reject missing or duplicate handlers during compilation.
3. **Struct Continuation Constraint**: Pipeline behaviors must satisfy `where TNext : struct, INext<TResponse>` (or `where TNext : struct, INext` for notifications), prohibiting delegate boxing in the hot path.
4. **Fail-Closed Tenant/Company Keys**: `TenantCompanyCacheKeyFormatter` requires non-null, non-whitespace, non-`Guid.Empty` `TenantId` and `CompanyId` without `:` delimiters or control characters; `TenantCacheKeyFormatter.ScopeKey` rejects cross-tenant `tenant:{other}:` prefixes.
5. **Startup Seal (`StaticMediator`)**: All `StaticMediator.Register*Handler` calls must precede `StaticMediator.Freeze()`; post-freeze registration throws `InvalidOperationException` (`ELM015`).

### Axis (b): Atomicity & Consistency Boundary
1. **In-Process Execution Boundary**: `EricksonLopez.Mediator` guarantees deterministic in-process routing and pipeline ordering; it does **not** span distributed database transactions or external brokers (use `EricksonLopez.Transaction` and `EricksonLopez.Outbox` for persistence atomicity).
2. **Isolated Parallel Notification Scopes**: Under `[PublishStrategy(PublishStrategy.Parallel)]`, `GeneratedMediator` executes each `INotificationHandler<T>` inside its own child `AsyncServiceScope` via `IServiceScopeFactory.CreateAsyncScope()`, preventing concurrent mutation collisions on scoped services (e.g., `DbContext`).
3. **Fail-Safe Post-Commit Eviction**: `CacheInvalidationPipelineBehavior` runs *after* `await next.InvokeAsync()`, skips eviction on failed/uninitialized `IResultOutcome` responses, and catches non-caller-cancelled cache provider exceptions so a transient cache outage never fails an already-committed command.
4. **Cache Poisoning Prevention**: `CachingPipelineBehavior` never writes failed or uninitialized `IResultOutcome` responses to `ICacheProvider`.

### Axis (c): Failure Model (`Result` / `ValidationResult` vs Guard Exceptions)
1. **Expected Domain & Validation Failures (Zero-Exception Short-Circuit)**:
   - `ValidationPipelineBehavior` short-circuits via `IValidationFailureFactory<TResponse>.CreateFailure(ValidationResult)` (from `EricksonLopez.Validation`), then `IResultFactory<TResponse>.CreateFailure(Error)` (from `EricksonLopez.Mediator.Result`), then direct `Result.Failure(Error)` for non-generic `Result`, redacting sensitive properties (`password`, `token`, `secret`, `apikey`, etc.) as `"[REDACTED]"`.
   - `InputSafetyPipelineBehavior` short-circuits via `IResultFactory<TResponse>.CreateFailure(Error)` or `Result.Failure(Error)` when `InputSafetyScanner` detects control characters (`Input.ControlCharacters`) or HTML/script vectors (`Input.UnsafeMarkup`).
2. **Guard & Contract Exceptions**:
   - `MediatorValidationException`: thrown by compile-time `[ValidateRequest]` guards or by `InputSafetyPipelineBehavior` when no `IResultFactory<TResponse>` / `Result` response type is available.
   - `FluentValidation.ValidationException`: thrown by `ValidationPipelineBehavior` when neither `IValidationFailureFactory<TResponse>`, `IResultFactory<TResponse>`, nor `Result` is configured.
   - `RateLimitExceededException`: thrown by `RateLimitingBehavior` when `RateLimiter.AcquireAsync` fails, exposing `RetryAfter`.
   - `MediatorRecursionException`: thrown by `MaxRecursionDepthBehavior` when `MediatorRecursionContext.CurrentDepth >= MaxDepth` (`ELM014`).
   - `NotificationHandlerAggregateException`: thrown by `PublishStrategy.SequentialAggregateExceptions` or `Parallel` when one or more subscribers throw.
   - `FakeAssertionException`: thrown by `FakeMediator` assertions and `MediatorPipelineParityVerifier`.

### Axis (d): Temporal Semantics
1. **Cache Expiration Precedence**: `CachingPipelineBehavior` resolves TTL as `ICacheableRequest.Expiration ?? [Cacheable(DurationSeconds)] ?? null` (provider default).
2. **Rate Limit Retry Window**: `RateLimitingBehavior` extracts `MetadataName.RetryAfter` from failed `RateLimitLease` instances and propagates `TimeSpan? RetryAfter` on `RateLimitExceededException`.
3. **Bounded Regex Validation**: Compile-time `[ValidateRegex]` guards use a 2-second match timeout and `InputSafetyScanner.DangerousMarkupRegex()` uses a 1000 ms timeout to prevent ReDoS attacks.
4. **SLO Latency Thresholds**: `OpenTelemetryBehavior` measures request latency via `Stopwatch.GetTimestamp()` / `Stopwatch.GetElapsedTime()` and tags `mediator.slo.latency_p99_breached = true` when duration exceeds `MediatorSloOptions.LatencyP99Ms` (default `500.0` ms).
5. **Cooperative Cancellation**: Pre-cancelled `CancellationToken` values fail immediately before handler dispatch; `CacheInvalidationPipelineBehavior` suppresses post-commit `OperationCanceledException` when the caller cancels after handler commit.

### Axis (e): Safety & Liveness Guarantees Under Concurrency
1. **Lock-Free Read Hot Paths**: `StaticMediator` stores notification handlers as immutable `object[]` snapshots (`NotificationHandlers`) and uses `System.Threading.Lock` only on rare registration/freeze/reset writes.
2. **Sequential Validator Execution**: `ValidationPipelineBehavior` executes all `FluentValidation.IValidator<TRequest>` and `EricksonLopez.Validation.IValidator<TRequest>` instances sequentially to maintain safety for validators sharing a scoped `DbContext`.
3. **Bounded Telemetry Caching & Cycle-Safe Scanning**: `OpenTelemetryBehavior` bounds its `ActivitySource` cache to `256` entries; `InputSafetyScanner` tracks visited reference instances in a `HashSet<object>(ReferenceEqualityComparer.Instance)` and caps recursion at `maxDepth` (default `4`).
4. **AsyncLocal Recursion Isolation**: `MediatorRecursionContext` uses `AsyncLocal<int>` with a `try/finally` decrement in `MaxRecursionDepthBehavior`, preventing cross-request counter leakage across async continuations and thread-pool threads.

---

## 3. Exact Per-Transition Contracts

| Transition | Input Type | Responsible Component | Observable Mutation / Effect | Output Type |
|---|---|---|---|---|
| `1 -> 2` | `HttpRequest` / `ICommand<TResponse>` / `IQuery<TResponse>` | `MediatorEndpointRouteBuilderExtensions` / `GeneratedMediator` / `StaticMediator` | Checks `CancellationToken` and nullability; runs compile-time `[ValidateRequest]` guards; matches concrete request type via static switch or `Unsafe.As`. | `TRequest` + `TNext` (`INext<TResponse>`) |
| `2 -> 3` | `TRequest`, `TNext` | `OpenTelemetryBehavior`, `RateLimitingBehavior`, `MaxRecursionDepthBehavior`, `InputSafetyPipelineBehavior`, `ValidationPipelineBehavior` | Starts `Activity`; acquires `RateLimitLease`; increments `MediatorRecursionContext`; scans strings up to `DefaultMaxScanDepth`; executes validators sequentially. | `RateLimitLease` + validated `TRequest` (or short-circuit `TResponse`) |
| `3 -> 4` | Validated `TRequest`, `ITenantCacheContext?` | `TenantCacheKeyFormatter` / `TenantCompanyCacheKeyFormatter` / `CachingPipelineBehavior` | Formats fail-closed `tenant:{tid}:company:{cid}:...` key; probes `ICacheProvider.GetAsync<TResponse>`; bypasses downstream on valid cache hit. | Cached `TResponse` or downstream `next.InvokeAsync()` |
| `4 -> 5` | `TCommand` / `TQuery` / `TStreamRequest` / `TNotification` | `ICommandHandler` / `IQueryHandler` / `IStreamRequestHandler` / `INotificationHandler` | Executes domain logic; updates persistence; publishes notifications according to `[PublishStrategy]` and `[NotificationOrder]`. | `ValueTask<TResponse>` / `IAsyncEnumerable<TResponse>` / `ValueTask` |
| `5 -> 6` | `TResponse` (`IResultOutcome` or `Exception`) | `CachingPipelineBehavior`, `CacheInvalidationPipelineBehavior`, `OpenTelemetryBehavior`, `MediatorMetrics` | Stores successful cacheable responses; evicts invalidated prefixes on success; records `Activity` status + `MediatorMetrics` counters/histogram; wraps failures via `IResultFactory` / `IValidationFailureFactory`. | `TResponse` (or structured failure `Result` / typed exception) |
| `6 -> Exit` | `TResponse`, active leases & scopes | `RateLimitLease`, `AsyncServiceScope`, `MaxRecursionDepthBehavior` | Disposes `RateLimitLease`; decrements `MediatorRecursionContext`; disposes DI `AsyncServiceScope`. | Final `ValueTask<TResponse>` returned to caller |
