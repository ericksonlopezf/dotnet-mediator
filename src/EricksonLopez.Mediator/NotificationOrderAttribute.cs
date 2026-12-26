// Copyright © Erickson Lopez. MIT License.
using System;

namespace EricksonLopez.Mediator;

/// <summary>
/// Specifies the execution order of a notification handler relative to other handlers of the same notification type.
/// </summary>
/// <remarks>
/// Handlers with lower order values are executed before handlers with higher order values.
/// Handlers that do not specify an order default to an order of 0.
/// Handlers with identical orders preserve registration order (FIFO).
/// </remarks>
[AttributeUsage(AttributeTargets.Class | AttributeTargets.Struct, Inherited = false, AllowMultiple = false)]
public sealed class NotificationOrderAttribute : Attribute
{
    /// <summary>
    /// Gets the execution priority order for the decorated notification handler.
    /// </summary>
    public int Order { get; }

    /// <summary>
    /// Initializes a new instance of the <see cref="NotificationOrderAttribute"/> class with the specified order.
    /// </summary>
    /// <param name="order">The execution order value. Lower values execute earlier.</param>
    public NotificationOrderAttribute(int order)
    {
        Order = order;
    }
}
