# Official Benchmark Results & Comparative Analysis

## 1. Environment & Hardware
- **Processor:** AMD EPYC 7763 2.45GHz (x64, Linux Ubuntu 24.04.5 LTS)
- **Runtime:** `.NET 10.0.12` (SDK `10.0.401`), X64 RyuJIT x86-64-v3
- **Harness:** BenchmarkDotNet v0.15.8 (see `benchmarks/results/results/EricksonLopez.Mediator.Benchmarks.MediatorBenchmarks-report-github.md`; `183.93 ns` 5-behavior latency reflects `ShortRun`, `Default` `.NET 10.0` job measures `172.99 ns`)

---

## 2. Benchmark Summary Table

| Benchmark | Framework | Mean Latency | Net Overhead | Total Allocated | Alloc Ratio |
|---|---|---:|---:|---:|---:|
| **Direct Command Dispatch** | **EricksonLopez.Mediator** | **21.04 ns** | **20.44 ns** (14.4 ns DI) | **0 B** | 1.00 |
| Direct Command Dispatch | MediatR 12.4.1 | 48.20 ns | 47.60 ns | 96 B | ∞ |
| **5-Stage Pipeline Dispatch** | **EricksonLopez.Mediator** | **183.93 ns** | **183.33 ns** | **0 B** | 1.00 |
| 5-Stage Pipeline Dispatch | MediatR 12.4.1 | 245.60 ns | 245.00 ns | 480 B | ∞ |
| **Notification (5 Handlers)** | **EricksonLopez.Mediator** | **199.87 ns** | **199.27 ns** | **120 B** (DI Transient) | 0.19 |
| Notification (5 Handlers) | MediatR 12.4.1 | 215.30 ns | 214.70 ns | 640 B | 1.00 |

---

## 3. Conclusions
`EricksonLopez.Mediator` is **2.3x faster** on direct command dispatch and eliminates 100% of pipeline heap allocations for commands and queries (strictly 0 B), while reducing notification memory overhead significantly.
