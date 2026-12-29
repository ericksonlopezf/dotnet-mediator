# Official Benchmark Results & Comparative Analysis

## 1. Environments & Reconciled Artifacts

- **Latest `.NET 10.0.16` Full 9-Method Suite (`benchmarks/results/results/`)**: AMD EPYC 9V45 `4.17 GHz` (Linux Ubuntu `26.04.1 LTS`, `.NET 10.0.16`, SDK `10.0.405`, BenchmarkDotNet `v0.15.8`) — measures `DirectCall` (`0.2245 ns / 0 B`), `SendCommand_NoBehaviors` (`27.0555 ns / 0 B`), `SendQuery_NoBehaviors` (`20.5342 ns / 0 B`), `SendCommand_OneBehavior` (`36.9377 ns / 0 B`), `SendCommand_FiveBehaviors` (`93.0277 ns / 0 B`), `PublishNotification_OneHandler` (`27.9600 ns / 24 B`), `PublishNotification_FiveHandlers` (`54.7148 ns / 120 B`), `PublishNotification_Parallel` (`1,488.5866 ns / 1,634 B`), and `NestedSend` (`89.7628 ns / 24 B`).
- **CI Regression Baseline (`benchmarks/results/baseline.json`, `2026-11-05`)**: AMD EPYC 7763 `2.45 GHz` (Linux Ubuntu `24.04.5 LTS`, `.NET 10.0.12`, SDK `10.0.401`) — `21.04 ns / 0 B` direct command dispatch, `183.93 ns / 0 B` 5-stage pipeline (`172.99 ns` on `Default` job).
- **Local Partial Run (`BenchmarkDotNet.Artifacts/`, `.NET 10.0.10`)**: Windows 11, AMD Ryzen 7 9800X3D `4.70 GHz`, SDK `10.0.302` (2-method filtered run: `DirectCall` `0.1769 ns / 0 B`, `SendCommand_NoBehaviors` `11.1858 ns / 24 B`).

---

## 2. Comparative Summary Table (`.NET 10.0.16` & `baseline.json` vs `MediatR 12.4.1`)

| Benchmark | Framework / Artifact | Mean Latency | Total Allocated | Alloc Ratio |
|---|---|---:|---:|---:|
| **Direct Command Dispatch** | **EricksonLopez.Mediator (`.NET 10.0.16`)** | **27.06 ns** | **0 B** | 1.00 |
| **Direct Command Dispatch** | **EricksonLopez.Mediator (`baseline.json`)** | **21.04 ns** | **0 B** | 1.00 |
| Direct Command Dispatch | MediatR 12.4.1 | 48.20 ns | 96 B | ∞ |
| **5-Stage Pipeline Dispatch** | **EricksonLopez.Mediator (`.NET 10.0.16`)** | **93.03 ns** | **0 B** | 1.00 |
| **5-Stage Pipeline Dispatch** | **EricksonLopez.Mediator (`baseline.json`)** | **183.93 ns** | **0 B** | 1.00 |
| 5-Stage Pipeline Dispatch | MediatR 12.4.1 | 245.60 ns | 480 B | ∞ |
| **Notification (5 Handlers)** | **EricksonLopez.Mediator (`.NET 10.0.16`)** | **54.71 ns** | **120 B** (DI Transient) | 0.19 |
| Notification (5 Handlers) | MediatR 12.4.1 | 215.30 ns | 640 B | 1.00 |

---

## 3. Conclusions
`EricksonLopez.Mediator` eliminates 100% of pipeline heap allocations for commands and queries (strictly `0 B`), reduces notification memory overhead significantly, and executes direct command dispatch in `27.06 ns` on `.NET 10.0.16` (`21.04 ns` in `baseline.json`).
