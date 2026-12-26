// Copyright © Erickson Lopez. MIT License.
using System.Diagnostics;
using System.Diagnostics.Metrics;

namespace EricksonLopez.Mediator.OpenTelemetry;

/// <summary>
/// Provides OpenTelemetry metrics instrumentation counters and histograms for mediator operations.
/// </summary>
public static class MediatorMetrics
{
    /// <summary>Defines the name of the OpenTelemetry meter.</summary>
    public const string MeterName = "EricksonLopez.Mediator";

    /// <summary>Defines the version of the OpenTelemetry meter.</summary>
    public const string MeterVersion = "2.0.0";

    /// <summary>Defines the version of the OpenTelemetry meter.</summary>
    public const string Version = MeterVersion;

    /// <summary>Defines the metric name for total requests.</summary>
    public const string RequestsTotalMetricName = "mediator.requests.total";

    /// <summary>Defines the metric name for total notifications.</summary>
    public const string NotificationsTotalMetricName = "mediator.notifications.total";

    /// <summary>Defines the metric name for request failures.</summary>
    public const string RequestsFailuresMetricName = "mediator.requests.failures";

    /// <summary>Defines the metric name for request duration.</summary>
    public const string RequestDurationMetricName = "mediator.request.duration";

    private static readonly Meter Meter = new(MeterName, MeterVersion);

    /// <summary>Gets the underlying <see cref="System.Diagnostics.Metrics.Meter"/> instance.</summary>
    public static Meter MeterInstance => Meter;

    /// <summary>Total number of requests dispatched (commands + queries).</summary>
    private static readonly Counter<long> RequestCount =
        Meter.CreateCounter<long>(RequestsTotalMetricName, "requests",
            "Total number of requests dispatched via IMediator.Send.");

    /// <summary>Total number of notifications published.</summary>
    private static readonly Counter<long> NotificationCount =
        Meter.CreateCounter<long>(NotificationsTotalMetricName, "notifications",
            "Total number of notifications dispatched via IMediator.Publish.");

    /// <summary>Total number of failed requests (unhandled exception).</summary>
    private static readonly Counter<long> FailureCount =
        Meter.CreateCounter<long>(RequestsFailuresMetricName, "requests",
            "Total number of requests that resulted in an unhandled exception.");

    /// <summary>
    /// Histogram of request durations in milliseconds.
    /// </summary>
    private static readonly Histogram<double> RequestDuration =
        Meter.CreateHistogram<double>(RequestDurationMetricName, "ms",
            "Duration of each request dispatched via IMediator.Send.");

    /// <summary>Gets the counter for total requests dispatched.</summary>
    public static Counter<long> RequestCounter => RequestCount;

    /// <summary>Gets the counter for total notifications published.</summary>
    public static Counter<long> NotificationCounter => NotificationCount;

    /// <summary>Gets the counter for total request failures.</summary>
    public static Counter<long> RequestFailureCounter => FailureCount;

    /// <summary>Gets the histogram for request durations.</summary>
    public static Histogram<double> RequestDurationHistogram => RequestDuration;

    /// <summary>
    /// Records a successful request dispatch.
    /// </summary>
    internal static void RecordRequest(string requestType, double durationMs)
    {
        var tags = new TagList { { "request.type", requestType } };
        RequestCount.Add(1, tags);
        RequestDuration.Record(durationMs, tags);
    }

    /// <summary>
    /// Records a failed request dispatch.
    /// </summary>
    internal static void RecordFailure(string requestType)
    {
        var tags = new TagList { { "request.type", requestType } };
        FailureCount.Add(1, tags);
    }

    /// <summary>
    /// Records a notification publish.
    /// </summary>
    internal static void RecordNotification(string notificationType)
    {
        NotificationCount.Add(1, new TagList { { "notification.type", notificationType } });
    }
}
