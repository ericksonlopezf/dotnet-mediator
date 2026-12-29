# Compatibility Matrix — EricksonLopez.Mediator

This document outlines the compatibility between `EricksonLopez.Mediator` packages and supported Microsoft .NET Target Framework Monikers (TFMs).

---

## 1. Supported Framework Lifecycle

`EricksonLopez.Mediator` targets the Pure `.NET 10 LTS` runtime floor alongside `.NET Standard 2.0` exclusively for Roslyn compiler components:

| Framework | Type | Support Lifecycle | Native AOT Trimming Support (Core) |
|---|---|---|---|
| **.NET 10.0** | LTS | Active | Full (Zero Reflection in Core, 0 Trim Warnings) |
| **.NET Standard 2.0** | Roslyn Host | Active (`Generator` only) | Build-Time Incremental Source Generator & Analyzers |

---

## 2. Package Target Frameworks & AOT Readiness

| Package | .NET 10.0 | .NET Standard 2.0 | Native AOT Ready |
|---|:---:|:---:|:---:|
| `EricksonLopez.Mediator` | ✅ | — | ✅ 100% |
| `EricksonLopez.Mediator.Generator` | — | ✅ | N/A (Roslyn Analyzer) |
| `EricksonLopez.Mediator.AspNetCore` | ✅ | — | ❌ Incompatible (`IsAotCompatible=false`, `EnableTrimAnalyzer=false`; `[RequiresUnreferencedCode]` + `[RequiresDynamicCode]` on all public methods) |
| `EricksonLopez.Mediator.Caching` | ✅ | — | ✅ 100% (ADR-038) |
| `EricksonLopez.Validation` | ✅ | — | ✅ 100% (ADR-048) |
| `EricksonLopez.Mediator.FluentValidation` | ✅ | — | ⚠️ Partial (`EX-AOT-PARTIAL`: Behavior & Factories 100%; assembly scanner marked `[RequiresUnreferencedCode]`) |
| `EricksonLopez.Mediator.OpenTelemetry` | ✅ | — | ✅ 100% |
| `EricksonLopez.Mediator.RateLimiting` | ✅ | — | ✅ 100% |
| `EricksonLopez.Mediator.Result` | ✅ | — | ✅ 100% |
| `EricksonLopez.Mediator.Testing` | ✅ | — | Test-only Double |

---

## 3. Tooling & Platform Compatibility

| Tooling / Platform | Supported Version | Notes |
|---|---|---|
| **Roslyn Compiler** | C# 14 | Generator uses `Microsoft.CodeAnalysis.CSharp 5.9.0` |
| **Operating Systems** | Windows, Linux, macOS | Tested via GitHub Actions runners |
| **AOT Cross-Compilation** | `linux-x64`, `win-x64`, `osx-arm64` | Fully validated with `PublishAot=true` |
| **Dependency Injection** | `Microsoft.Extensions.DependencyInjection 10.0+` | Monomorphized at compile time |
