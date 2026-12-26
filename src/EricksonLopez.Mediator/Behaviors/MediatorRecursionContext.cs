// Copyright © Erickson Lopez. MIT License.
using System.Threading;

namespace EricksonLopez.Mediator.Behaviors;

/// <summary>
/// Provides access to the mediator dispatch recursion depth across the active asynchronous execution context.
/// </summary>
public static class MediatorRecursionContext
{
    internal static readonly AsyncLocal<int> CurrentDepthLocal = new();

    /// <summary>
    /// Gets the current mediator dispatch recursion depth in the active asynchronous execution context.
    /// </summary>
    public static int CurrentDepth => CurrentDepthLocal.Value;

    /// <summary>
    /// Gets the current mediator dispatch recursion depth (alias for <see cref="CurrentDepth"/>).
    /// </summary>
    public static int Depth => CurrentDepthLocal.Value;

    /// <summary>
    /// Increments the current recursion depth by one.
    /// </summary>
    internal static int Increment() => ++CurrentDepthLocal.Value;

    /// <summary>
    /// Decrements the current recursion depth by one.
    /// </summary>
    internal static int Decrement() => --CurrentDepthLocal.Value;

    /// <summary>
    /// Resets the current recursion depth to zero for the active asynchronous execution context.
    /// </summary>
    public static void Reset() => CurrentDepthLocal.Value = 0;
}
