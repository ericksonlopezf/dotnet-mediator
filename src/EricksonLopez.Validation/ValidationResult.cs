// Copyright © Erickson Lopez. MIT License.
using System;
using System.Collections.Generic;

namespace EricksonLopez.Validation;

/// <summary>
/// Represents the immutable outcome of a validation execution.
/// </summary>
/// <remarks>
/// An uninitialized <see langword="default"/> instance is equivalent to <see cref="Success"/>,
/// with <see cref="IsValid"/> equal to <see langword="true"/> and <see cref="Failures"/> empty.
/// </remarks>
public readonly record struct ValidationResult
{
    private readonly ValidationFailure[]? _failures;

    /// <summary>
    /// Initializes a new instance of the <see cref="ValidationResult"/> struct.
    /// </summary>
    /// <param name="failures">The validation failures produced during validation.</param>
    /// <exception cref="ArgumentNullException"><paramref name="failures"/> is <see langword="null"/>.</exception>
    public ValidationResult(IReadOnlyList<ValidationFailure> failures)
    {
        ArgumentNullException.ThrowIfNull(failures);
        _failures = failures.Count == 0
            ? Array.Empty<ValidationFailure>()
            : CopyToArray(failures);
    }

    /// <summary>
    /// Gets a valid <see cref="ValidationResult"/> containing zero failures.
    /// </summary>
    public static ValidationResult Success => default;

    /// <summary>
    /// Gets a value indicating whether validation succeeded with zero failures.
    /// </summary>
    public bool IsValid => Failures.Count == 0;

    /// <summary>
    /// Gets the read-only list of validation failures.
    /// </summary>
    public IReadOnlyList<ValidationFailure> Failures => _failures ?? Array.Empty<ValidationFailure>();

    /// <summary>
    /// Creates a failed <see cref="ValidationResult"/> from a parameter array of validation failures.
    /// </summary>
    /// <param name="failures">One or more validation failures.</param>
    /// <returns>A failed <see cref="ValidationResult"/> containing <paramref name="failures"/>.</returns>
    /// <exception cref="ArgumentNullException"><paramref name="failures"/> is <see langword="null"/>.</exception>
    /// <exception cref="ArgumentException"><paramref name="failures"/> is empty.</exception>
    public static ValidationResult Failure(params ValidationFailure[] failures)
    {
        ArgumentNullException.ThrowIfNull(failures);
        if (failures.Length == 0)
        {
            throw new ArgumentException("At least one validation failure is required.", nameof(failures));
        }

        return new ValidationResult(failures);
    }

    /// <summary>
    /// Creates a failed <see cref="ValidationResult"/> from a read-only list of validation failures.
    /// </summary>
    /// <param name="failures">A non-empty read-only list of validation failures.</param>
    /// <returns>A failed <see cref="ValidationResult"/> containing a copy of <paramref name="failures"/>.</returns>
    /// <exception cref="ArgumentNullException"><paramref name="failures"/> is <see langword="null"/>.</exception>
    /// <exception cref="ArgumentException"><paramref name="failures"/> is empty.</exception>
    public static ValidationResult Failure(IReadOnlyList<ValidationFailure> failures)
    {
        ArgumentNullException.ThrowIfNull(failures);
        if (failures.Count == 0)
        {
            throw new ArgumentException("At least one validation failure is required.", nameof(failures));
        }

        return new ValidationResult(failures);
    }

    /// <inheritdoc/>
    public bool Equals(ValidationResult other)
    {
        var left = Failures;
        var right = other.Failures;
        if (left.Count != right.Count)
        {
            return false;
        }

        for (int i = 0; i < left.Count; i++)
        {
            if (!left[i].Equals(right[i]))
            {
                return false;
            }
        }

        return true;
    }

    /// <inheritdoc/>
    public override int GetHashCode()
    {
        var failures = Failures;
        if (failures.Count == 0)
        {
            return 0;
        }

        var hash = new HashCode();
        for (int i = 0; i < failures.Count; i++)
        {
            hash.Add(failures[i]);
        }

        return hash.ToHashCode();
    }

    private static ValidationFailure[] CopyToArray(IReadOnlyList<ValidationFailure> failures)
    {
        var copy = new ValidationFailure[failures.Count];
        for (int i = 0; i < failures.Count; i++)
        {
            copy[i] = failures[i];
        }

        return copy;
    }
}
