// Copyright © Erickson Lopez. MIT License.
using System;
using System.Threading.Tasks;

namespace EricksonLopez.Mediator.Testing;

/// <summary>
/// Represents a test continuation delegate for evaluating <see cref="INotificationBehavior{TNotification}"/> implementations.
/// </summary>
/// <remarks>
/// Calling <see cref="InvokeAsync"/> on an uninitialized <see langword="default"/> value throws <see cref="InvalidOperationException"/>.
/// </remarks>
public readonly struct DelegateNext : INext
{
    private readonly Func<ValueTask> _continuation;

    /// <summary>
    /// Initializes a new instance of the <see cref="DelegateNext"/> struct with an asynchronous callback delegate.
    /// </summary>
    /// <param name="continuation">The asynchronous delegate to invoke.</param>
    /// <exception cref="ArgumentNullException"><paramref name="continuation"/> is <see langword="null"/>.</exception>
    public DelegateNext(Func<ValueTask> continuation)
    {
        ArgumentNullException.ThrowIfNull(continuation);
        _continuation = continuation;
    }

    /// <summary>
    /// Initializes a new instance of the <see cref="DelegateNext"/> struct with a completed default continuation.
    /// </summary>
    public DelegateNext()
    {
        _continuation = () => default;
    }

    /// <inheritdoc/>
    /// <exception cref="InvalidOperationException">The <see cref="DelegateNext"/> instance is an uninitialized <see langword="default"/> value.</exception>
    public ValueTask InvokeAsync()
    {
        if (_continuation is null)
        {
            throw new InvalidOperationException("DelegateNext was not initialized with a continuation delegate.");
        }

        return _continuation();
    }
}
