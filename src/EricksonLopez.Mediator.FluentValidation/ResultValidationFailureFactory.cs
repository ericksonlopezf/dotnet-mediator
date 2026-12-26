// Copyright © Erickson Lopez. MIT License.
using System;
using EricksonLopez.Mediator.Result;
using EricksonLopez.Result;
using EricksonLopez.Validation;

namespace EricksonLopez.Mediator.FluentValidation;

/// <summary>
/// Provides a zero-reflection factory that creates failed non-generic <see cref="global::EricksonLopez.Result.Result"/>
/// instances from validation outcomes.
/// </summary>
public sealed class ResultValidationFailureFactory
    : IValidationFailureFactory<global::EricksonLopez.Result.Result>,
      global::EricksonLopez.Mediator.Result.IResultFactory<global::EricksonLopez.Result.Result>
{
    /// <inheritdoc/>
    public global::EricksonLopez.Result.Result CreateFailure(ValidationResult validationResult)
        => global::EricksonLopez.Result.Result.Failure(validationResult.ToError());

    /// <inheritdoc/>
    public global::EricksonLopez.Result.Result CreateFailure(Error error)
        => global::EricksonLopez.Result.Result.Failure(error);
}
