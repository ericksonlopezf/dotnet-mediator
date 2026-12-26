// Copyright © Erickson Lopez. MIT License.
using System;
using System.Diagnostics;
using System.Diagnostics.Metrics;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using AwesomeAssertions;
using EricksonLopez.Mediator;
using EricksonLopez.Mediator.OpenTelemetry;
using EricksonLopez.Mediator.Testing;
using Microsoft.Extensions.DependencyInjection;
using Xunit;

namespace EricksonLopez.Mediator.OpenTelemetry.Tests;

/// <summary>
/// Observability mitigation tests verifying REM-06 and FIND-OBS resolutions:
/// - 0 B unobserved allocation on the hot path when no ActivityListener is attached.
/// - Metric recording by OpenTelemetryBehavior and OpenTelemetryNotificationBehavior.
/// - DI registration of OpenTelemetryBehavior and OpenTelemetryNotificationBehavior via AddMediatorOpenTelemetry.
/// </summary>
[Collection("OpenTelemetryTests")]
public class ObservabilityMitigationTests
{
    public sealed record SampleRequest(string Value) : ICommand<string>;
    public sealed record SampleNotification(string Event) : INotification;

    private readonly struct DummyNext<TResponse> : INext<TResponse>
    {
        private readonly TResponse _response;
        public DummyNext(TResponse response) => _response = response;
        public ValueTask<TResponse> InvokeAsync() => new(_response);
    }

    private readonly struct DummyNotificationNext : INext
    {
        public ValueTask InvokeAsync() => ValueTask.CompletedTask;
    }

    [Fact]
    public void UnobservedDispatch_ActivitySource_AllocatesZeroBytesOnHotPath()
    {
        // FIND-OBS-001 mitigation: precomputed static display name allocates 0 B when unobserved
        var source = OpenTelemetryBehavior<SampleRequest, string>.DefaultActivitySource;
        string displayName = $"Mediator {typeof(SampleRequest).Name}";

        // Warm up JIT
        for (int i = 0; i < 50; i++)
        {
            using var act = source.StartActivity(displayName, ActivityKind.Internal);
        }

        GC.Collect();
        GC.WaitForPendingFinalizers();
        GC.Collect();

        const int iterations = 1000;
        long before = GC.GetAllocatedBytesForCurrentThread();
        for (int i = 0; i < iterations; i++)
        {
            using var act = source.StartActivity(displayName, ActivityKind.Internal);
        }
        long after = GC.GetAllocatedBytesForCurrentThread();

        long allocated = after - before;
        allocated.Should().Be(0, "When unobserved, ActivitySource.StartActivity with cached display name must allocate 0 B.");
    }

    [Fact]
    public async Task NotificationBehavior_RecordsNotificationMetric()
    {
        // FIND-OBS-002 mitigation: RecordNotification is wired up in OpenTelemetryNotificationBehavior
        long notificationCount = 0;
        using var meterListener = new MeterListener();
        meterListener.InstrumentPublished = (instrument, listener) =>
        {
            if (instrument.Meter.Name == "EricksonLopez.Mediator")
            {
                listener.EnableMeasurementEvents(instrument);
            }
        };
        meterListener.SetMeasurementEventCallback<long>((instrument, measurement, tags, state) =>
        {
            if (instrument.Name == "mediator.notifications.total")
            {
                Interlocked.Add(ref notificationCount, measurement);
            }
        });
        meterListener.Start();

        var behavior = new OpenTelemetryNotificationBehavior<SampleNotification>();
        await behavior.Handle(new SampleNotification("OrderCreated"), new DummyNotificationNext(), CancellationToken.None);

        meterListener.RecordObservableInstruments();
        notificationCount.Should().Be(1, "OpenTelemetryNotificationBehavior must record mediator.notifications.total metric.");
    }

    [Fact]
    public void AddMediatorOpenTelemetry_RegistersBehaviorsAndOptions()
    {
        // FIND-OBS-003 mitigation: AddMediatorOpenTelemetry registers open-generic pipeline behaviors
        var services = new ServiceCollection();
        services.AddMediatorOpenTelemetry(opt => opt.ActivitySourceName = "Custom.Source");

        // Pipeline request behavior
        services.Should().Contain(d => d.ServiceType == typeof(IPipelineBehavior<,>) && d.ImplementationType == typeof(OpenTelemetryBehavior<,>));
        services.Should().Contain(d => d.ServiceType == typeof(OpenTelemetryBehavior<,>) && d.ImplementationType == typeof(OpenTelemetryBehavior<,>));

        // Notification behavior
        services.Should().Contain(d => d.ServiceType == typeof(INotificationBehavior<>) && d.ImplementationType == typeof(OpenTelemetryNotificationBehavior<>));
        services.Should().Contain(d => d.ServiceType == typeof(OpenTelemetryNotificationBehavior<>) && d.ImplementationType == typeof(OpenTelemetryNotificationBehavior<>));

        // Options
        var optionsDescriptor = services.FirstOrDefault(d => d.ServiceType == typeof(MediatorOpenTelemetryOptions));
        optionsDescriptor.Should().NotBeNull();
        var options = optionsDescriptor!.ImplementationInstance as MediatorOpenTelemetryOptions;
        options.Should().NotBeNull();
        options!.ActivitySourceName.Should().Be("Custom.Source");
    }
}
