// Copyright © Erickson Lopez. MIT License.
namespace EricksonLopez.Validation;

/// <summary>
/// Defines a zero-reflection factory for constructing strongly typed failure responses
/// from a <see cref="ValidationResult"/>.
/// </summary>
/// <typeparam name="TResponse">The type of the failure response to construct.</typeparam>
public interface IValidationFailureFactory<out TResponse>
{
    /// <summary>
    /// Creates a failure response representing the specified <paramref name="validationResult"/>.
    /// </summary>
    /// <param name="validationResult">The validation outcome containing one or more failures.</param>
    /// <returns>A failure response of type <typeparamref name="TResponse"/>.</returns>
    TResponse CreateFailure(ValidationResult validationResult);
}
