// Copyright © Erickson Lopez. MIT License.
using System;
using System.Collections.Generic;
using System.Text.Json;
using System.Threading;
using System.Threading.Tasks;
using EricksonLopez.Mediator;
using EricksonLopez.Mediator.FluentValidation;
using EricksonLopez.Mediator.Result;
using EricksonLopez.Mediator.Testing;
using EricksonLopez.Result;
using EricksonLopez.Validation;
using FluentValidation;
using Microsoft.Extensions.DependencyInjection;
using Sample.Support;
using UnifiedValidationResult = EricksonLopez.Validation.ValidationResult;

namespace Sample.Levels.Level12_ValidationAndGenerator;

/// <summary>
/// Represents an invoice creation command returning a <see cref="Result{TValue}"/>.
/// </summary>
/// <param name="TenantCode">The tenant identifier.</param>
/// <param name="Amount">The invoice monetary amount.</param>
/// <param name="Notes">Optional customer notes subject to input-safety scanning.</param>
public sealed record CreateInvoiceV3Command(string TenantCode, decimal Amount, string Notes) : ICommand<Result<Guid>>;

/// <summary>
/// Handles <see cref="CreateInvoiceV3Command"/> when validation and input-safety pipelines succeed.
/// </summary>
public sealed class CreateInvoiceV3CommandHandler : ICommandHandler<CreateInvoiceV3Command, Result<Guid>>
{
    /// <inheritdoc/>
    public ValueTask<Result<Guid>> Handle(CreateInvoiceV3Command command, CancellationToken cancellationToken)
    {
        return ValueTask.FromResult(Result<Guid>.Success(Guid.NewGuid()));
    }
}

/// <summary>
/// Vendor-neutral validator implementing <see cref="EricksonLopez.Validation.IValidator{TRequest}"/>
/// without taking any dependency on FluentValidation.
/// </summary>
public sealed class CreateInvoiceContractValidator : EricksonLopez.Validation.IValidator<CreateInvoiceV3Command>
{
    /// <inheritdoc/>
    public ValueTask<UnifiedValidationResult> ValidateAsync(
        CreateInvoiceV3Command request,
        CancellationToken cancellationToken = default)
    {
        cancellationToken.ThrowIfCancellationRequested();

        var failures = new List<ValidationFailure>();
        if (string.IsNullOrWhiteSpace(request.TenantCode))
        {
            failures.Add(new ValidationFailure(
                nameof(request.TenantCode),
                "TenantCode is required.",
                errorCode: "Invoice.TenantRequired",
                attemptedValue: request.TenantCode));
        }

        if (request.Amount <= 0m)
        {
            failures.Add(new ValidationFailure(
                nameof(request.Amount),
                "Amount must be strictly positive.",
                errorCode: "Invoice.InvalidAmount",
                attemptedValue: request.Amount));
        }

        return ValueTask.FromResult(failures.Count == 0
            ? UnifiedValidationResult.Success
            : UnifiedValidationResult.Failure(failures));
    }
}

/// <summary>
/// FluentValidation validator demonstrating dual-pipeline interoperability and mapping.
/// </summary>
public sealed class CreateInvoiceFluentValidator : AbstractValidator<CreateInvoiceV3Command>
{
    /// <summary>
    /// Initializes validation rules for <see cref="CreateInvoiceV3Command"/>.
    /// </summary>
    public CreateInvoiceFluentValidator()
    {
        RuleFor(x => x.Notes).MaximumLength(120).WithErrorCode("Invoice.NotesTooLong");
    }
}

/// <summary>
/// Demonstrates <see cref="EricksonLopez.Validation"/> contracts, zero-reflection FluentValidation mapping,
/// <see cref="InputSafetyPipelineBehavior{TRequest, TResponse}"/>, and Native AOT JSON serialization.
/// </summary>
public static class Demo
{
    /// <summary>
    /// Executes the Level 12 demonstration.
    /// </summary>
    /// <returns>A task representing the asynchronous operation.</returns>
    public static async Task RunAsync()
    {
        Console.WriteLine("================================================================================");
        Console.WriteLine("  LEVEL 12: ERICKSONLOPEZ.VALIDATION, INPUT SAFETY & NATIVE AOT SERIALIZATION");
        Console.WriteLine("================================================================================");

        // 1. Vendor-neutral ValidationFailure & ValidationResult contracts
        Console.WriteLine("1. Vendor-Neutral Contracts (EricksonLopez.Validation):");
        var successResult = UnifiedValidationResult.Success;
        Console.WriteLine($"   -> ValidationResult.Success.IsValid = {successResult.IsValid}, Failures.Count = {successResult.Failures.Count}");

        var f1 = new ValidationFailure("CustomerId", "CustomerId is required.", "Order.CustomerRequired", "");
        var f2 = new ValidationFailure("Quantity", "Quantity must be >= 1.", "Order.InvalidQuantity", 0);
        var fromParams = UnifiedValidationResult.Failure(f1, f2);
        var fromList = UnifiedValidationResult.Failure(new List<ValidationFailure> { f1, f2 });
        var fromCtor = new UnifiedValidationResult(new[] { f1 });
        Console.WriteLine($"   -> Failure(params[]) count={fromParams.Failures.Count}, Failure(IReadOnlyList) count={fromList.Failures.Count}, ctor count={fromCtor.Failures.Count}");
        Console.WriteLine($"   -> First failure: Property='{f1.PropertyName}', Code='{f1.ErrorCode}', Attempted='{f1.AttemptedValue}'");
        Console.WriteLine();

        // 2. ResultValidationFailureFactory & ValidationErrorMapper (ToUnifiedResult / ToError)
        Console.WriteLine("2. Zero-Reflection Factories & ValidationErrorMapper:");
        var nonGenericFactory = new ResultValidationFailureFactory();
        var genericFactory = new ResultValidationFailureFactory<Guid>();

        Error mappedError = fromParams.ToError();
        Result nonGenericFailure = nonGenericFactory.CreateFailure(fromParams);
        Result nonGenericFromError = nonGenericFactory.CreateFailure(mappedError);
        Result<Guid> genericFailure = genericFactory.CreateFailure(fromParams);
        Result<Guid> genericFromError = genericFactory.CreateFailure(mappedError);

        var fvValidator = new CreateInvoiceFluentValidator();
        var fvRawResult = await fvValidator.ValidateAsync(new CreateInvoiceV3Command("TNT-1", 10m, new string('x', 150)));
        UnifiedValidationResult unifiedFromFv = fvRawResult.ToUnifiedResult();
        Console.WriteLine($"   -> ToError() Code='{mappedError.Code}', InnerErrors={mappedError.InnerErrors.Length}");
        Console.WriteLine($"   -> Non-generic factory failures: IsFailure={nonGenericFailure.IsFailure}/{nonGenericFromError.IsFailure}");
        Console.WriteLine($"   -> Generic factory<Guid> failures: IsFailure={genericFailure.IsFailure}/{genericFromError.IsFailure}");
        Console.WriteLine($"   -> FluentValidation.ToUnifiedResult() IsValid={unifiedFromFv.IsValid}, FirstCode={unifiedFromFv.Failures[0].ErrorCode}");
        Console.WriteLine();

        // 3. AOT-safe DI registration (AddMediatorValidationValidator + AddMediatorValidationFailureFactory)
        Console.WriteLine("3. AOT-Safe Validation DI & ValidationPipelineBehavior:");
        var services = new ServiceCollection();
#pragma warning disable ELM014 // Isolated demonstration ServiceCollection
        services.AddMediatorFluentValidation();
#pragma warning restore ELM014
        services.AddMediatorValidationValidator<CreateInvoiceContractValidator, CreateInvoiceV3Command>();
        services.AddMediatorValidationFailureFactory<Guid>();
        await using var provider = services.BuildServiceProvider();

        var contractValidator = provider.GetRequiredService<EricksonLopez.Validation.IValidator<CreateInvoiceV3Command>>();
        var failureFactory = provider.GetRequiredService<IValidationFailureFactory<Result<Guid>>>();
        var resultFactory = provider.GetRequiredService<EricksonLopez.Mediator.Result.IResultFactory<Result<Guid>>>();

        var behavior = new ValidationPipelineBehavior<CreateInvoiceV3Command, Result<Guid>>(
            validators: new[] { fvValidator },
            resultFactory: resultFactory,
            validationFailureFactory: failureFactory,
            contractValidators: new[] { contractValidator });

        var invalidInvoice = new CreateInvoiceV3Command("", -5m, "Valid notes");
        var shortCircuitRes = await behavior.Handle(
            invalidInvoice,
            new DelegateNext<Result<Guid>>(Result<Guid>.Success(Guid.NewGuid())),
            CancellationToken.None);
        Console.WriteLine($"   -> ValidationPipelineBehavior short-circuit IsFailure={shortCircuitRes.IsFailure}, Code='{shortCircuitRes.Error.Code}'");

        var validInvoice = new CreateInvoiceV3Command("TNT-001", 250m, "Standard invoice");
        var passRes = await behavior.Handle(
            validInvoice,
            new DelegateNext<Result<Guid>>(Result<Guid>.Success(Guid.NewGuid())),
            CancellationToken.None);
        Console.WriteLine($"   -> ValidationPipelineBehavior valid pass IsSuccess={passRes.IsSuccess}, Id={passRes.Value}");
        Console.WriteLine();

        // 4. InputSafetyScanner & InputSafetyPipelineBehavior
        Console.WriteLine("4. Input Safety Scanning (InputSafetyScanner & InputSafetyPipelineBehavior):");
        Console.WriteLine($"   -> DefaultMaxScanDepth = {InputSafetyScanner.DefaultMaxScanDepth}");
        Console.WriteLine($"   -> IsScalar(string) = {InputSafetyScanner.IsScalar(typeof(string))}, IsScalar(CreateInvoiceV3Command) = {InputSafetyScanner.IsScalar(typeof(CreateInvoiceV3Command))}");

        bool unsafeStringDetected = InputSafetyScanner.TryValidateString("<script>alert(1)</script>", out Error stringError);
        Console.WriteLine($"   -> TryValidateString('<script>...'): detected={unsafeStringDetected}, Code='{stringError.Code}'");

        var unsafeCmd = new CreateInvoiceV3Command("TNT-001", 100m, "Hello\0NullByte");
        bool unsafeObjectDetected = InputSafetyScanner.TryFindUnsafeInput(unsafeCmd, out Error objError);
        Console.WriteLine($"   -> TryFindUnsafeInput(null byte): detected={unsafeObjectDetected}, Code='{objError.Code}'");

        var safetyBehavior = new InputSafetyPipelineBehavior<CreateInvoiceV3Command, Result<Guid>>(resultFactory);
        var blockedSafety = await safetyBehavior.Handle(
            unsafeCmd,
            new DelegateNext<Result<Guid>>(Result<Guid>.Success(Guid.NewGuid())),
            CancellationToken.None);
        Console.WriteLine($"   -> InputSafetyPipelineBehavior blocked unsafe payload: IsFailure={blockedSafety.IsFailure}, Code='{blockedSafety.Error.Code}'");
        Console.WriteLine();

        // 5. Native AOT JSON Serialization via JsonSerializerContext
        Console.WriteLine("5. Native AOT JSON Serialization (ShowcaseJsonContext):");
        var failureDtos = new List<ValidationFailureDto>(fromParams.Failures.Count);
        foreach (var failure in fromParams.Failures)
        {
            failureDtos.Add(new ValidationFailureDto(failure.PropertyName, failure.ErrorMessage, failure.ErrorCode));
        }

        var reportDto = new ValidationReportDto(
            nameof(CreateInvoiceV3Command),
            IsValid: false,
            failureDtos,
            DateTimeOffset.UtcNow);

        string json = JsonSerializer.Serialize(reportDto, ShowcaseJsonContext.Default.ValidationReportDto);
        var roundTrip = JsonSerializer.Deserialize(json, ShowcaseJsonContext.Default.ValidationReportDto);
        Console.WriteLine($"   -> Serialized ValidationReportDto ({json.Length} chars, IsValid={roundTrip?.IsValid}, Failures={roundTrip?.Failures.Count}).");
        Console.WriteLine("--------------------------------------------------------------------------------\n");
    }
}

/// <summary>
/// <see cref="ILevel"/> adapter for Level 12.
/// </summary>
public sealed class Level12 : ILevel
{
    /// <inheritdoc/>
    public int LevelNumber => 12;

    /// <inheritdoc/>
    public string Title => "EricksonLopez.Validation, Input Safety & Native AOT Serialization";

    /// <inheritdoc/>
    public Task RunAsync() => Demo.RunAsync();
}
