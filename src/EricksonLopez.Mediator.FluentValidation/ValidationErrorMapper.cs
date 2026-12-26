// Copyright © Erickson Lopez. MIT License.
using System;
using System.Collections.Generic;
using EricksonLopez.Result;
using EricksonLopez.Result.FluentValidation;
using UnifiedFailure = EricksonLopez.Validation.ValidationFailure;
using UnifiedResult = EricksonLopez.Validation.ValidationResult;

namespace EricksonLopez.Mediator.FluentValidation;

/// <summary>
/// Maps between <see cref="UnifiedResult"/>, FluentValidation results, and <see cref="Error"/>
/// without runtime reflection.
/// </summary>
public static class ValidationErrorMapper
{
    /// <summary>
    /// Converts a FluentValidation <see cref="global::FluentValidation.Results.ValidationResult"/>
    /// into a vendor-neutral <see cref="UnifiedResult"/>.
    /// </summary>
    /// <param name="validationResult">The FluentValidation result to convert.</param>
    /// <returns>An immutable <see cref="UnifiedResult"/>.</returns>
    /// <exception cref="ArgumentNullException"><paramref name="validationResult"/> is <see langword="null"/>.</exception>
    public static UnifiedResult ToUnifiedResult(this global::FluentValidation.Results.ValidationResult validationResult)
    {
        ArgumentNullException.ThrowIfNull(validationResult);
        if (validationResult.IsValid)
        {
            return UnifiedResult.Success;
        }

        var mapped = new List<UnifiedFailure>(validationResult.Errors.Count);
        for (int i = 0; i < validationResult.Errors.Count; i++)
        {
            var failure = validationResult.Errors[i];
            if (failure is not null && !string.IsNullOrWhiteSpace(failure.ErrorMessage))
            {
                mapped.Add(new UnifiedFailure(
                    failure.PropertyName ?? string.Empty,
                    failure.ErrorMessage,
                    failure.ErrorCode,
                    failure.AttemptedValue));
            }
        }

        return mapped.Count == 0 ? UnifiedResult.Success : new UnifiedResult(mapped);
    }

    /// <summary>
    /// Converts a vendor-neutral <see cref="UnifiedResult"/> into a structured <see cref="Error"/>
    /// with sensitive-property redaction.
    /// </summary>
    /// <param name="validationResult">The validation outcome to convert.</param>
    /// <returns>A structured <see cref="Error"/> representing the validation failures.</returns>
    public static Error ToError(this UnifiedResult validationResult)
    {
        var failures = validationResult.Failures;
        if (failures.Count == 0)
        {
            return Error.Create("Validation.Failed", "Validation failed.")
                .WithType(ErrorType.Validation)
                .WithSeverity(ErrorSeverity.Warning)
                .Build();
        }

        var innerErrors = new Error[failures.Count];
        for (int i = 0; i < failures.Count; i++)
        {
            innerErrors[i] = BuildInnerError(failures[i]);
        }

        return Error.Create(
                "Validation.Failed",
                $"{failures.Count} validation error(s) occurred.")
            .WithType(ErrorType.Validation)
            .WithSeverity(ErrorSeverity.Warning)
            .WithInnerErrors(innerErrors)
            .Build();
    }

    internal static UnifiedResult CombineToUnifiedResult(
        IReadOnlyList<global::FluentValidation.Results.ValidationFailure>? fvFailures,
        IReadOnlyList<UnifiedFailure>? contractFailures)
    {
        int totalCapacity = (fvFailures?.Count ?? 0) + (contractFailures?.Count ?? 0);
        if (totalCapacity == 0)
        {
            return UnifiedResult.Success;
        }

        var combined = new List<UnifiedFailure>(totalCapacity);
        if (fvFailures is not null)
        {
            for (int i = 0; i < fvFailures.Count; i++)
            {
                var failure = fvFailures[i];
                if (failure is not null && !string.IsNullOrWhiteSpace(failure.ErrorMessage))
                {
                    combined.Add(new UnifiedFailure(
                        failure.PropertyName ?? string.Empty,
                        failure.ErrorMessage,
                        failure.ErrorCode,
                        failure.AttemptedValue));
                }
            }
        }

        if (contractFailures is not null)
        {
            for (int i = 0; i < contractFailures.Count; i++)
            {
                combined.Add(contractFailures[i]);
            }
        }

        return combined.Count == 0 ? UnifiedResult.Success : new UnifiedResult(combined);
    }

    internal static Error CombineToError(
        IReadOnlyList<global::FluentValidation.Results.ValidationFailure>? fvFailures,
        IReadOnlyList<UnifiedFailure>? contractFailures)
    {
        bool hasFv = fvFailures is { Count: > 0 };
        bool hasContract = contractFailures is { Count: > 0 };

        if (hasFv && !hasContract)
        {
            var fvResult = new global::FluentValidation.Results.ValidationResult(fvFailures!);
            return fvResult.ToValidationResult().Error;
        }

        return CombineToUnifiedResult(fvFailures, contractFailures).ToError();
    }

    private static Error BuildInnerError(UnifiedFailure failure)
    {
        var errorCode = failure.ErrorCode is { Length: > 0 } code && !string.IsNullOrWhiteSpace(code)
            ? code
            : string.IsNullOrWhiteSpace(failure.PropertyName)
                ? "Validation.Model"
                : $"Validation.{failure.PropertyName}";

        bool sensitiveProperty = IsSensitivePropertyName(failure.PropertyName);
        var builder = Error.Create(errorCode, failure.ErrorMessage)
            .WithType(ErrorType.Validation)
            .WithSeverity(ErrorSeverity.Error)
            .WithMetadata("propertyName", failure.PropertyName);

        if (failure.AttemptedValue is not null)
        {
            var safeValue = sensitiveProperty ? "[REDACTED]" : failure.AttemptedValue;
            builder = builder.WithMetadata("attemptedValue", safeValue);
        }

        return builder.Build();
    }

    private static bool IsSensitivePropertyName(string? propertyName)
    {
        if (string.IsNullOrEmpty(propertyName))
        {
            return false;
        }

        return propertyName.Contains("password", StringComparison.OrdinalIgnoreCase)
            || propertyName.Contains("passwd", StringComparison.OrdinalIgnoreCase)
            || string.Equals(propertyName, "pwd", StringComparison.OrdinalIgnoreCase)
            || propertyName.Contains("token", StringComparison.OrdinalIgnoreCase)
            || propertyName.Contains("secret", StringComparison.OrdinalIgnoreCase)
            || propertyName.Contains("creditcard", StringComparison.OrdinalIgnoreCase)
            || propertyName.Contains("cardnumber", StringComparison.OrdinalIgnoreCase)
            || propertyName.Contains("cvv", StringComparison.OrdinalIgnoreCase)
            || propertyName.Contains("ssn", StringComparison.OrdinalIgnoreCase)
            || propertyName.Contains("pin", StringComparison.OrdinalIgnoreCase)
            || propertyName.Contains("apikey", StringComparison.OrdinalIgnoreCase)
            || propertyName.Contains("api_key", StringComparison.OrdinalIgnoreCase)
            || propertyName.Contains("credential", StringComparison.OrdinalIgnoreCase)
            || propertyName.Contains("connectionstring", StringComparison.OrdinalIgnoreCase)
            || propertyName.Contains("privatekey", StringComparison.OrdinalIgnoreCase)
            || propertyName.Contains("auth", StringComparison.OrdinalIgnoreCase);
    }
}
