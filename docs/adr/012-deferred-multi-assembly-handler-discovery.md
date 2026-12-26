# ADR-012: Multi-Assembly Handler Discovery (Historical v1.0 Baseline)

## Status
Superseded (Implemented in v2.0+ via `[assembly: DiscoverHandlers(typeof(MarkerType))]`)

## Date
2026-09-04

### Context
In large solutions, handlers may be split across multiple projects/assemblies.

### Problem
In the initial v1.0 design, the Roslyn Incremental Generator analyzed only the current compilation unit unless explicitly directed to inspect referenced assemblies.

### Options Considered
1. Re-run generator per assembly and combine — complex, potential conflicts
2. Explicit registration API for external handlers — breaks "generated registration"
3. Generator analyzes referenced assemblies via compilation — feasible and later adopted via `[assembly: DiscoverHandlers(typeof(MarkerType))]`
4. Scope initial v1.0 release to single-compilation discovery

### Historical v1.0 Decision (Superseded)
In v1.0, discovery was scoped to the current compilation unit. In v2.0+, multi-assembly handler discovery was delivered via `[assembly: DiscoverHandlers(typeof(MarkerType))]` over `context.CompilationProvider` / referenced assembly symbol inspection.

---

