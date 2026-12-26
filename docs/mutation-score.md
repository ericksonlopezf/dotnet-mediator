# Mutation Testing Score & Fault Injection Metrics

## 1. Stryker.NET Mutation Quality Gates

| Project | Total Mutants | Mutants Killed (incl. Timeout) | Mutants Survived | Mutation Score | Gate Status |
|---|---:|---:|---:|---:|:---:|
| `EricksonLopez.Mediator` (Core) | 140 | 140 | 0 | **100.00%** | ✅ HIGH (100%) |
| `EricksonLopez.Mediator.AspNetCore` | 8 | 8 | 0 | **100.00%** | ✅ HIGH (100%) |
| `EricksonLopez.Mediator.RateLimiting` | 10 | 10 | 0 | **100.00%** | ✅ HIGH (100%) |
| `EricksonLopez.Mediator.Testing` | 112 | 111 | 1 | **99.11%** | ✅ LOW (>=98%) |
| `EricksonLopez.Mediator.Caching` | 141 | 139 | 2 | **98.58%** | ✅ LOW (>=98%) |
| `EricksonLopez.Validation` | 38 | 37 | 1 | **97.37%** | ✅ PASS (>=95%) |
| `EricksonLopez.Mediator.Result` | 74 | 71 | 3 | **95.95%** | ✅ PASS (>=95%) |
| `EricksonLopez.Mediator.OpenTelemetry` | 110 | 105 | 5 | **95.45%** | ✅ PASS (>=95%) |
| `EricksonLopez.Mediator.Generator` | 2,261 | 2,152 | 109 | **95.18%** | ✅ PASS (>=95%) |
| `EricksonLopez.Mediator.FluentValidation` | 185 | 176 | 9 | **95.14%** | ✅ PASS (>=95%) |

**Consolidated v3.0.0 Score**: `2,949 / 3,079` tested mutants killed (**95.78%**, `0` `NoCoverage`).

---

## 2. CI/CD Enforcement & Policy

The GitHub Actions workflow `mutation-testing.yml` executes Stryker.NET across all 10 active packages using:
- **Threshold Policy**: `{ "high": 100, "low": 98, "break": 95 }` across all 10 `stryker-*-config.json` files (zero `NoCoverage` tolerance; `EricksonLopez.Mediator.Polly` removed in `v3.0.0` and `EricksonLopez.Validation` added per `ADR-048`).
- **Enforcement**: Blocks CI/CD workflows and release merges if any package falls below `thresholds.break` (`95%`).
- **Reporting**: Automated PR decoration and step summary aggregation via `scripts/record-stryker-result.js`.
