// Copyright © Erickson Lopez. MIT License.
namespace EricksonLopez.Mediator.OpenTelemetry;

/// <summary>
/// Codifies Service Level Objective (SLO) availability, latency, and freshness thresholds for Mediator pipeline telemetry.
/// </summary>
public sealed class MediatorSloOptions
{
    /// <summary>
    /// Gets or sets the OpenTelemetry meter name (defaults to <see cref="MediatorMetrics.MeterName"/>).
    /// </summary>
    public string MeterName { get; set; } = MediatorMetrics.MeterName;

    /// <summary>
    /// Gets or sets the target availability ratio between 0 and 1 (defaults to <c>0.999</c> / 99.9%).
    /// </summary>
    public double AvailabilityTarget { get; set; } = 0.999;

    /// <summary>
    /// Gets or sets the P95 request latency budget in milliseconds (defaults to <c>200</c> ms).
    /// </summary>
    public double LatencyP95Ms { get; set; } = 200.0;

    /// <summary>
    /// Gets or sets the P99 request latency budget in milliseconds (defaults to <c>500</c> ms).
    /// </summary>
    public double LatencyP99Ms { get; set; } = 500.0;

    /// <summary>
    /// Gets or sets the critical command P99 latency ceiling in milliseconds (defaults to <c>1000</c> ms).
    /// </summary>
    public double CriticalLatencyP99Ms { get; set; } = 1000.0;

    /// <summary>
    /// Gets or sets the read-projection freshness budget in seconds (defaults to <c>30</c> s).
    /// </summary>
    public int DataFreshnessSeconds { get; set; } = 30;
}
