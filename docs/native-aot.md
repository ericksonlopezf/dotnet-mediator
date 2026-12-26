# Native AOT Compilation & Trimming Safety (`Partial` Overall)

## 1. Zero-Reflection Core & `EX-AOT-PARTIAL` Boundaries
`EricksonLopez.Mediator` is engineered around a zero-reflection Native AOT-compatible core (`Full` AOT on `EricksonLopez.Mediator`, `EricksonLopez.Validation`, `EricksonLopez.Mediator.Caching`, `EricksonLopez.Mediator.OpenTelemetry`, `EricksonLopez.Mediator.RateLimiting`, and `EricksonLopez.Mediator.Result`; `N/A` on the `netstandard2.0` `EricksonLopez.Mediator.Generator` build-time analyzer):
- **Static Dispatch Generation**: Replaces `ActivatorUtilities` and dynamic `MethodInfo.Invoke` with compile-time generated switch/call statements (`0` trim warnings in Core).
- **Trimming Safe Core**: Preserves all handler types through direct Roslyn syntax tree references (`IsAotCompatible=true`, `EnableTrimAnalyzer=true`).
- **`EX-AOT-PARTIAL` Exemptions**:
  - `EricksonLopez.Mediator.AspNetCore` (`IsAotCompatible=false`): `MapCommand` and `MapQuery` carry `[RequiresUnreferencedCode]` and `[RequiresDynamicCode]` due to ASP.NET Core Minimal API route delegate binding. Use explicit typed Minimal API lambdas injecting `ISender` for zero-warning AOT endpoints.
  - `EricksonLopez.Mediator.FluentValidation`: `ValidationPipelineBehavior<,>` and explicit registrations (`AddMediatorFluentValidationValidator<,>`, `AddMediatorValidationValidator<,>`, `AddMediatorValidationFailureFactory<>`) are 100% Native AOT compatible; only `AddMediatorFluentValidatorsFromAssembly` is marked `[RequiresUnreferencedCode]` due to `FluentValidation.AssemblyScanner`.
- **Verified Smoke Test**: Verified via `dotnet publish -p:PublishAot=true` in `EricksonLopez.Mediator.AotSmokeTest`.
