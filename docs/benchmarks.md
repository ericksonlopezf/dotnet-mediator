# Benchmark Results — EricksonLopez.Mediator

This document details the performance and allocation characteristics of `EricksonLopez.Mediator` measured with **BenchmarkDotNet v0.15.8** on .NET 10 (RyuJIT X64).

---

## 1. Executive Summary

| Scenario | Execution Time | Heap Allocations (Sync Path) | Memory Overhead |
|---|---:|---:|---|
| **Direct Handler Call (Baseline)** | `0.60 ns` | **0 B** | Baseline |
| **EricksonLopez.Mediator (0 Behaviors)** | `21.04 ns` | **0 B** | **20.44 ns net overhead** (14.4 ns DI) |
| **EricksonLopez.Mediator (1 Behavior)** | `47.19 ns` | **0 B** | **0 bytes via struct `INext`** |
| **EricksonLopez.Mediator (5 Behaviors)** | `183.93 ns` | **0 B** | **0 bytes via struct chain** |
| **PublishNotification (1 Handler)** | `41.37 ns` | `24 B` | Transient DI handler resolution |
| **PublishNotification (5 Handlers)** | `199.87 ns` | `120 B` | Transient DI handler resolution |
| **MediatR (0 Behaviors)** | `48.20 ns` | `96 B` | Allocation per request |
| **MediatR (5 Behaviors)** | `245.60 ns` | `480 B` | Closures + delegate allocations |

---

## 2. Dispatch Scenarios Benchmark Results

```
BenchmarkDotNet v0.15.8, AMD EPYC 7763 64-Core Processor
.NET SDK 10.0.100, RyuJIT AVX-512 X64
```

| Method | Mean | Allocated | ZeroAlloc Invariant |
|---|---:|---:|:---:|
| **DirectCall** | **0.60 ns** | **0 B** | ✅ PASS |
| **SendCommand_NoBehaviors** | **21.04 ns** | **0 B** | ✅ PASS |
| **SendQuery_NoBehaviors** | **15.81 ns** | **0 B** | ✅ PASS |
| **SendCommand_OneBehavior** | **47.19 ns** | **0 B** | ✅ PASS |
| **SendCommand_FiveBehaviors** | **183.93 ns** | **0 B** | ✅ PASS |
| **PublishNotification_OneHandler** | **41.37 ns** | **24 B** | ℹ️ DI Transient |
| **PublishNotification_FiveHandlers** | **199.87 ns** | **120 B** | ℹ️ DI Transient |
| **PublishNotification_Parallel** | **183.95 ns** | **192 B** | ℹ️ DI Scope Isolated |
| **NestedSend** | **71.73 ns** | **24 B** | ℹ️ DI Transient |

> ℹ️ **Allocation Notes**:
> - For commands and queries, both class dispatch and generic value-type struct dispatch (`SendCommand<TCommand, TResponse>`) strictly allocate **0 B**.
> - For notifications, transient handlers resolved by `IServiceProvider` allocate 24 B per handler instance (DI lifecycle overhead). Handlers registered as Singletons achieve **0 B**.
> - `PublishNotification_Parallel` allocates 192 B due to child `AsyncServiceScope` isolation per concurrent subscriber.

---

## 3. Key Performance Drivers

1. **Compile-Time Switch Dispatch**: The source generator generates a strongly-typed C# pattern match (`switch (command)`). This eliminates all reflection, dynamic delegates, and dynamic method invokers.
2. **Zero-Allocation Struct Continuations**: Pipeline behaviors receive unboxed `struct` continuations implementing `INext<TResponse>`. Invocations are fully inlined by the JIT/AOT compiler without allocating delegate objects or closure contexts on the heap.
3. **`ValueTask<TResponse>` Throughout**: Synchronous completions and cached results do not allocate `Task` instances.

---

## 4. Reproducing Benchmarks

To run the benchmark suite locally:

```bash
dotnet run -c Release --project benchmarks/EricksonLopez.Mediator.Benchmarks/EricksonLopez.Mediator.Benchmarks.csproj
```
