// Copyright © Erickson Lopez. MIT License.
using System;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using AwesomeAssertions;
using EricksonLopez.Mediator;
using EricksonLopez.Mediator.FluentValidation;
using EricksonLopez.Mediator.Result;
using EricksonLopez.Mediator.Testing;
using EricksonLopez.Result;
using FluentValidation;
using Microsoft.Extensions.DependencyInjection;
using Xunit;
using UnifiedFailure = EricksonLopez.Validation.ValidationFailure;
using UnifiedResult = EricksonLopez.Validation.ValidationResult;

namespace EricksonLopez.Mediator.FluentValidation.Tests;

public sealed class UnifiedValidationBridgeTests
{
    public sealed record OrderPayload(string Sku, string Password, int Quantity) : ICommand<Result<int>>;

    private sealed class OrderPayloadContractValidator : global::EricksonLopez.Validation.IValidator<OrderPayload>
    {
        public ValueTask<UnifiedResult> ValidateAsync(OrderPayload request, CancellationToken cancellationToken = default)
        {
            cancellationToken.ThrowIfCancellationRequested();
            if (request.Quantity <= 0)
            {
                return ValueTask.FromResult(UnifiedResult.Failure(
                    new UnifiedFailure(nameof(OrderPayload.Quantity), "Quantity must be positive.", "Order.Quantity.Positive", request.Quantity),
                    new UnifiedFailure(nameof(OrderPayload.Password), "Password is weak.", null, "secret123"),
                    new UnifiedFailure(string.Empty, "Order invariant failed.")));
            }

            return ValueTask.FromResult(UnifiedResult.Success);
        }
    }

    private sealed class PrecedenceFailureFactory : global::EricksonLopez.Validation.IValidationFailureFactory<Result<int>>
    {
        public bool WasCalled { get; private set; }

        public Result<int> CreateFailure(UnifiedResult validationResult)
        {
            WasCalled = true;
            return Result<int>.Failure(Error.Validation("Custom.Unified", $"Count={validationResult.Failures.Count}"));
        }
    }

    [Fact]
    public void ValidationErrorMapper_ToUnifiedResult_NullThrowsAndValidReturnsSuccess()
    {
        global::FluentValidation.Results.ValidationResult nullResult = null!;
        var act = () => nullResult.ToUnifiedResult();
        act.Should().Throw<ArgumentNullException>().WithParameterName("validationResult");

        var valid = new global::FluentValidation.Results.ValidationResult();
        valid.ToUnifiedResult().IsValid.Should().BeTrue();
    }

    [Fact]
    public void ValidationErrorMapper_ToUnifiedResult_FiltersNullAndEmptyMessages()
    {
        var fvResult = new global::FluentValidation.Results.ValidationResult(new[]
        {
            null!,
            new global::FluentValidation.Results.ValidationFailure("Sku", "   "),
            new global::FluentValidation.Results.ValidationFailure("Sku", "Required") { ErrorCode = "Order.Sku" }
        });

        var unified = fvResult.ToUnifiedResult();

        unified.IsValid.Should().BeFalse();
        unified.Failures.Should().ContainSingle();
        unified.Failures[0].PropertyName.Should().Be("Sku");
        unified.Failures[0].ErrorCode.Should().Be("Order.Sku");
    }

    [Fact]
    public void ValidationErrorMapper_ToError_RedactsSensitiveAttemptedValueAndHandlesEmpty()
    {
        var emptyErr = UnifiedResult.Success.ToError();
        emptyErr.Code.Should().Be("Validation.Failed");
        emptyErr.Type.Should().Be(ErrorType.Validation);

        var unified = UnifiedResult.Failure(
            new UnifiedFailure("Password", "Too short", null, "PlainTextSecret"),
            new UnifiedFailure("Sku", "Missing", "Sku.Missing", "ABC-1"),
            new UnifiedFailure(string.Empty, "Model invalid"));

        var error = unified.ToError();
        error.Code.Should().Be("Validation.Failed");
        error.InnerErrors.Should().HaveCount(3);
        error.InnerErrors[0].Code.Should().Be("Validation.Password");
        error.InnerErrors[0].Metadata["attemptedValue"].Should().Be("[REDACTED]");
        error.InnerErrors[1].Code.Should().Be("Sku.Missing");
        error.InnerErrors[1].Metadata["attemptedValue"].Should().Be("ABC-1");
        error.InnerErrors[2].Code.Should().Be("Validation.Model");
    }

    [Fact]
    public void ResultValidationFailureFactory_NullError_ThrowsArgumentNullException()
    {
        var nonGeneric = new ResultValidationFailureFactory();
        var generic = new ResultValidationFailureFactory<int>();

        var act1 = () => nonGeneric.CreateFailure((Error)null!);
        var act2 = () => generic.CreateFailure((Error)null!);

        act1.Should().Throw<ArgumentNullException>().WithParameterName("error");
        act2.Should().Throw<ArgumentNullException>().WithParameterName("error");
    }

    [Fact]
    public void ResultValidationFailureFactory_NonGeneric_CreatesFailureFromValidationResultAndError()
    {
        var factory = new ResultValidationFailureFactory();
        var fromResult = factory.CreateFailure(UnifiedResult.Failure(new UnifiedFailure("Name", "Required")));
        var fromError = factory.CreateFailure(Error.Validation("Code.1", "Bad"));

        fromResult.IsFailure.Should().BeTrue();
        fromResult.Error.Code.Should().Be("Validation.Failed");
        fromError.IsFailure.Should().BeTrue();
        fromError.Error.Code.Should().Be("Code.1");
    }

    [Fact]
    public async Task ValidationPipelineBehavior_UnifiedContractValidator_ShortCircuitsViaValidationFailureFactory()
    {
        var factory = new PrecedenceFailureFactory();
        var resultFactory = new IntResultFactory();
        var behavior = new ValidationPipelineBehavior<OrderPayload, Result<int>>(
            validators: null,
            resultFactory: resultFactory,
            validationFailureFactory: factory,
            contractValidators: new[] { new OrderPayloadContractValidator() });

        var next = new DelegateNext<Result<int>>(() => ValueTask.FromResult(Result<int>.Success(1)));
        var res = await behavior.Handle(new OrderPayload("SKU", "pw", 0), next, CancellationToken.None);

        factory.WasCalled.Should().BeTrue();
        res.IsFailure.Should().BeTrue();
        res.Error.Code.Should().Be("Custom.Unified");
        res.Error.Description.Should().Be("Count=3");
    }

    [Fact]
    public async Task ValidationPipelineBehavior_UnifiedContractValidator_WithResultFactory_RedactsSensitiveValues()
    {
        var resultFactory = new IntResultFactory();
        var behavior = new ValidationPipelineBehavior<OrderPayload, Result<int>>(
            validators: null,
            resultFactory: resultFactory,
            validationFailureFactory: null,
            contractValidators: new[] { new OrderPayloadContractValidator() });

        var next = new DelegateNext<Result<int>>(() => ValueTask.FromResult(Result<int>.Success(1)));
        var res = await behavior.Handle(new OrderPayload("SKU", "pw", 0), next, CancellationToken.None);

        res.IsFailure.Should().BeTrue();
        res.Error.InnerErrors[1].Metadata["attemptedValue"].Should().Be("[REDACTED]");
    }

    [Fact]
    public async Task ValidationPipelineBehavior_UnifiedContractValidatorWithoutFactory_ThrowsValidationException()
    {
        var behavior = new ValidationPipelineBehavior<OrderPayload, Result<int>>(
            validators: null,
            resultFactory: null,
            validationFailureFactory: null,
            contractValidators: new[] { new OrderPayloadContractValidator() });

        var next = new DelegateNext<Result<int>>(() => ValueTask.FromResult(Result<int>.Success(1)));
        var act = async () => await behavior.Handle(new OrderPayload("SKU", "pw", 0), next, CancellationToken.None).AsTask();

        var ex = await act.Should().ThrowAsync<ValidationException>();
        ex.Which.Errors.Should().HaveCount(3);
    }

    [Fact]
    public async Task ValidationPipelineBehavior_UnifiedContractValidatorValid_CallsNext()
    {
        var behavior = new ValidationPipelineBehavior<OrderPayload, Result<int>>(
            validators: null,
            resultFactory: new ResultValidationFailureFactory<int>(),
            validationFailureFactory: new ResultValidationFailureFactory<int>(),
            contractValidators: new[] { new OrderPayloadContractValidator() });

        var next = new DelegateNext<Result<int>>(() => ValueTask.FromResult(Result<int>.Success(42)));
        var res = await behavior.Handle(new OrderPayload("SKU", "pw", 5), next, CancellationToken.None);

        res.IsSuccess.Should().BeTrue();
        res.Value.Should().Be(42);
    }

    [Fact]
    public async Task AddMediatorValidationExtensions_RegistersValidatorAndFailureFactory_WorksEndToEnd()
    {
        var services = new ServiceCollection();
        services.AddMediatorValidationValidator<OrderPayloadContractValidator, OrderPayload>();
        services.AddMediatorValidationFailureFactory<int>();
        using var sp = services.BuildServiceProvider();

        var behavior = sp.GetRequiredService<ValidationPipelineBehavior<OrderPayload, Result<int>>>();
        var next = new DelegateNext<Result<int>>(() => ValueTask.FromResult(Result<int>.Success(1)));

        var failed = await behavior.Handle(new OrderPayload("SKU", "pw", -1), next, CancellationToken.None);
        failed.IsFailure.Should().BeTrue();
        failed.Error.Code.Should().Be("Validation.Failed");

        var nonGenericFactory = sp.GetService<global::EricksonLopez.Validation.IValidationFailureFactory<global::EricksonLopez.Result.Result>>();
        nonGenericFactory.Should().NotBeNull();
    }

    [Fact]
    public void AddMediatorValidationExtensions_NullServices_ThrowsArgumentNullException()
    {
        IServiceCollection services = null!;
        var act1 = () => services.AddMediatorValidationValidator<OrderPayloadContractValidator, OrderPayload>();
        var act2 = () => services.AddMediatorValidationFailureFactory<int>();

        act1.Should().Throw<ArgumentNullException>().WithParameterName("services");
        act2.Should().Throw<ArgumentNullException>().WithParameterName("services");
    }
}
