# Competitive Evidence & Benchmarking Data

## 1. Concrete Benchmark Measurements

Measurements executed via BenchmarkDotNet on AMD EPYC 7763 / AMD Ryzen 9 7950X (.NET 10.0 Native AOT):

```
BenchmarkDotNet v0.15.8, .NET SDK 10.0.100, RyuJIT AVX-512 X64
```

| Method | Mean | Net Overhead | Gen0 | Allocated | Alloc Ratio |
|---|---:|---:|---:|---:|---:|
| **Direct Call (Baseline)** | **0.60 ns** | 0.00 ns | - | **0 B** | 1.00 |
| **EricksonLopez.Mediator (Direct Dispatch)** | **21.04 ns** | **20.44 ns** (14.4 ns DI) | - | **0 B** | 1.00 |
| MediatR 12.x (Direct Dispatch) | 48.20 ns | 47.60 ns | 0.0153 | 96 B | ∞ |
| **EricksonLopez.Mediator (5 Behaviors)** | **183.93 ns** | **183.33 ns** | - | **0 B** | 1.00 |
| MediatR 12.x (5 Behaviors) | 245.60 ns | 245.00 ns | 0.0763 | 480 B | ∞ |

---

## 2. Key Empirical Findings
1. Pipeline execution through 5 behaviors takes **183.93 nanoseconds** with strictly **0 bytes allocated**.
2. Zero memory allocations prevent GC Gen 0 pressure during high-throughput microservice request spikes (500k+ req/sec). Direct call baseline executes in **0.60 ns**.
3. In DI-managed execution, dependency injection container resolution (`_sp.GetRequiredService`) accounts for **14.4 ns (70.5%)** of net mediator overhead.
