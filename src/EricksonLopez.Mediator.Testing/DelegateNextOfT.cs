// Copyright © Erickson Lopez. MIT License.
using System;
using System.Threading.Tasks;

namespace EricksonLopez.Mediator.Testing;

/// <summary>
/// Represents a test continuation delegate for evaluating <see cref="IPipelineBehavior{TRequest, TResponse}"/> implementations.
/// </summary>
/// <remarks>
/// Calling <see cref="InvokeAsync"/> on an uninitialized <see langword="default"/> value throws <see cref="InvalidOperationException"/>.
/// </remarks>
/// <typeparam name="TResponse">The type of response returned by the continuation.</typeparam>
public readonly struct DelegateNext<TResponse> : INext<TResponse>
{
    private readonly Func<ValueTask<TResponse>> _continuation;

    /// <summary>
    /// Initializes a new instance of the <see cref="DelegateNext{TResponse}"/> struct with an asynchronous callback delegate.
    /// </summary>
    /// <param name="continuation">The asynchronous delegate to invoke.</param>
    /// <exception cref="ArgumentNullException"><paramref name="continuation"/> is <see langword="null"/>.</exception>
    public DelegateNext(Func<ValueTask<TResponse>> continuation)
    {
        ArgumentNullException.ThrowIfNull(continuation);
        _continuation = continuation;
    }

    /// <summary>
    /// Initializes a new instance of the <see cref="DelegateNext{TResponse}"/> struct that returns a constant synchronous value.
    /// </summary>
    /// <param name="constantResult">The constant result to return.</param>
    public DelegateNext(TResponse constantResult)
    {
        _continuation = () => new ValueTask<TResponse>(constantResult);
    }

    /// <inheritdoc/>
    /// <exception cref="InvalidOperationException">The <see cref="DelegateNext{TResponse}"/> instance is an uninitialized <see langword="default"/> value.</exception>
    public ValueTask<TResponse> InvokeAsync()
    {
        if (_continuation is null)
        {
            throw new InvalidOperationException("DelegateNext<TResponse> was not initialized with a continuation delegate.");
        }

        return _continuation();
    }
}
