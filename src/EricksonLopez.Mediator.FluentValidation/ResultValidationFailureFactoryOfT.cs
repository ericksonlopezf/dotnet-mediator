// Copyright © Erickson Lopez. MIT License.
using System;
using EricksonLopez.Mediator.Result;
using EricksonLopez.Result;
using EricksonLopez.Validation;

namespace EricksonLopez.Mediator.FluentValidation;

/// <summary>
/// Provides a zero-reflection factory that creates failed <see cref="Result{TValue}"/> instances from validation outcomes.
/// </summary>
/// <typeparam name="TValue">The value type wrapped by <see cref="Result{TValue}"/>.</typeparam>
public sealed class ResultValidationFailureFactory<TValue>
    : IValidationFailureFactory<Result<TValue>>,
      global::EricksonLopez.Mediator.Result.IResultFactory<Result<TValue>>
{
    /// <inheritdoc/>
    public Result<TValue> CreateFailure(ValidationResult validationResult)
        => global::EricksonLopez.Result.Result.Failure<TValue>(validationResult.ToError());

    /// <inheritdoc/>
    public Result<TValue> CreateFailure(Error error)
        => global::EricksonLopez.Result.Result.Failure<TValue>(error);
}
