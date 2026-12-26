# Level 09: Official Ecosystem Extensions

`EricksonLopez.Mediator` offers specialized, first-party extension packages for ASP.NET Core Minimal APIs, Multi-Tenant Caching, Rate Limiting, Input Safety, OpenTelemetry, and Unified Validation (`EricksonLopez.Validation` + `FluentValidation`).

> Mirrors [`samples/EricksonLopez.Mediator.Samples/Levels/Level9_Extensions.cs`](../../samples/EricksonLopez.Mediator.Samples/Levels/Level9_Extensions.cs) and [`Level12_ValidationAndGenerator.cs`](../../samples/EricksonLopez.Mediator.Samples/Levels/Level12_ValidationAndGenerator.cs).

---

## 1. ASP.NET Core Minimal APIs (`EricksonLopez.Mediator.AspNetCore`)

Map HTTP endpoints directly to mediator commands and queries:

```csharp
using EricksonLopez.Mediator.AspNetCore;

var app = builder.Build();

app.MapCommand<TriggerAuditCommand, bool>("/api/audit");
app.MapCommand<TriggerAuditCommand, bool>("/api/audit-update", "PUT");
app.MapQuery<CheckStatusQuery, string>("/api/status");
```

---

## 2. Caching & Post-Commit Invalidation (`EricksonLopez.Mediator.Caching`)

Register `AddMediatorCaching()` and `AddMediatorCacheInvalidation()` for transparent query caching and fail-safe post-commit prefix eviction:

```csharp
using EricksonLopez.Mediator.Caching;

services.AddMediatorCaching();
services.AddMediatorCacheInvalidation();
```

---

## 3. Rate Limiting (`EricksonLopez.Mediator.RateLimiting`)

Protect handlers with `System.Threading.RateLimiting` concurrency or token-bucket limiters:

```csharp
using System.Threading.RateLimiting;
using EricksonLopez.Mediator.RateLimiting;

services.AddSingleton<RateLimiter>(new ConcurrencyLimiter(new ConcurrencyLimiterOptions
{
    PermitLimit = 10,
    QueueLimit = 20,
    QueueProcessingOrder = QueueProcessingOrder.OldestFirst
}));
services.AddMediatorRateLimiting();
```

---

## 4. Vendor-Neutral & FluentValidation Integration (`EricksonLopez.Validation` & `EricksonLopez.Mediator.FluentValidation`)

Use AOT-safe explicit validator registration without runtime assembly scanning:

```csharp
using EricksonLopez.Mediator.FluentValidation;
using FluentValidation;

services.AddMediatorFluentValidation();
services.AddMediatorFluentValidationValidator<TriggerAuditCommandValidator, TriggerAuditCommand>();
services.AddMediatorValidationValidator<CreateInvoiceContractValidator, CreateInvoiceV3Command>();
services.AddMediatorValidationFailureFactory<Guid>();
```

---

## 5. Input Safety Guardrails (`EricksonLopez.Mediator.Result`)

Protect request boundaries against C0 control characters and unsafe HTML/script vectors using `InputSafetyPipelineBehavior<TRequest, TResponse>` and `InputSafetyScanner`.
