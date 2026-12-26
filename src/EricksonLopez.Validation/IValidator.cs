// Copyright © Erickson Lopez. MIT License.
using System.Threading;
using System.Threading.Tasks;

namespace EricksonLopez.Validation;

/// <summary>
/// Defines a vendor-neutral asynchronous validator contract for request objects.
/// </summary>
/// <typeparam name="TRequest">The type of request to validate.</typeparam>
public interface IValidator<in TRequest>
{
    /// <summary>
    /// Validates the specified <paramref name="request"/> asynchronously.
    /// </summary>
    /// <param name="request">The request instance to validate.</param>
    /// <param name="cancellationToken">A token to observe while waiting for validation to complete.</param>
    /// <returns>A <see cref="ValueTask{TResult}"/> containing the <see cref="ValidationResult"/>.</returns>
    ValueTask<ValidationResult> ValidateAsync(TRequest request, CancellationToken cancellationToken = default);
}
