# Level 12: Vendor-Neutral Validation, Native AOT & Testing

This level mirrors [`samples/EricksonLopez.Mediator.Samples/Levels/Level11_Testing.cs`](../../samples/EricksonLopez.Mediator.Samples/Levels/Level11_Testing.cs) and [`Level12_ValidationAndGenerator.cs`](../../samples/EricksonLopez.Mediator.Samples/Levels/Level12_ValidationAndGenerator.cs), demonstrating `EricksonLopez.Validation`, `InputSafetyPipelineBehavior`, Native AOT `JsonSerializerContext`, and reflection-free test doubles (`FakeMediator`, `DelegateNext`, `MediatorPipelineParityVerifier`).

---

## 1. Vendor-Neutral Contracts (`EricksonLopez.Validation`)

`EricksonLopez.Validation` provides BCL-only validation primitives (`IValidator<TRequest>`, `ValidationResult`, `ValidationFailure`, `IValidationFailureFactory<TResponse>`) decoupled from FluentValidation:

```csharp
using System.Threading;
using System.Threading.Tasks;
using EricksonLopez.Validation;

public sealed class InvoiceContractValidator : IValidator<CreateInvoiceV3Command>
{
    public ValueTask<ValidationResult> ValidateAsync(
        CreateInvoiceV3Command request,
        CancellationToken cancellationToken = default)
    {
        if (request.Amount <= 0m)
        {
            return ValueTask.FromResult(ValidationResult.Failure(
                new ValidationFailure(nameof(request.Amount), "Amount must be positive.", "Invoice.InvalidAmount", request.Amount)));
        }

        return ValueTask.FromResult(ValidationResult.Success);
    }
}
```

---

## 2. Input Safety & Native AOT `JsonSerializerContext`

`InputSafetyScanner` and `InputSafetyPipelineBehavior<TRequest, TResponse>` reject C0 control characters and unsafe markup via `IResultFactory<TResponse>` without throwing exceptions, and showcase DTOs serialize through source-generated `ShowcaseJsonContext`.

---

## 3. Reflection-Free Testing with `FakeMediator`, `DelegateNext`, & `MediatorPipelineParityVerifier`

```csharp
using System.Threading;
using EricksonLopez.Mediator.Testing;

var fake = new FakeMediator();
fake.SetupCommand<PlaceOrderCommand, OrderReceipt>(cmd => new OrderReceipt(System.Guid.NewGuid(), $"ACCEPTED:{cmd.ProductId}"));
var receipt = await fake.SendCommand<PlaceOrderCommand, OrderReceipt>(new PlaceOrderCommand("PROD-001", 3), CancellationToken.None);
fake.ShouldHaveReceived<PlaceOrderCommand>(c => c.ProductId == "PROD-001");
```

Use `MediatorPipelineParityVerifier.AssertParity(assembly, services, expectedOrder)` in fitness tests to guarantee 1:1 parity between `[UseGlobalBehavior]` attributes and DI open-generic `IPipelineBehavior<,>` registrations.
