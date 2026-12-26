// Copyright © Erickson Lopez. MIT License.
using System;
using System.Threading;
using System.Threading.Tasks;
using EricksonLopez.Result;

namespace EricksonLopez.Mediator.Result;

/// <summary>
/// Provides a pipeline behavior that guards inbound mediator requests against unsafe string content
/// (C0 control characters and HTML/script injection vectors) before handlers execute,
/// returning a controlled validation failure via <see cref="IResultFactory{TResponse}"/>.
/// </summary>
/// <typeparam name="TRequest">The request type.</typeparam>
/// <typeparam name="TResponse">The response type.</typeparam>
public sealed class InputSafetyPipelineBehavior<TRequest, TResponse> : IPipelineBehavior<TRequest, TResponse>
    where TRequest : notnull
{
    private readonly IResultFactory<TResponse>? _resultFactory;
    private readonly Func<Type, bool>? _shouldRecurse;
    private readonly int _maxScanDepth;

    /// <summary>
    /// Initializes a new instance of the <see cref="InputSafetyPipelineBehavior{TRequest, TResponse}"/> class.
    /// </summary>
    /// <param name="resultFactory">The optional factory used to create strongly-typed failure responses without reflection.</param>
    /// <param name="shouldRecurse">An optional predicate determining whether nested non-scalar types should be scanned.</param>
    /// <param name="maxScanDepth">The maximum recursion depth when scanning nested request properties.</param>
    public InputSafetyPipelineBehavior(
        IResultFactory<TResponse>? resultFactory = null,
        Func<Type, bool>? shouldRecurse = null,
        int maxScanDepth = InputSafetyScanner.DefaultMaxScanDepth)
    {
        _resultFactory = resultFactory;
        _shouldRecurse = shouldRecurse;
        _maxScanDepth = maxScanDepth;
    }

    /// <inheritdoc/>
    /// <exception cref="MediatorValidationException">
    /// Unsafe input is detected, no <see cref="IResultFactory{TResponse}"/> was supplied, and <typeparamref name="TResponse"/>
    /// is not non-generic <see cref="EricksonLopez.Result.Result"/>.
    /// </exception>
    public async ValueTask<TResponse> Handle<TNext>(
        TRequest request,
        TNext next,
        CancellationToken cancellationToken)
        where TNext : struct, INext<TResponse>
    {
        if (InputSafetyScanner.TryFindUnsafeInput(request, out var error, _maxScanDepth, _shouldRecurse))
        {
            if (_resultFactory is not null)
            {
                return _resultFactory.CreateFailure(error);
            }

            if (typeof(TResponse) == typeof(EricksonLopez.Result.Result))
            {
                return (TResponse)(object)EricksonLopez.Result.Result.Failure(error);
            }

            throw new MediatorValidationException(error.Description);
        }

        return await next.InvokeAsync().ConfigureAwait(false);
    }
}
