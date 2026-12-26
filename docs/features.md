# Core Features & Architecture Capabilities

## 1. Core Engine Capabilities
1. **Direct In-Memory Dispatch**: Ultra-low latency (21.04 ns dispatch / 0.60 ns direct call) message delivery directly to handlers via pre-compiled call chains with 0 B heap allocation.
2. **Sequential, Parallel & Aggregated Publishing**: Full control over notification execution with `Sequential`, `Parallel` (child scope isolated), and `SequentialAggregateExceptions` strategies, deterministic with `[NotificationOrder]`.
3. **Railway-Oriented Result Short-Circuiting**: Middleware behaviors (such as FluentValidation) can construct error results directly via `IResultFactory<TResponse>` without throwing exceptions.
4. **Compile-Time Roslyn Invariant Verifier**: Emits compile-time diagnostics (`ELM001` - `ELM013`) for missing handlers, duplicate registrations, captive dependencies (`ELM012`), and mutable contracts (`ELM013`).
