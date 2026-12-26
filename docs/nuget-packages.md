# Official NuGet Packages Matrix

| Package ID | Candidate Version | NuGet Baseline | Target Frameworks | Description |
|---|---|---|---|---|
| `EricksonLopez.Mediator` | `3.0.0` | `2.0.0` | `net10.0` | Core CQRS in-process mediator abstractions, struct continuations, and `StaticMediator`. |
| `EricksonLopez.Mediator.Generator` | `3.0.0` | `2.0.0` | `netstandard2.0` | Roslyn Incremental Source Generator and Diagnostic Analyzers (`ELM001`–`ELM015`). |
| `EricksonLopez.Mediator.Caching` | `3.0.0` | — | `net10.0` | High-performance query caching and invalidation pipeline behaviors. |
| `EricksonLopez.Validation` | `3.0.0` | — | `net10.0` | Vendor-neutral, BCL-only Native AOT validation contracts (`ADR-048`). |
| `EricksonLopez.Mediator.FluentValidation` | `3.0.0` | `2.0.0` | `net10.0` | Zero-reflection, Native AOT FluentValidation and unified validation pipeline behavior. |
| `EricksonLopez.Mediator.OpenTelemetry` | `3.0.0` | `2.0.0` | `net10.0` | Native OpenTelemetry tracing and metrics instrumentation. |
| `EricksonLopez.Mediator.RateLimiting` | `3.0.0` | `2.0.0` | `net10.0` | In-process concurrency and token bucket rate limiter behavior. |
| `EricksonLopez.Mediator.Result` | `3.0.0` | `2.0.0` | `net10.0` | Functional Railway-Oriented `Result<T>` error mapping. |
| `EricksonLopez.Mediator.AspNetCore` | `3.0.0` | `2.0.0` | `net10.0` | Minimal API endpoint routing extensions (`MapCommand`, `MapQuery`). |
| `EricksonLopez.Mediator.Testing` | `3.0.0` | `2.0.0` | `net10.0` | Test pipeline mocks (`DelegateNext`), `FakeMediator`, and zero-allocation assertions. |

> `EricksonLopez.Mediator.Polly` was removed in `3.0.0` per `ADR-036`; migrate to `EricksonLopez.Resilience.Mediator`.
