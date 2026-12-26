// Copyright © Erickson Lopez. MIT License.
using System.Threading;
using System.Threading.Tasks;
using EricksonLopez.Mediator;

namespace EricksonLopez.Mediator.OpenTelemetry;

/// <summary>
/// Provides a notification pipeline behavior that records OpenTelemetry notification metrics during publishing.
/// </summary>
/// <typeparam name="TNotification">The type of notification being dispatched.</typeparam>
public sealed class OpenTelemetryNotificationBehavior<TNotification> : INotificationBehavior<TNotification>
    where TNotification : INotification
{
    private static readonly string NotificationName = typeof(TNotification).Name;

    /// <inheritdoc/>
    public async ValueTask Handle<TNext>(
        TNotification notification,
        TNext next,
        CancellationToken cancellationToken)
        where TNext : struct, INext
    {
        MediatorMetrics.RecordNotification(NotificationName);
        await next.InvokeAsync().ConfigureAwait(false);
    }
}
