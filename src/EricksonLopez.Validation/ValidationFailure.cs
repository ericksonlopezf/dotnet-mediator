// Copyright © Erickson Lopez. MIT License.
using System;

namespace EricksonLopez.Validation;

/// <summary>
/// Represents an immutable validation failure associated with a property or model invariant.
/// </summary>
/// <remarks>
/// On an uninitialized <see langword="default"/> instance, <see cref="PropertyName"/> and
/// <see cref="ErrorMessage"/> return <see cref="string.Empty"/>.
/// </remarks>
public readonly record struct ValidationFailure
{
    private readonly string? _propertyName;
    private readonly string? _errorMessage;

    /// <summary>
    /// Initializes a new instance of the <see cref="ValidationFailure"/> struct.
    /// </summary>
    /// <param name="propertyName">The property or member name that failed validation (use <see cref="string.Empty"/> for model-level failures).</param>
    /// <param name="errorMessage">The human-readable validation error message.</param>
    /// <param name="errorCode">An optional domain-specific error code.</param>
    /// <param name="attemptedValue">The optional attempted value that failed validation.</param>
    /// <exception cref="ArgumentNullException"><paramref name="propertyName"/> or <paramref name="errorMessage"/> is <see langword="null"/>.</exception>
    /// <exception cref="ArgumentException"><paramref name="errorMessage"/> is empty or whitespace.</exception>
    public ValidationFailure(
        string propertyName,
        string errorMessage,
        string? errorCode = null,
        object? attemptedValue = null)
    {
        ArgumentNullException.ThrowIfNull(propertyName);
        ArgumentException.ThrowIfNullOrWhiteSpace(errorMessage);

        _propertyName = propertyName;
        _errorMessage = errorMessage;
        ErrorCode = errorCode;
        AttemptedValue = attemptedValue;
    }

    /// <summary>
    /// Gets the name of the property or member that failed validation.
    /// </summary>
    public string PropertyName => _propertyName ?? string.Empty;

    /// <summary>
    /// Gets the human-readable validation error message.
    /// </summary>
    public string ErrorMessage => _errorMessage ?? string.Empty;

    /// <summary>
    /// Gets the optional domain-specific error code.
    /// </summary>
    public string? ErrorCode { get; }

    /// <summary>
    /// Gets the optional attempted value that caused the validation failure.
    /// </summary>
    public object? AttemptedValue { get; }
}
