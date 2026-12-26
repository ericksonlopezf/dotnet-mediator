// Copyright © Erickson Lopez. MIT License.
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using EricksonLopez.Mediator;
using EricksonLopez.Mediator.Result;
using global::FluentValidation;
using UnifiedFailure = EricksonLopez.Validation.ValidationFailure;
using UnifiedValidator = EricksonLopez.Validation.IValidator<object>;

namespace EricksonLopez.Mediator.FluentValidation;

/// <summary>
/// Provides a zero-reflection pipeline behavior that executes registered
/// <see cref="global::FluentValidation.IValidator{T}"/> and
/// <see cref="global::EricksonLopez.Validation.IValidator{TRequest}"/> instances prior to handler execution.
/// </summary>
/// <remarks>
/// <para>
/// All registered validators for <typeparamref name="TRequest"/> execute sequentially to preserve thread safety
/// for validators sharing scoped resources such as EF Core <c>DbContext</c> instances.
/// If any validator produces failures, the behavior short-circuits without reflection in one of four ways:
/// <list type="bullet">
///   <item>
///     <description>
///       If an <see cref="global::EricksonLopez.Validation.IValidationFailureFactory{TResponse}"/> is registered,
///       returns a failure response constructed via <c>CreateFailure(ValidationResult)</c> without throwing.
///     </description>
///   </item>
///   <item>
///     <description>
///       If an <see cref="IResultFactory{TResponse}"/> is registered,
///       returns a failure response constructed via <c>CreateFailure(Error)</c> without throwing.
///     </description>
///   </item>
///   <item>
///     <description>
///       If <typeparamref name="TResponse"/> is non-generic <see cref="global::EricksonLopez.Result.Result"/>,
///       returns a failure result directly without throwing.
///     </description>
///   </item>
///   <item>
///     <description>
///       Otherwise, throws a <see cref="ValidationException"/> containing all validation failures.
///     </description>
///   </item>
/// </list>
/// </para>
/// <para>
/// This behavior is Native AOT compatible and performs zero runtime reflection. For <c>Result&lt;T&gt;</c>
/// responses, register <see cref="global::EricksonLopez.Validation.IValidationFailureFactory{TResponse}"/> or
/// <see cref="IResultFactory{TResponse}"/> via <c>AddEricksonLopezMediator()</c> or
/// <c>AddMediatorValidationFailureFactory&lt;TValue&gt;()</c>.
/// </para>
/// </remarks>
/// <typeparam name="TRequest">The type of request being validated.</typeparam>
/// <typeparam name="TResponse">The type of response returned by the pipeline.</typeparam>
public sealed class ValidationPipelineBehavior<TRequest, TResponse> : IPipelineBehavior<TRequest, TResponse>
{
    private readonly global::FluentValidation.IValidator<TRequest>[] _fvValidators;
    private readonly global::EricksonLopez.Validation.IValidator<TRequest>[] _contractValidators;
    private readonly IResultFactory<TResponse>? _resultFactory;
    private readonly global::EricksonLopez.Validation.IValidationFailureFactory<TResponse>? _validationFailureFactory;

    /// <summary>
    /// Initializes a new instance of the <see cref="ValidationPipelineBehavior{TRequest, TResponse}"/> class.
    /// </summary>
    /// <param name="validators">
    /// Optional FluentValidation validators applied to <typeparamref name="TRequest"/>.
    /// </param>
    /// <param name="resultFactory">
    /// An optional <see cref="IResultFactory{TResponse}"/> constructing a failure response from <see cref="global::EricksonLopez.Result.Error"/>.
    /// </param>
    /// <param name="validationFailureFactory">
    /// An optional <see cref="global::EricksonLopez.Validation.IValidationFailureFactory{TResponse}"/> constructing a failure response from <see cref="global::EricksonLopez.Validation.ValidationResult"/>.
    /// </param>
    /// <param name="contractValidators">
    /// Optional vendor-neutral <see cref="global::EricksonLopez.Validation.IValidator{TRequest}"/> instances applied to <typeparamref name="TRequest"/>.
    /// </param>
    public ValidationPipelineBehavior(
        IEnumerable<global::FluentValidation.IValidator<TRequest>>? validators = null,
        IResultFactory<TResponse>? resultFactory = null,
        global::EricksonLopez.Validation.IValidationFailureFactory<TResponse>? validationFailureFactory = null,
        IEnumerable<global::EricksonLopez.Validation.IValidator<TRequest>>? contractValidators = null)
    {
        _fvValidators = validators?.ToArray() ?? [];
        _resultFactory = resultFactory;
        _validationFailureFactory = validationFailureFactory;
        _contractValidators = contractValidators?.ToArray() ?? [];
    }

    /// <inheritdoc/>
    /// <exception cref="ValidationException">Validation fails and no failure factory is registered for <typeparamref name="TResponse"/>.</exception>
    public async ValueTask<TResponse> Handle<TNext>(
        TRequest request,
        TNext next,
        CancellationToken cancellationToken)
        where TNext : struct, INext<TResponse>
    {
        if (_fvValidators.Length > 0 || _contractValidators.Length > 0)
        {
            cancellationToken.ThrowIfCancellationRequested();

            List<global::FluentValidation.Results.ValidationFailure>? fvFailures = null;
            for (int i = 0; i < _fvValidators.Length; i++)
            {
                var validationResult = await _fvValidators[i]
                    .ValidateAsync(new ValidationContext<TRequest>(request), cancellationToken)
                    .ConfigureAwait(false);

                for (int j = 0; j < validationResult.Errors.Count; j++)
                {
                    var failure = validationResult.Errors[j];
                    if (failure is not null)
                    {
                        fvFailures ??= new List<global::FluentValidation.Results.ValidationFailure>();
                        fvFailures.Add(failure);
                    }
                }
            }

            List<UnifiedFailure>? contractFailures = null;
            for (int i = 0; i < _contractValidators.Length; i++)
            {
                var contractResult = await _contractValidators[i]
                    .ValidateAsync(request, cancellationToken)
                    .ConfigureAwait(false);

                if (!contractResult.IsValid)
                {
                    var errors = contractResult.Failures;
                    for (int j = 0; j < errors.Count; j++)
                    {
                        contractFailures ??= new List<UnifiedFailure>();
                        contractFailures.Add(errors[j]);
                    }
                }
            }

            if (fvFailures is { Count: > 0 } || contractFailures is { Count: > 0 })
            {
                if (_validationFailureFactory is not null)
                {
                    var unified = ValidationErrorMapper.CombineToUnifiedResult(fvFailures, contractFailures);
                    return _validationFailureFactory.CreateFailure(unified);
                }

                if (_resultFactory is not null)
                {
                    var error = ValidationErrorMapper.CombineToError(fvFailures, contractFailures);
                    return _resultFactory.CreateFailure(error);
                }

                if (typeof(TResponse) == typeof(global::EricksonLopez.Result.Result))
                {
                    var error = ValidationErrorMapper.CombineToError(fvFailures, contractFailures);
                    return (TResponse)(object)global::EricksonLopez.Result.Result.Failure(error);
                }

                throw new ValidationException(BuildFluentValidationFailures(fvFailures, contractFailures));
            }
        }

        return await next.InvokeAsync().ConfigureAwait(false);
    }

    private static List<global::FluentValidation.Results.ValidationFailure> BuildFluentValidationFailures(
        List<global::FluentValidation.Results.ValidationFailure>? fvFailures,
        List<UnifiedFailure>? contractFailures)
    {
        if (contractFailures is null || contractFailures.Count == 0)
        {
            return fvFailures ?? new List<global::FluentValidation.Results.ValidationFailure>();
        }

        var combined = new List<global::FluentValidation.Results.ValidationFailure>(
            (fvFailures?.Count ?? 0) + contractFailures.Count);

        if (fvFailures is not null)
        {
            combined.AddRange(fvFailures);
        }

        for (int i = 0; i < contractFailures.Count; i++)
        {
            var cf = contractFailures[i];
            var fv = new global::FluentValidation.Results.ValidationFailure(cf.PropertyName, cf.ErrorMessage, cf.AttemptedValue)
            {
                ErrorCode = cf.ErrorCode
            };
            combined.Add(fv);
        }

        return combined;
    }
}
