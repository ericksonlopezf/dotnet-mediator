# Package Architecture Reference & Dependency Graph

```mermaid
graph TD
    Abstractions["EricksonLopez.Mediator — Core Interfaces & StaticMediator"]
    Generator["EricksonLopez.Mediator.Generator — Roslyn Source Generator & Analyzers"]
    CachingPkg["EricksonLopez.Mediator.Caching"]
    ValidationPkg["EricksonLopez.Validation"]
    FluentVal["EricksonLopez.Mediator.FluentValidation"]
    OTelPkg["EricksonLopez.Mediator.OpenTelemetry"]
    RatePkg["EricksonLopez.Mediator.RateLimiting"]
    ResultPkg["EricksonLopez.Mediator.Result"]
    ApiPkg["EricksonLopez.Mediator.AspNetCore"]
    TestingPkg["EricksonLopez.Mediator.Testing"]

    Generator -.->|"Generates Code"| Abstractions
    CachingPkg --> Abstractions
    FluentVal --> Abstractions
    FluentVal --> ValidationPkg
    OTelPkg --> Abstractions
    RatePkg --> Abstractions
    ResultPkg --> Abstractions
    ApiPkg --> Abstractions
    TestingPkg --> Abstractions
```
