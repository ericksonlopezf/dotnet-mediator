// Copyright © Erickson Lopez. MIT License.
using System;

namespace EricksonLopez.Mediator;

/// <summary>
/// Represents an exception thrown when mediator dispatch recursion exceeds the configured maximum depth limit (ELM014).
/// </summary>
public sealed class MediatorRecursionException : InvalidOperationException
{
    /// <summary>
    /// Gets the maximum allowed recursion depth.
    /// </summary>
    public int MaxDepth { get; }

    /// <summary>
    /// Gets the recursion depth observed when the threshold was exceeded.
    /// </summary>
    public int CurrentDepth { get; }

    /// <summary>
    /// Gets the runtime type of the request being dispatched when recursion exceeded the threshold, if available.
    /// </summary>
    public Type? RequestType { get; }

    /// <summary>
    /// Initializes a new <see cref="MediatorRecursionException"/> describing a breached dispatch depth limit.
    /// </summary>
    /// <param name="maxDepth">Configured inclusive dispatch depth threshold (<c>&gt;= 1</c>).</param>
    /// <param name="currentDepth">Observed dispatch depth at the point the limit was exceeded.</param>
    /// <param name="requestType">CLR type of the active request, or <see langword="null"/> if unavailable.</param>
    public MediatorRecursionException(int maxDepth, int currentDepth, Type? requestType = null)
        : base($"ELM014: Maximum mediator dispatch recursion depth of {maxDepth} exceeded" +
               (requestType != null ? $" while dispatching '{requestType.Name}'." : "."))
    {
        MaxDepth = maxDepth;
        CurrentDepth = currentDepth;
        RequestType = requestType;
    }

    /// <summary>
    /// Initializes a new instance of the <see cref="MediatorRecursionException"/> class with a specified error message.
    /// </summary>
    /// <param name="message">The message that describes the error.</param>
    public MediatorRecursionException(string message)
        : base(message)
    {
    }

    /// <summary>
    /// Initializes a new instance of the <see cref="MediatorRecursionException"/> class with a specified error message and inner exception.
    /// </summary>
    /// <param name="message">The error message that explains the reason for the exception.</param>
    /// <param name="innerException">The exception that is the cause of the current exception.</param>
    public MediatorRecursionException(string message, Exception innerException)
        : base(message, innerException)
    {
    }
}
