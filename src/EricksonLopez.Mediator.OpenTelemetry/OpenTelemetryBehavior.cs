// Copyright © Erickson Lopez. MIT License.
using System;
using System.Collections.Concurrent;
using System.Diagnostics;
using System.Threading;
using System.Threading.Tasks;
using EricksonLopez.Mediator;
using EricksonLopez.Result;

namespace EricksonLopez.Mediator.OpenTelemetry;

/// <summary>
/// Represents a pipeline behavior that generates OpenTelemetry distributed traces and records request metrics.
/// </summary>
/// <remarks>
/// Combines distributed tracing via <see cref="ActivitySource"/> with metrics via <see cref="System.Diagnostics.Metrics.Meter"/>.
/// Operates with zero overhead when no trace or metric listeners are attached.
/// </remarks>
/// <typeparam name="TRequest">The type of request being traced.</typeparam>
/// <typeparam name="TResponse">The type of response returned by the pipeline.</typeparam>
public sealed class OpenTelemetryBehavior<TRequest, TResponse> : IPipelineBehavior<TRequest, TResponse>
{
    private const int MaxCachedActivitySources = 256;
    internal static readonly ActivitySource DefaultActivitySource = new("EricksonLopez.Mediator");
    private static readonly ConcurrentDictionary<string, ActivitySource> ActivitySourceCache = new(StringComparer.Ordinal);
    private static readonly Lock ActivitySourceCacheLock = new();
    private readonly ActivitySource _activitySource;
    private readonly Action<Activity, object>? _enrichActivity;
    private readonly double _latencyP99Ms;
    private readonly bool _recordErrorDescriptions = true;

    // Cache type names to avoid reflection overhead on every request (BL-009 / ADR-030)
    private static readonly string RequestName = typeof(TRequest).Name;
    private static readonly string RequestFullName = typeof(TRequest).FullName!;
    private static readonly string ActivityDisplayName = $"Mediator {RequestName}";
    private static readonly string ResponseFullName = typeof(TResponse).FullName!;

    /// <summary>
    /// Initializes a new instance of the <see cref="OpenTelemetryBehavior{TRequest, TResponse}"/> class with default options.
    /// </summary>
    public OpenTelemetryBehavior()
    {
        _activitySource = DefaultActivitySource;
        _latencyP99Ms = 500.0;
    }

    /// <summary>
    /// Initializes a new instance of the <see cref="OpenTelemetryBehavior{TRequest, TResponse}"/> class with the specified options.
    /// </summary>
    /// <param name="options">
    /// The configuration options for OpenTelemetry instrumentation.
    /// When <see langword="null"/>, the default activity source name and no enrichment callback are used.
    /// </param>
    public OpenTelemetryBehavior(MediatorOpenTelemetryOptions? options = null)
    {
        _activitySource = ResolveActivitySource(options?.ActivitySourceName);
        _enrichActivity = options?.EnrichActivity;
        _latencyP99Ms = options?.Slo?.LatencyP99Ms ?? 500.0;
        _recordErrorDescriptions = options?.RecordErrorDescriptions ?? true;
    }

    /// <summary>
    /// Initializes a new instance of the <see cref="OpenTelemetryBehavior{TRequest, TResponse}"/> class with explicit <see cref="MediatorSloOptions"/>.
    /// </summary>
    /// <param name="sloOptions">The SLO thresholds to enforce on trace tags.</param>
    /// <exception cref="ArgumentNullException"><paramref name="sloOptions"/> is <see langword="null"/>.</exception>
    public OpenTelemetryBehavior(MediatorSloOptions sloOptions)
    {
        ArgumentNullException.ThrowIfNull(sloOptions);
        _activitySource = ResolveActivitySource(sloOptions.MeterName);
        _latencyP99Ms = sloOptions.LatencyP99Ms;
    }

    /// <summary>
    /// Initializes a new instance of the <see cref="OpenTelemetryBehavior{TRequest, TResponse}"/> class when both
    /// <see cref="MediatorOpenTelemetryOptions"/> and <see cref="MediatorSloOptions"/> are registered in dependency injection.
    /// </summary>
    /// <param name="options">The OpenTelemetry instrumentation options.</param>
    /// <param name="sloOptions">The explicit SLO threshold options.</param>
    /// <exception cref="ArgumentNullException">
    /// <paramref name="options"/> or <paramref name="sloOptions"/> is <see langword="null"/>.
    /// </exception>
    public OpenTelemetryBehavior(MediatorOpenTelemetryOptions options, MediatorSloOptions sloOptions)
    {
        ArgumentNullException.ThrowIfNull(options);
        ArgumentNullException.ThrowIfNull(sloOptions);

        string? preferredSource = !string.IsNullOrEmpty(options.ActivitySourceName) && options.ActivitySourceName != "EricksonLopez.Mediator"
            ? options.ActivitySourceName
            : sloOptions.MeterName;
        _activitySource = ResolveActivitySource(preferredSource);
        _enrichActivity = options.EnrichActivity;
        _latencyP99Ms = sloOptions.LatencyP99Ms;
        _recordErrorDescriptions = options.RecordErrorDescriptions;
    }

    private static ActivitySource ResolveActivitySource(string? sourceName)
    {
        if (string.IsNullOrEmpty(sourceName) || sourceName == "EricksonLopez.Mediator")
        {
            return DefaultActivitySource;
        }

        if (ActivitySourceCache.TryGetValue(sourceName, out var existing))
        {
            return existing;
        }

        lock (ActivitySourceCacheLock)
        {
            if (ActivitySourceCache.TryGetValue(sourceName, out existing))
            {
                return existing;
            }

            if (ActivitySourceCache.Count >= MaxCachedActivitySources)
            {
                return DefaultActivitySource;
            }

            var created = new ActivitySource(sourceName);
            ActivitySourceCache[sourceName] = created;
            return created;
        }
    }

    /// <inheritdoc/>
    public async ValueTask<TResponse> Handle<TNext>(TRequest request, TNext next, CancellationToken cancellationToken)
        where TNext : struct, INext<TResponse>
    {
        var startTime = Stopwatch.GetTimestamp();

        using var activity = _activitySource.StartActivity(ActivityDisplayName, ActivityKind.Internal);

        if (activity is not null && activity.IsAllDataRequested)
        {
            activity.SetTag("mediator.request.name", RequestName);
            activity.SetTag("mediator.request.type", RequestFullName);
            activity.SetTag("mediator.response.type", ResponseFullName);

            if (_enrichActivity is not null && request is not null)
            {
                _enrichActivity(activity, request);
            }
        }

        try
        {
            var response = await next.InvokeAsync().ConfigureAwait(false);
            var durationMs = Stopwatch.GetElapsedTime(startTime).TotalMilliseconds;

            if (activity is not null && durationMs > _latencyP99Ms)
            {
                activity.SetTag("mediator.slo.latency_p99_breached", true);
            }

            if (response is IResultOutcome resultOutcome && resultOutcome.IsFailure)
            {
                string errorCode = resultOutcome.Error?.Code ?? "Result.Failure";
                activity?.SetTag("mediator.result.status", "error");
                activity?.SetTag("mediator.error.code", errorCode);
                activity?.SetStatus(ActivityStatusCode.Error, _recordErrorDescriptions ? resultOutcome.Error?.Description : null);
                MediatorMetrics.RecordRequest(RequestName, durationMs);
                MediatorMetrics.RecordFailure(RequestName);
                return response;
            }

            activity?.SetStatus(ActivityStatusCode.Ok);
            MediatorMetrics.RecordRequest(RequestName, durationMs);

            return response;
        }
        catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
        {
            activity?.SetTag("mediator.canceled", true);
            activity?.SetStatus(ActivityStatusCode.Unset, "Operation canceled by caller");
            throw;
        }
        catch (Exception ex)
        {
            MediatorMetrics.RecordFailure(RequestName);

            if (activity != null)
            {
                activity.SetStatus(ActivityStatusCode.Error, _recordErrorDescriptions ? ex.Message : null);
                activity.AddException(ex);
            }
            throw;
        }
    }
}
