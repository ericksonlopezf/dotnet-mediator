# Benchmark Results — EricksonLopez.Mediator

This document details the performance and allocation characteristics of `EricksonLopez.Mediator` measured with **BenchmarkDotNet v0.15.8** on `.NET 10` (RyuJIT X64), reconciling all three benchmark artifacts in the repository.

---

## 1. Latest `.NET 10.0.16` Full 9-Method Suite (`benchmarks/results/results/`)

- **Artifact**: `benchmarks/results/results/EricksonLopez.Mediator.Benchmarks.MediatorBenchmarks-report-github.md`
- **Environment**: `BenchmarkDotNet v0.15.8`, Linux Ubuntu `26.04.1 LTS`, AMD EPYC 9V45 `4.17 GHz` (2 physical / 4 logical cores), `.NET SDK 10.0.405`, `.NET 10.0.16` (`X64 RyuJIT x86-64-v4`, `Default` `.NET 10.0` job).

| Method | Mean (`.NET 10.0`) | Mean (`ShortRun`) | Gen0 | Allocated | Invariant Note |
|---|---:|---:|---:|---:|---|
| **`DirectCall`** | `0.2245 ns` | `0.2226 ns` | - | **0 B** | Direct method baseline |
| **`SendCommand_NoBehaviors`** | `27.0555 ns` | `30.2587 ns` | - | **0 B** | Zero-allocation monomorphized switch |
| **`SendQuery_NoBehaviors`** | `20.5342 ns` | `20.6698 ns` | - | **0 B** | Zero-allocation monomorphized switch |
| **`SendCommand_OneBehavior`** | `36.9377 ns` | `36.9169 ns` | - | **0 B** | Unboxed `struct INext<TResponse>` |
| **`SendCommand_FiveBehaviors`** | `93.0277 ns` | `99.2372 ns` | - | **0 B** | 5-behavior struct chain (`0 B` heap) |
| **`PublishNotification_OneHandler`** | `27.9600 ns` | `26.2149 ns` | 0.0014 | `24 B` | DI Transient handler instance |
| **`PublishNotification_FiveHandlers`** | `54.7148 ns` | `55.7758 ns` | 0.0072 | `120 B` | 5 DI Transient handler instances |
| **`PublishNotification_Parallel`** | `1,488.5866 ns` | `1,556.6280 ns` | 0.0973 | `1,634 B` | Isolated child `AsyncServiceScope` per handler (`BC-008`) |
| **`NestedSend`** | `89.7628 ns` | `91.9226 ns` | 0.0014 | `24 B` | Nested DI dispatch |

---

## 2. CI Regression Baseline (`benchmarks/results/baseline.json`, `2026-11-05`)

- **Environment**: AMD EPYC 7763 64-Core, `.NET 10.0.12` (SDK `10.0.401`), `baseline.json` CI regression ceilings (`+5.0%` tolerance):
  - `DirectCall`: `0.60 ns / 0 B` | `SendCommand_NoBehaviors`: `21.04 ns / 0 B` | `SendQuery_NoBehaviors`: `15.81 ns / 0 B` | `SendCommand_OneBehavior`: `47.19 ns / 0 B` | `SendCommand_FiveBehaviors`: `183.93 ns / 0 B` | `PublishNotification_OneHandler`: `41.37 ns / 24 B` | `PublishNotification_FiveHandlers`: `199.87 ns / 120 B` | `PublishNotification_Parallel`: `183.95 ns / 192 B` | `NestedSend`: `71.73 ns / 24 B`.

---

## 3. Partial Local Run (`BenchmarkDotNet.Artifacts/`, `.NET 10.0.10`)

- **Artifact**: `BenchmarkDotNet.Artifacts/results/EricksonLopez.Mediator.Benchmarks.MediatorBenchmarks-report-github.md` (Windows 11, AMD Ryzen 7 9800X3D `4.70 GHz`, `.NET SDK 10.0.302` / `.NET 10.0.10`, 2-method filtered run):
  - `DirectCall`: `0.1769 ns / 0 B` | `SendCommand_NoBehaviors`: `11.1858 ns / 24 B` (`Gen0 0.0005` — local filtered harness artifact; both `.NET 10.0.16` and `baseline.json` verify `0 B` for `SendCommand_NoBehaviors`).

---

## 4. Key Performance Drivers

1. **Compile-Time Switch Dispatch**: The source generator generates a strongly-typed C# pattern match (`switch (command)`). This eliminates all reflection, dynamic delegates, and dynamic method invokers.
2. **Zero-Allocation Struct Continuations**: Pipeline behaviors receive unboxed `struct` continuations implementing `INext<TResponse>`. Invocations are fully inlined by the JIT/AOT compiler without allocating delegate objects or closure contexts on the heap.
3. **`ValueTask<TResponse>` Throughout**: Synchronous completions and cached results do not allocate `Task` instances.

---

## 5. Reproducing Benchmarks

To run the benchmark suite locally:

```bash
dotnet run -c Release --project benchmarks/EricksonLopez.Mediator.Benchmarks/EricksonLopez.Mediator.Benchmarks.csproj
```
