// Copyright © Erickson Lopez. MIT License.
using System;
using System.Threading;
using System.Threading.Tasks;

namespace EricksonLopez.Mediator.Behaviors;

/// <summary>
/// Provides a pipeline behavior that intercepts and prevents unbounded recursive mediator dispatches (ELM014).
/// </summary>
/// <typeparam name="TRequest">The type of request being processed.</typeparam>
/// <typeparam name="TResponse">The type of response returned by the handler.</typeparam>
public sealed class MaxRecursionDepthBehavior<TRequest, TResponse> : IPipelineBehavior<TRequest, TResponse>
{
    /// <summary>
    /// Specifies the default maximum recursion depth threshold.
    /// </summary>
    public const int DefaultMaxDepth = 64;

    /// <summary>
    /// Gets or initializes the maximum allowed recursion depth threshold.
    /// </summary>
    /// <value>
    /// A positive integer specifying the maximum dispatch nesting depth. The default value is <see cref="DefaultMaxDepth"/> (<c>64</c>).
    /// </value>
    public int MaxDepth { get; init; } = DefaultMaxDepth;

    /// <summary>
    /// Initializes a new instance of the <see cref="MaxRecursionDepthBehavior{TRequest, TResponse}"/> class with default maximum depth of 64.
    /// </summary>
    public MaxRecursionDepthBehavior() : this(DefaultMaxDepth)
    {
    }

    /// <summary>
    /// Initializes a new instance of the <see cref="MaxRecursionDepthBehavior{TRequest, TResponse}"/> class with the specified depth threshold.
    /// </summary>
    /// <param name="maxDepth">The maximum recursion depth allowed before throwing <see cref="MediatorRecursionException"/>.</param>
    /// <exception cref="ArgumentOutOfRangeException"><paramref name="maxDepth"/> is less than or equal to zero.</exception>
    public MaxRecursionDepthBehavior(int maxDepth)
    {
        if (maxDepth <= 0)
        {
            throw new ArgumentOutOfRangeException(nameof(maxDepth), maxDepth, "MaxDepth must be greater than zero.");
        }
        MaxDepth = maxDepth;
    }

    /// <inheritdoc/>
    /// <exception cref="OperationCanceledException"><paramref name="cancellationToken"/> is canceled.</exception>
    /// <exception cref="MediatorRecursionException">
    /// The active recursion depth has reached or exceeded <see cref="MaxDepth"/>.
    /// </exception>
    public async ValueTask<TResponse> Handle<TNext>(TRequest request, TNext next, CancellationToken cancellationToken)
        where TNext : struct, INext<TResponse>
    {
        cancellationToken.ThrowIfCancellationRequested();

        if (MediatorRecursionContext.CurrentDepth >= MaxDepth)
        {
            throw new MediatorRecursionException(MaxDepth, MediatorRecursionContext.CurrentDepth, typeof(TRequest));
        }

        MediatorRecursionContext.Increment();
        try
        {
            return await next.InvokeAsync().ConfigureAwait(false);
        }
        finally
        {
            MediatorRecursionContext.Decrement();
        }
    }
}
