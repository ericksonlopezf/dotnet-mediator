// Copyright © Erickson Lopez. MIT License.
using System;
using System.Diagnostics;

namespace EricksonLopez.Mediator.OpenTelemetry;

/// <summary>
/// Specifies configuration options for OpenTelemetry activity and metric instrumentation in the mediator pipeline.
/// </summary>
public sealed class MediatorOpenTelemetryOptions
{
    /// <summary>
    /// Gets or sets the name of the <see cref="ActivitySource"/> for distributed tracing.
    /// </summary>
    /// <value>
    /// The activity source name. The default value is <c>"EricksonLopez.Mediator"</c>.
    /// </value>
    public string ActivitySourceName { get; set; } = "EricksonLopez.Mediator";

    /// <summary>
    /// Gets or sets a callback delegate used to enrich created <see cref="Activity"/> instances with custom tags.
    /// </summary>
    /// <value>
    /// An enrichment callback accepting the active <see cref="Activity"/> and request object, or <see langword="null"/>.
    /// The default value is <see langword="null"/>.
    /// </value>
    public Action<Activity, object>? EnrichActivity { get; set; }

    /// <summary>
    /// Gets or sets the Service Level Objective (SLO) thresholds applied during request instrumentation.
    /// </summary>
    /// <value>
    /// The <see cref="MediatorSloOptions"/> instance. The default value is a new <see cref="MediatorSloOptions"/>
    /// with default thresholds.
    /// </value>
    public MediatorSloOptions Slo { get; set; } = new();

    /// <summary>
    /// Gets or sets a value indicating whether error descriptions and exception messages are recorded on trace status descriptions.
    /// </summary>
    /// <value>
    /// <see langword="true"/> to record error descriptions on spans; <see langword="false"/> to omit them in
    /// high-sensitivity environments and prevent potential PII leakage. The default value is <see langword="true"/>.
    /// </value>
    public bool RecordErrorDescriptions { get; set; } = true;
}
