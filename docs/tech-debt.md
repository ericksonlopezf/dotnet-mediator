# Technical Debt & Codebase Health Registry — EricksonLopez.Mediator

This registry tracks verified architectural, pipeline, and structural technical debt identified during comprehensive codebase audits. Items are prioritized from P0 (critical/blocking) to P3 (minor/housekeeping).

---

## 1. Summary Metrics

| Category | Open Items | Status | Primary Impact Area |
|---|:---:|:---:|---|
| **CI/CD Pipeline Integrity** | 0 | Resolved (v3.0.0) | Package release completeness and CI run duration |
| **Architectural Deprecations** | 0 | Resolved (v3.0.0) | `EricksonLopez.Mediator.Polly` and `[Obsolete]` removed (`ADR-036`) |
| **Code Style & Structure** | 0 | Resolved (v3.0.0) | Strict `Count == 1` type per file enforced across `src/` |
| **Total Tracked Items** | **0 Open (6 Resolved)** | — | — |

---

## 2. Historical Technical Debt Registry (All Items Resolved in v3.0.0)

### Item DEBT-001: Omission of `Caching` Package in `publish.yml` Pipeline — **RESOLVED (v3.0.0)**
- **Severity**: **P1 (High)**
- **Category**: CI/CD / Release Automation
- **Location**: `.github/workflows/publish.yml`
- **Resolution**: `publish.yml` now packs all `10` active packable packages including `EricksonLopez.Mediator.Caching`.

---

### Item DEBT-002: Unused Database and Broker Containers in Benchmark Workflows — **RESOLVED (v3.0.0)**
- **Severity**: **P2 (Medium)**
- **Category**: CI/CD Optimization
- **Location**: `.github/workflows/benchmarks.yml`, `.github/workflows/weekly-benchmarks.yml`
- **Resolution**: Unused PostgreSQL and RabbitMQ service containers were removed from benchmark workflows.

---

### Item DEBT-003: Retired `EricksonLopez.Mediator.Polly` Package (`ADR-036` / `BC-016`) — **RESOLVED (v3.0.0 — Retired & Deleted)**
- **Severity**: **P2 (Medium)**
- **Category**: Architectural Deprecation
- **Historical Location**: Former `src/EricksonLopez.Mediator.Polly/` and `tests/EricksonLopez.Mediator.Polly.Tests/` (both permanently deleted in `v3.0.0`)
- **Resolution**: In accordance with `ADR-036` (`BC-016`), `EricksonLopez.Mediator.Polly` was removed in `v3.0.0` and superseded by `EricksonLopez.Resilience.Mediator` (`dotnet-resilience`). See [`docs/migration-v3.md`](migration-v3.md).

---

### Item DEBT-004: Deprecated Signatures in `StaticMediator` — **RESOLVED (v3.0.0)**
- **Severity**: **P3 (Low)**
- **Category**: API Hygiene
- **Location**: `src/EricksonLopez.Mediator/StaticMediator.cs`
- **Resolution**: Legacy `[Obsolete]` overloads were removed (`0` `[Obsolete]` attributes remain in `src/`), and `StaticMediator.Freeze()` / `IsFrozen` (`ELM015`) were added.

---

### Item DEBT-005: Compiler Warning Suppressions (`CS0618`/`CS0619`) in Test Projects — **RESOLVED (v3.0.0)**
- **Severity**: **P3 (Low)**
- **Category**: Compiler / Quality Gates
- **Location**: `tests/EricksonLopez.Mediator.Tests/`
- **Resolution**: Former `EricksonLopez.Mediator.Polly.Tests` was removed with the package in `v3.0.0` and obsolete-API suppressions are no longer required.

---

### Item DEBT-006: Multiple Top-Level Types in Single Interface Files — **RESOLVED (v3.0.0)**
- **Severity**: **P3 (Low)**
- **Category**: Code Structure Convention
- **Location**: `src/EricksonLopez.Mediator/{IRequest,IRequestOfT,IRequestHandler,IRequestHandlerOfT}.cs`
- **Resolution**: Split into dedicated single-type files (`Count == 1` verified across 100% of `src/`).
