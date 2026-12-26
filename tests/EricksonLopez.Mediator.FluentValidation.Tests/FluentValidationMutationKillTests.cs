// Copyright © Erickson Lopez. MIT License.
using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using AwesomeAssertions;
using EricksonLopez.Mediator;
using EricksonLopez.Mediator.FluentValidation;
using EricksonLopez.Mediator.Result;
using EricksonLopez.Mediator.Testing;
using EricksonLopez.Result;
using EricksonLopez.Result.FluentValidation;
using EricksonLopez.Validation;
using FluentValidation;
using Microsoft.Extensions.DependencyInjection;
using Xunit;

namespace EricksonLopez.Mediator.FluentValidation.Tests;

public sealed class FluentValidationMutationKillTests
{
    private sealed record DualCommand(string Name) : ICommand<string>;

    private sealed class DualFvValidator : AbstractValidator<DualCommand>
    {
        public bool WasCalled { get; private set; }

        public DualFvValidator()
        {
            RuleFor(x => x.Name).Must(n =>
            {
                WasCalled = true;
                return !string.IsNullOrEmpty(n);
            }).WithMessage("FV required");
        }
    }

    private sealed class DualContractValidator : global::EricksonLopez.Validation.IValidator<DualCommand>
    {
        public bool WasCalled { get; private set; }

        public ValueTask<global::EricksonLopez.Validation.ValidationResult> ValidateAsync(
            DualCommand request,
            CancellationToken cancellationToken = default)
        {
            WasCalled = true;
            return new(global::EricksonLopez.Validation.ValidationResult.Failure(
                new ValidationFailure("Code", "Contract failed", "CODE.123", "attempted")));
        }
    }

    [Fact]
    public void ResultValidationFailureFactories_NullErrorAndValidationResult_HandledCorrectly()
    {
        var nonGeneric = new ResultValidationFailureFactory();
        Action nullNonGeneric = () => nonGeneric.CreateFailure((Error)null!);
        nullNonGeneric.Should().Throw<ArgumentNullException>().WithParameterName("error");

        var err = Error.Validation("FV.Test", "Invalid input");
        nonGeneric.CreateFailure(err).IsFailure.Should().BeTrue();
        nonGeneric.CreateFailure(ValidationResult.Failure(new ValidationFailure("Field", "Bad")))
            .IsFailure.Should().BeTrue();

        var generic = new ResultValidationFailureFactory<int>();
        Action nullGeneric = () => generic.CreateFailure((Error)null!);
        nullGeneric.Should().Throw<ArgumentNullException>().WithParameterName("error");

        generic.CreateFailure(err).IsFailure.Should().BeTrue();
        generic.CreateFailure(ValidationResult.Failure(new ValidationFailure("Field", "Bad")))
            .IsFailure.Should().BeTrue();
    }

    [Fact]
    public void Extensions_NullGuardsAndFactoryRegistrations_WorkAsContracted()
    {
        IServiceCollection nullServices = null!;
        Action nullAdd = () => nullServices.AddMediatorFluentValidation();
        nullAdd.Should().Throw<ArgumentNullException>().WithParameterName("services")
            .Which.StackTrace.Should().NotContain("ServiceCollectionDescriptorExtensions");

        Action nullFactoryAdd = () => nullServices.AddMediatorValidationFailureFactory<string>();
        nullFactoryAdd.Should().Throw<ArgumentNullException>().WithParameterName("services");

        var services = new ServiceCollection();
        services.AddMediatorFluentValidation();
        services.AddMediatorValidationFailureFactory<string>();

        using var sp = services.BuildServiceProvider();
        sp.GetService<IValidationFailureFactory<global::EricksonLopez.Result.Result>>().Should().NotBeNull();
        sp.GetService<global::EricksonLopez.Mediator.Result.IResultFactory<global::EricksonLopez.Result.Result>>().Should().NotBeNull();
        sp.GetService<IValidationFailureFactory<Result<string>>>().Should().NotBeNull();
        sp.GetService<global::EricksonLopez.Mediator.Result.IResultFactory<Result<string>>>().Should().NotBeNull();

        IServiceCollection nullContractServices = null!;
        Action nullContractValidatorAdd = () => nullContractServices.AddMediatorValidationValidator<DualContractValidator, DualCommand>();
        nullContractValidatorAdd.Should().Throw<ArgumentNullException>().WithParameterName("services");

        var contractValidatorServices = new ServiceCollection();
        contractValidatorServices.AddMediatorValidationValidator<DualContractValidator, DualCommand>(ServiceLifetime.Transient);
        using var contractSp = contractValidatorServices.BuildServiceProvider();
        contractSp.GetService<global::EricksonLopez.Validation.IValidator<DualCommand>>().Should().BeOfType<DualContractValidator>();
        contractSp.GetService<ValidationPipelineBehavior<DualCommand, string>>().Should().NotBeNull();
    }

    [Fact]
    public void ValidationErrorMapper_AllEdgeCasesNullsAndCombineBranches_Verified()
    {
        // Valid FluentValidation result
        var validFv = new global::FluentValidation.Results.ValidationResult();
        validFv.ToUnifiedResult().IsValid.Should().BeTrue();

        // Invalid FluentValidation result with only whitespace/null failures -> mapped.Count == 0 -> Success
        var emptyMsgFv = new global::FluentValidation.Results.ValidationResult(
            new[] { new global::FluentValidation.Results.ValidationFailure("Prop", "   ") });
        emptyMsgFv.ToUnifiedResult().IsValid.Should().BeTrue();

        // Null PropertyName maps to string.Empty (not Stryker string!)
        var nullPropFv = new global::FluentValidation.Results.ValidationResult(
            new[] { new global::FluentValidation.Results.ValidationFailure(null, "Required") });
        var unified = nullPropFv.ToUnifiedResult();
        unified.Failures.Should().ContainSingle();
        unified.Failures[0].PropertyName.Should().BeEmpty();

        // CombineToUnifiedResult: empty / null / whitespace-only / null failure element
        ValidationErrorMapper.CombineToUnifiedResult(null, null).IsValid.Should().BeTrue();
        var whitespaceAndNullFv = new global::FluentValidation.Results.ValidationFailure[]
        {
            null!,
            new("P", "  "),
            new(null, "ValidErr")
        };
        var combined = ValidationErrorMapper.CombineToUnifiedResult(whitespaceAndNullFv, null);
        combined.Failures.Should().ContainSingle();
        combined.Failures[0].PropertyName.Should().BeEmpty();
        combined.Failures[0].ErrorMessage.Should().Be("ValidErr");

        // Named PropertyName preserved in CombineToUnifiedResult (kills ?? string.Empty -> string.Empty)
        var namedCombined = ValidationErrorMapper.CombineToUnifiedResult(
            new[] { new global::FluentValidation.Results.ValidationFailure("CustomerName", "Required") },
            null);
        namedCombined.Failures[0].PropertyName.Should().Be("CustomerName");

        var onlyWhitespace = ValidationErrorMapper.CombineToUnifiedResult(
            new[] { new global::FluentValidation.Results.ValidationFailure("P", "  ") },
            null);
        onlyWhitespace.IsValid.Should().BeTrue();

        // CombineToError with empty non-null lists vs non-empty contract failures
        var emptyErr = ValidationErrorMapper.CombineToError(
            Array.Empty<global::FluentValidation.Results.ValidationFailure>(),
            Array.Empty<ValidationFailure>());
        emptyErr.Code.Should().Be("Validation.Failed");

        var fvOnlyInput = new[]
        {
            new global::FluentValidation.Results.ValidationFailure("Name", "Bad")
            {
                Severity = global::FluentValidation.Severity.Info
            }
        };
        var fvOnlyErr = ValidationErrorMapper.CombineToError(fvOnlyInput, Array.Empty<ValidationFailure>());
        var expectedFvErr = new global::FluentValidation.Results.ValidationResult(fvOnlyInput).ToValidationResult().Error;
        fvOnlyErr.Should().Be(expectedFvErr);
        fvOnlyErr.InnerErrors[0].Severity.Should().Be(expectedFvErr.InnerErrors[0].Severity);

        var contractOnlyErr = ValidationErrorMapper.CombineToError(
            Array.Empty<global::FluentValidation.Results.ValidationFailure>(),
            new[] { new ValidationFailure("Code", "Bad") });
        contractOnlyErr.InnerErrors.Should().ContainSingle();

        // Both FV and Contract failures must combine into 2 inner errors (kills !hasContract / contractFailures check)
        var bothErr = ValidationErrorMapper.CombineToError(
            new[] { new global::FluentValidation.Results.ValidationFailure("Name", "FvErr") },
            new[] { new ValidationFailure("Code", "ContractErr") });
        bothErr.InnerErrors.Should().HaveCount(2);

        // Empty property name is NOT redacted (kills IsSensitivePropertyName("") -> true)
        var emptyPropErr = ValidationResult.Failure(new ValidationFailure(string.Empty, "Model error", "C1", "visible-value")).ToError();
        emptyPropErr.InnerErrors[0].Metadata["attemptedValue"].Should().Be("visible-value");

        // Exact "pwd" property name IS redacted (kills string.Equals(propertyName, "pwd") -> "")
        var pwdErr = ValidationResult.Failure(new ValidationFailure("pwd", "Bad pwd", "C2", "s3cr3t")).ToError();
        pwdErr.InnerErrors[0].Metadata["attemptedValue"].Should().Be("[REDACTED]");
    }

    [Fact]
    public async Task ValidationPipelineBehavior_EmptyValidatorsCanceledDualFailureExceptionAndPreCanceledValidator_BehaveAsContracted()
    {
        // Empty validators: pre-canceled token must NOT throw before invoking next (kills _fvValidators.Length >= 0)
        var emptyBehavior = new ValidationPipelineBehavior<DualCommand, string>();
        using var canceledCts = new CancellationTokenSource();
        canceledCts.Cancel();
        var passthrough = await emptyBehavior.Handle(
            new DualCommand("ok"),
            new DelegateNext<string>(() => new ValueTask<string>("ran-next")),
            canceledCts.Token);
        passthrough.Should().Be("ran-next");

        // Non-empty contract validator: pre-canceled token must throw BEFORE invoking contract validator (kills ThrowIfCancellationRequested removal)
        var contractOnlyValidator = new DualContractValidator();
        var activeContractBehavior = new ValidationPipelineBehavior<DualCommand, string>(
            contractValidators: new[] { contractOnlyValidator });
        Func<Task> canceledAct = async () => await activeContractBehavior.Handle(
            new DualCommand("ok"),
            new DelegateNext<string>(() => new ValueTask<string>("nope")),
            canceledCts.Token);
        await canceledAct.Should().ThrowAsync<OperationCanceledException>();
        contractOnlyValidator.WasCalled.Should().BeFalse();

        // Both FV + Contract failure without factory: throws ValidationException preserving both failures and ErrorCode
        var dualBehavior = new ValidationPipelineBehavior<DualCommand, string>(
            validators: new[] { new DualFvValidator() },
            contractValidators: new[] { new DualContractValidator() });

        Func<Task> dualAct = async () => await dualBehavior.Handle(
            new DualCommand(string.Empty),
            new DelegateNext<string>(() => new ValueTask<string>("nope")),
            CancellationToken.None);

        var vex = (await dualAct.Should().ThrowAsync<ValidationException>()).Which;
        vex.Errors.Should().HaveCount(2);
        vex.Errors.ElementAt(1).ErrorCode.Should().Be("CODE.123");
    }
}
