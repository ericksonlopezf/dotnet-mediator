# Architecture Overview — EricksonLopez.Mediator & EricksonLopez.Validation

`EricksonLopez.Mediator` and `EricksonLopez.Validation` form a high-performance, zero-allocation, Native AOT-first CQRS mediation and validation ecosystem for .NET 10 LTS.

---

## 1. High-Level Architectural Vision

Unlike traditional mediator implementations in .NET that rely on runtime reflection, runtime assembly scanning, delegate closures, and boxing, `EricksonLopez.Mediator` moves routing, pipeline weaving, and DI registration to **compile time** using **Roslyn Incremental Source Generators** (`EricksonLopez.Mediator.Generator`).

### End-to-End Compile-Time & Runtime Flow

```mermaid
flowchart LR
    subgraph CompileTime["Compile Time (Roslyn Source Generator)"]
        Code["Commands, Queries, Handlers, Behaviors"] --> SG["EricksonLopez.Mediator.Generator"]
        SG --> GM["GeneratedMediator.g.cs"]
        SG --> DI["GeneratedMediatorExtensions.g.cs"]
    end

    subgraph RuntimeExec["Runtime Execution (Zero Reflection / Native AOT)"]
        Caller["Caller / Endpoint / Service"] --> ISender["ISender / IMediator"]
        ISender --> GM
        GM --> Pipeline["Struct INext&lt;TResponse&gt; Pipeline"]
        Pipeline --> Handler["Concrete Handler Execution"]
    end
```

### Package & Layer Topology

```mermaid
flowchart TD
    Core["EricksonLopez.Mediator (Core Abstractions & StaticMediator)"]
    Generator["EricksonLopez.Mediator.Generator (netstandard2.0 Roslyn Analyzer & Generator)"] -.->|"Weaves & Analyzes"| Core
    ValidationContracts["EricksonLopez.Validation (Vendor-Neutral BCL Contracts)"]
    AspNetCore["EricksonLopez.Mediator.AspNetCore (Minimal APIs)"] --> Core
    ResultPkg["EricksonLopez.Mediator.Result (IResultFactory & InputSafetyScanner)"] --> Core
    OTel["EricksonLopez.Mediator.OpenTelemetry (Tracing, Metrics & SLOs)"] --> Core
    RateLimit["EricksonLopez.Mediator.RateLimiting (System.Threading.RateLimiting)"] --> Core
    Caching["EricksonLopez.Mediator.Caching (Caching, Invalidation & Tenant Keys)"] --> Core
    Testing["EricksonLopez.Mediator.Testing (FakeMediator, DelegateNext & ParityVerifier)"] --> Core
    FluentVal["EricksonLopez.Mediator.FluentValidation (ValidationPipelineBehavior)"] --> Core
    FluentVal --> ResultPkg
    FluentVal --> ValidationContracts
```

| Package | Purpose | Runtime Dependencies | AOT Ready |
|---|---|---|---|
| `EricksonLopez.Mediator` | Core contracts (`ICommand`, `IQuery`, `INotification`, `IStreamRequest`, `IMediator`, `ISender`, `IPublisher`, `INext`), `MaxRecursionDepthBehavior`, `MediatorHealthCheck`, and `StaticMediator` | `Microsoft.Extensions.DependencyInjection.Abstractions`, `Microsoft.Extensions.Diagnostics.HealthChecks.Abstractions` | Yes (100%) |
| `EricksonLopez.Mediator.Generator` | Incremental Roslyn Source Generator (`netstandard2.0`) emitting `GeneratedMediator`, `AddEricksonLopezMediator()`, factories, and diagnostics (`ELM001`–`ELM014`) | Roslyn compile-time analyzer only | N/A |
| `EricksonLopez.Validation` | Vendor-neutral BCL-only validation contracts (`IValidator<TRequest>`, `ValidationResult`, `ValidationFailure`, `IValidationFailureFactory<TResponse>`) (`ADR-048`) | None (BCL-only) | Yes (100%) |
| `EricksonLopez.Mediator.AspNetCore` | Minimal API endpoint mapping extensions (`MapCommand`, `MapQuery`) | `EricksonLopez.Mediator`, `Microsoft.AspNetCore.App` | Partial (`[RequiresUnreferencedCode]`) |
| `EricksonLopez.Mediator.Caching` | `CachingPipelineBehavior`, `CacheInvalidationPipelineBehavior`, `TenantCacheKeyFormatter`, `TenantCompanyCacheKeyFormatter` | `EricksonLopez.Mediator`, `EricksonLopez.Caching`, `EricksonLopez.Result` | Yes (100%) |
| `EricksonLopez.Mediator.FluentValidation` | Zero-reflection `ValidationPipelineBehavior<TRequest, TResponse>`, `ResultValidationFailureFactory`, `ValidationErrorMapper` | `EricksonLopez.Mediator`, `EricksonLopez.Mediator.Result`, `EricksonLopez.Validation`, `EricksonLopez.Result.FluentValidation` | Partial (`EX-AOT-PARTIAL`: Behavior & Factories 100%; assembly scanner marked `[RequiresUnreferencedCode]`) |
| `EricksonLopez.Mediator.OpenTelemetry` | `OpenTelemetryBehavior`, `OpenTelemetryNotificationBehavior`, `MediatorMetrics`, `MediatorOpenTelemetryOptions`, `MediatorSloOptions` | `EricksonLopez.Mediator`, `OpenTelemetry.Api`, `EricksonLopez.Result` | Yes (100%) |
| `EricksonLopez.Mediator.RateLimiting` | `RateLimitingBehavior<TRequest, TResponse>` and `RateLimitExceededException` | `EricksonLopez.Mediator`, `System.Threading.RateLimiting` | Yes (100%) |
| `EricksonLopez.Mediator.Result` | `IResultFactory<TResponse>`, `InputSafetyPipelineBehavior<TRequest, TResponse>`, `InputSafetyScanner` | `EricksonLopez.Mediator`, `EricksonLopez.Result` | Yes (100%) |
| `EricksonLopez.Mediator.Testing` | `FakeMediator`, `DelegateNext`, `DelegateNext<TResponse>`, `MediatorPipelineParityVerifier`, `FakeAssertionException` | `EricksonLopez.Mediator`, `Microsoft.Extensions.DependencyInjection.Abstractions` | Test-only |

---

## 2. Structural Contract Model

```mermaid
classDiagram
    class IMediator
    class ISender {
        +Send(ICommand~TResponse~, CancellationToken)
        +SendCommand(TCommand, CancellationToken)
        +Send(IQuery~TResponse~, CancellationToken)
        +SendQuery(TQuery, CancellationToken)
        +CreateStream(IStreamRequest~TResponse~, CancellationToken)
    }
    class IPublisher {
        +Publish(TNotification, CancellationToken)
    }
    class IPipelineBehavior~TRequest, TResponse~ {
        +Handle(TRequest, TNext, CancellationToken)
    }
    class IValidator~TRequest~ {
        +ValidateAsync(TRequest, CancellationToken)
    }
    class IValidationFailureFactory~TResponse~ {
        +CreateFailure(ValidationResult)
    }
    class IResultFactory~TResponse~ {
        +CreateFailure(Error)
    }
    IMediator --|> ISender
    IMediator --|> IPublisher
    ValidationPipelineBehavior --> IValidator~TRequest~
    ValidationPipelineBehavior --> IValidationFailureFactory~TResponse~
    ValidationPipelineBehavior --> IResultFactory~TResponse~
    ValidationPipelineBehavior ..|> IPipelineBehavior~TRequest, TResponse~
    InputSafetyPipelineBehavior --> IResultFactory~TResponse~
    InputSafetyPipelineBehavior ..|> IPipelineBehavior~TRequest, TResponse~
```

---

## 3. Core Dispatch Architecture

### 3.1 Runtime Request / Response Sequence

```mermaid
sequenceDiagram
    autonumber
    participant Caller
    participant Mediator as "GeneratedMediator (switch dispatch)"
    participant Behavior as "IPipelineBehavior<TReq, TRes>"
    participant Next as "readonly struct INext<TRes>"
    participant Handler as "ICommandHandler / IQueryHandler"

    Caller->>Mediator: "Send(command, ct)"
    Note over Mediator: "Direct type-switch matching (0 reflection)"
    Mediator->>Behavior: "Handle(request, nextStruct, ct)"
    Behavior->>Next: "InvokeAsync()"
    Next->>Handler: "Handle(request, ct)"
    Handler-->>Next: "ValueTask<TResponse>"
    Next-->>Behavior: "ValueTask<TResponse>"
    Behavior-->>Mediator: "ValueTask<TResponse>"
    Mediator-->>Caller: "ValueTask<TResponse>"
```

#### Key Performance Mechanics
1. **Direct Switch Matching**: Dispatches requests via a compile-time C# pattern match, eliminating `MethodInfo.Invoke` and `MakeGenericMethod`.
2. **Struct Continuations (`INext<TResponse>`)**: The pipeline chain uses unboxed `struct` continuations. Calling `next.InvokeAsync()` is direct and inlinable by RyuJIT and Native AOT, resulting in **0 heap allocations** on synchronous completion paths.
3. **`ValueTask<TResponse>`**: Synchronous completions and cache hits avoid `Task` heap allocations.
4. **Default Lifetimes (`ADR-037`)**: `AddEricksonLopezMediator()` registers `IMediator`, `ISender`, and `IPublisher` as `ServiceLifetime.Scoped` by default (configurable via `lifetime`), while handlers and behaviors default to `HandlerLifetime.Transient` unless decorated with `[ServiceLifetime(HandlerLifetime.Scoped)]` or `[ServiceLifetime(HandlerLifetime.Singleton)]`.

---

## 4. Notification & Domain Event Dispatching

```mermaid
flowchart TD
    Pub["IPublisher.Publish(notification, ct)"] --> Strategy{"PublishStrategyAttribute"}
    Strategy -->|"Sequential (Default)"| Seq["Sequential Handler Invocations (ordered by NotificationOrder)"]
    Strategy -->|"Parallel"| Par["Task.WhenAll in isolated AsyncServiceScope per handler"]
    Strategy -->|"SequentialAggregateExceptions"| Agg["Sequential try/catch -> NotificationHandlerAggregateException"]
```

---

## 5. Architectural Boundaries (What This Library Is NOT)

- **NOT an Outbox / Inbox framework**: Durable dual-write guarantees belong in `EricksonLopez.Outbox`.
- **NOT a Distributed Message Broker**: Network transports belong in `EricksonLopez.Messaging`.
- **NOT a Resilience Policy Engine**: Retry, circuit-breaker, and timeout policies belong in `EricksonLopez.Resilience.Mediator` (`ADR-036`; `EricksonLopez.Mediator.Polly` was removed in `v3.0.0`).
- **NO Runtime Reflection in Core Hot Path**: `EricksonLopez.Mediator` uses zero `Assembly.GetTypes()` or `MakeGenericMethod` at runtime.

---

## 6. State Machine: Request Lifecycle

```mermaid
stateDiagram-v2
    [*] --> Received : "ISender.Send() / SendCommand() / SendQuery()"
    Received --> Validating : "[ValidateRequest] attribute present"
    Validating --> ValidationFailed : "Constraint violated"
    Validating --> Dispatching : "All constraints satisfied"
    ValidationFailed --> [*] : "MediatorValidationException thrown"
    Received --> Dispatching : "No [ValidateRequest]"
    Dispatching --> BehaviorPipeline : "Global + Specific behaviors present"
    Dispatching --> HandlerExecution : "No behaviors registered"
    BehaviorPipeline --> HandlerExecution : "All behaviors invoke next.InvokeAsync()"
    BehaviorPipeline --> ShortCircuited : "Cache hit or IValidationFailureFactory / IResultFactory"
    ShortCircuited --> [*] : "Cached or Failure Result returned"
    HandlerExecution --> Completed : "ValueTask<TResponse> returned"
    HandlerExecution --> Failed : "Exception thrown"
    Completed --> [*] : "Success response returned to caller"
    Failed --> [*] : "Exception propagated to caller"
```

---

## 7. State Machine: Notification Lifecycle

```mermaid
stateDiagram-v2
    [*] --> Published : "IPublisher.Publish()"
    Published --> StrategySelection : "Read [PublishStrategy] and [NotificationOrder]"
    StrategySelection --> Sequential : "PublishStrategy.Sequential (default)"
    StrategySelection --> Parallel : "PublishStrategy.Parallel"
    StrategySelection --> SequentialAgg : "PublishStrategy.SequentialAggregateExceptions"
    Sequential --> HandlerLoop : "Execute handlers in ascending order"
    HandlerLoop --> [*] : "Completed or fail-fast exception"
    Parallel --> ConcurrentScopes : "Task.WhenAll with child AsyncServiceScope"
    ConcurrentScopes --> [*] : "Completed or NotificationHandlerAggregateException"
    SequentialAgg --> AggregateLoop : "Execute all handlers and collect errors"
    AggregateLoop --> [*] : "Completed or NotificationHandlerAggregateException"
```

---

## 8. Error Handling Decision Tree

```mermaid
flowchart TD
    Request["Request enters pipeline"] --> PreCheck{"Pre-flight check (null / CancellationToken)"}
    PreCheck -->|"Failed"| GuardEx["Throw ArgumentNullException or OperationCanceledException"]
    PreCheck -->|"Passed"| CompileVal{"[ValidateRequest] fails?"}
    CompileVal -->|"Yes"| ValEx["Throw MediatorValidationException"]
    CompileVal -->|"No"| Behaviors["Pipeline Behaviors (OTel / RateLimit / Recursion / InputSafety / Validation / Caching)"]
    Behaviors -->|"Rate limit denied"| RateEx["Throw RateLimitExceededException (RetryAfter)"]
    Behaviors -->|"Depth >= MaxDepth"| RecEx["Throw MediatorRecursionException"]
    Behaviors -->|"Unsafe input or invalid"| FactoryCheck{"Failure factory or Result?"}
    FactoryCheck -->|"Yes"| ShortCircuit["Return Failure Result via IValidationFailureFactory / IResultFactory"]
    FactoryCheck -->|"No"| PipeEx["Throw MediatorValidationException or ValidationException"]
    Behaviors -->|"Pass"| Handler["ICommandHandler / IQueryHandler"]
    Handler -->|"Returns ValueTask<TResponse>"| Evict["CacheInvalidationPipelineBehavior (fail-safe post-commit)"]
    Evict --> Caller["Return response to caller"]
```
