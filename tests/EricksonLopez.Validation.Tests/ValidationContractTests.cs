// Copyright © Erickson Lopez. MIT License.
using System;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using AwesomeAssertions;
using EricksonLopez.Validation;
using Xunit;

namespace EricksonLopez.Validation.Tests;

public sealed class ValidationContractTests
{
    private record BasePayload(string Value);
    private sealed record DerivedPayload(string Value, int Count) : BasePayload(Value);

    private sealed class BasePayloadValidator : IValidator<BasePayload>
    {
        public ValueTask<ValidationResult> ValidateAsync(BasePayload request, CancellationToken cancellationToken = default)
        {
            cancellationToken.ThrowIfCancellationRequested();
            if (string.IsNullOrWhiteSpace(request.Value))
            {
                return ValueTask.FromResult(ValidationResult.Failure(
                    new ValidationFailure(nameof(BasePayload.Value), "Value must not be empty.", "Payload.Value.Required", request.Value)));
            }

            return ValueTask.FromResult(ValidationResult.Success);
        }
    }

    private sealed class StringOutcomeFactory : IValidationFailureFactory<string>
    {
        public string CreateFailure(ValidationResult validationResult)
            => string.Join("; ", validationResult.Failures.Select(f => $"{f.PropertyName}:{f.ErrorMessage}"));
    }

    [Fact]
    public async Task IValidator_ContravariantAndValid_ReturnsSuccess()
    {
        IValidator<DerivedPayload> validator = new BasePayloadValidator();

        var outcome = await validator.ValidateAsync(new DerivedPayload("ok", 1), CancellationToken.None);

        outcome.IsValid.Should().BeTrue();
        outcome.Failures.Should().BeEmpty();
    }

    [Fact]
    public async Task IValidator_InvalidRequest_CreatesTypedFailureViaFactory()
    {
        IValidator<DerivedPayload> validator = new BasePayloadValidator();
        IValidationFailureFactory<object> factory = new StringOutcomeFactory();

        var outcome = await validator.ValidateAsync(new DerivedPayload(string.Empty, 0), CancellationToken.None);

        outcome.IsValid.Should().BeFalse();
        var mapped = factory.CreateFailure(outcome);
        mapped.Should().Be("Value:Value must not be empty.");
    }

    [Fact]
    public async Task IValidator_PreCanceledToken_ThrowsOperationCanceledException()
    {
        var validator = new BasePayloadValidator();
        using var cts = new CancellationTokenSource();
        cts.Cancel();

        var act = async () => await validator.ValidateAsync(new DerivedPayload("ok", 1), cts.Token);

        await act.Should().ThrowAsync<OperationCanceledException>();
    }

    [Fact]
    public async Task ValidationResult_ConcurrentParallelValidations_RemainsIsolated()
    {
        var validator = new BasePayloadValidator();
        var tasks = Enumerable.Range(0, 200).Select(async i =>
        {
            bool valid = i % 2 == 0;
            var res = await validator.ValidateAsync(
                new DerivedPayload(valid ? $"ok-{i}" : string.Empty, i),
                CancellationToken.None);
            res.IsValid.Should().Be(valid);
        });

        await Task.WhenAll(tasks);
    }
}
