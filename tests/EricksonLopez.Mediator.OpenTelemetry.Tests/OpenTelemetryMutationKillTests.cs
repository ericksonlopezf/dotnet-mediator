// Copyright © Erickson Lopez. MIT License.
using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Diagnostics.Metrics;
using System.Threading;
using System.Threading.Tasks;
using AwesomeAssertions;
using EricksonLopez.Mediator;
using EricksonLopez.Mediator.OpenTelemetry;
using EricksonLopez.Mediator.Testing;
using EricksonLopez.Result;
using Xunit;

namespace EricksonLopez.Mediator.OpenTelemetry.Tests;

public sealed class OpenTelemetryMutationKillTests
{
    private sealed record SampleCommand(string Name) : ICommand<string>;

    private sealed class CustomOutcomeResult(bool isFailure, Error? error) : IResultOutcome
    {
        public bool IsSuccess => !isFailure;
        public bool IsFailure => isFailure;
        public bool IsUninitialized => false;
        public Error? Error => error;
        public object? RawValue => null;
    }

    private sealed record OutcomeCommand(string Name) : ICommand<CustomOutcomeResult>;

    [Fact]
    public void Options_DefaultValues_RecordErrorDescriptionsIsTrue()
    {
        var opts = new MediatorOpenTelemetryOptions();
        opts.RecordErrorDescriptions.Should().BeTrue();
        opts.ActivitySourceName.Should().Be("EricksonLopez.Mediator");
        opts.Slo.Should().NotBeNull();
    }

    [Fact]
    public async Task Constructors_NullGuardsAndPreferredSourceResolution_BehaveAsContracted()
    {
        Action nullSlo = () => _ = new OpenTelemetryBehavior<SampleCommand, string>((MediatorSloOptions)null!);
        nullSlo.Should().Throw<ArgumentNullException>().WithParameterName("sloOptions");

        Action nullOptsInPair = () => _ = new OpenTelemetryBehavior<SampleCommand, string>(null!, new MediatorSloOptions());
        nullOptsInPair.Should().Throw<ArgumentNullException>().WithParameterName("options");

        Action nullSloInPair = () => _ = new OpenTelemetryBehavior<SampleCommand, string>(new MediatorOpenTelemetryOptions(), null!);
        nullSloInPair.Should().Throw<ArgumentNullException>().WithParameterName("sloOptions");

        var recordedSources = new List<string>();
        using var listener = new ActivityListener
        {
            ShouldListenTo = src => src.Name.StartsWith("KillTest.", StringComparison.Ordinal),
            Sample = (ref ActivityCreationOptions<ActivityContext> _) => ActivitySamplingResult.AllDataAndRecorded,
            ActivityStopped = a => recordedSources.Add(a.Source.Name)
        };
        ActivitySource.AddActivityListener(listener);

        // When ActivitySourceName is custom, prefer it over sloOptions.MeterName
        var customBehavior = new OpenTelemetryBehavior<SampleCommand, string>(
            new MediatorOpenTelemetryOptions { ActivitySourceName = "KillTest.Preferred" },
            new MediatorSloOptions { MeterName = "KillTest.Fallback" });
        await customBehavior.Handle(new SampleCommand("a"), new DelegateNext<string>(() => new ValueTask<string>("ok")), CancellationToken.None);

        // When ActivitySourceName is default ("EricksonLopez.Mediator") or empty, fall back to sloOptions.MeterName
        var fallbackBehavior1 = new OpenTelemetryBehavior<SampleCommand, string>(
            new MediatorOpenTelemetryOptions { ActivitySourceName = "EricksonLopez.Mediator" },
            new MediatorSloOptions { MeterName = "KillTest.Fallback1" });
        await fallbackBehavior1.Handle(new SampleCommand("b"), new DelegateNext<string>(() => new ValueTask<string>("ok")), CancellationToken.None);

        var fallbackBehavior2 = new OpenTelemetryBehavior<SampleCommand, string>(
            new MediatorOpenTelemetryOptions { ActivitySourceName = string.Empty },
            new MediatorSloOptions { MeterName = "KillTest.Fallback2" });
        await fallbackBehavior2.Handle(new SampleCommand("c"), new DelegateNext<string>(() => new ValueTask<string>("ok")), CancellationToken.None);

        recordedSources.Should().Contain("KillTest.Preferred");
        recordedSources.Should().Contain("KillTest.Fallback1");
        recordedSources.Should().Contain("KillTest.Fallback2");
    }

    [Fact]
    public async Task Handle_SloLatencyBreachAndNoListener_TagsOnlyWhenActiveAndBreached()
    {
        Activity? captured = null;
        using var listener = new ActivityListener
        {
            ShouldListenTo = src => src.Name == "KillTest.SloBreach",
            Sample = (ref ActivityCreationOptions<ActivityContext> _) => ActivitySamplingResult.AllDataAndRecorded,
            ActivityStopped = a => captured = a
        };
        ActivitySource.AddActivityListener(listener);

        var sloOptions = new MediatorOpenTelemetryOptions
        {
            ActivitySourceName = "KillTest.SloBreach",
            Slo = new MediatorSloOptions { LatencyP99Ms = 1.0 }
        };
        var behavior = new OpenTelemetryBehavior<SampleCommand, string>(sloOptions);

        await behavior.Handle(
            new SampleCommand("slow"),
            new DelegateNext<string>(async () =>
            {
                await Task.Delay(25);
                return "done";
            }),
            CancellationToken.None);

        captured.Should().NotBeNull();
        captured!.GetTagItem("mediator.slo.latency_p99_breached").Should().Be(true);

        // Without listener (activity == null) and LatencyP99Ms = 0, should not throw
        var unObserved = new OpenTelemetryBehavior<SampleCommand, string>(
            new MediatorOpenTelemetryOptions
            {
                ActivitySourceName = "KillTest.Unobserved",
                Slo = new MediatorSloOptions { LatencyP99Ms = 0.0 }
            });
        var res = await unObserved.Handle(new SampleCommand("x"), new DelegateNext<string>("ok"), CancellationToken.None);
        res.Should().Be("ok");
    }

    [Fact]
    public async Task Handle_ResultOutcomeFailureAndNullError_SetsTagsStatusAndRedactsWhenDisabled()
    {
        var stopped = new List<Activity>();
        using var listener = new ActivityListener
        {
            ShouldListenTo = src => src.Name.StartsWith("KillTest.Outcome", StringComparison.Ordinal),
            Sample = (ref ActivityCreationOptions<ActivityContext> _) => ActivitySamplingResult.AllDataAndRecorded,
            ActivityStopped = a => stopped.Add(a)
        };
        ActivitySource.AddActivityListener(listener);

        long requestsRecorded = 0;
        long failuresRecorded = 0;
        using var meterListener = new MeterListener();
        meterListener.InstrumentPublished = (inst, ml) =>
        {
            if (inst.Meter.Name == MediatorMetrics.MeterName)
            {
                ml.EnableMeasurementEvents(inst);
            }
        };
        meterListener.SetMeasurementEventCallback<long>((inst, measurement, _, _) =>
        {
            if (inst.Name == "mediator.requests.total")
            {
                Interlocked.Add(ref requestsRecorded, measurement);
            }
            else if (inst.Name == "mediator.requests.failures")
            {
                Interlocked.Add(ref failuresRecorded, measurement);
            }
        });
        meterListener.Start();

        // Default (RecordErrorDescriptions = true)
        var defaultBehavior = new OpenTelemetryBehavior<OutcomeCommand, CustomOutcomeResult>(
            new MediatorOpenTelemetryOptions { ActivitySourceName = "KillTest.Outcome.Default" });

        await defaultBehavior.Handle(
            new OutcomeCommand("err"),
            new DelegateNext<CustomOutcomeResult>(new CustomOutcomeResult(true, Error.Failure("E.42", "Sensitive detail"))),
            CancellationToken.None);

        await defaultBehavior.Handle(
            new OutcomeCommand("nullerr"),
            new DelegateNext<CustomOutcomeResult>(new CustomOutcomeResult(true, null)),
            CancellationToken.None);

        // Redacted (RecordErrorDescriptions = false)
        var redactedBehavior = new OpenTelemetryBehavior<OutcomeCommand, CustomOutcomeResult>(
            new MediatorOpenTelemetryOptions
            {
                ActivitySourceName = "KillTest.Outcome.Redacted",
                RecordErrorDescriptions = false
            });

        await redactedBehavior.Handle(
            new OutcomeCommand("redacted"),
            new DelegateNext<CustomOutcomeResult>(new CustomOutcomeResult(true, Error.Failure("E.99", "Secret PII"))),
            CancellationToken.None);

        stopped.Should().HaveCount(3);
        stopped[0].GetTagItem("mediator.result.status").Should().Be("error");
        stopped[0].GetTagItem("mediator.error.code").Should().Be("E.42");
        stopped[0].Status.Should().Be(ActivityStatusCode.Error);
        stopped[0].StatusDescription.Should().Be("Sensitive detail");

        stopped[1].GetTagItem("mediator.error.code").Should().Be("Result.Failure");
        stopped[2].Status.Should().Be(ActivityStatusCode.Error);
        stopped[2].StatusDescription.Should().BeNull();

        requestsRecorded.Should().BeGreaterThanOrEqualTo(3);
        failuresRecorded.Should().BeGreaterThanOrEqualTo(3);
    }

    [Fact]
    public async Task Handle_CancellationAndExceptionRedaction_SetsExpectedStatus()
    {
        var stopped = new List<Activity>();
        using var listener = new ActivityListener
        {
            ShouldListenTo = src => src.Name.StartsWith("KillTest.Faults", StringComparison.Ordinal),
            Sample = (ref ActivityCreationOptions<ActivityContext> _) => ActivitySamplingResult.AllDataAndRecorded,
            ActivityStopped = a => stopped.Add(a)
        };
        ActivitySource.AddActivityListener(listener);

        var behaviorDefault = new OpenTelemetryBehavior<SampleCommand, string>(
            new MediatorOpenTelemetryOptions { ActivitySourceName = "KillTest.Faults.Default" });

        using var cts = new CancellationTokenSource();
        cts.Cancel();
        Func<Task> cancelAct = async () => await behaviorDefault.Handle(
            new SampleCommand("cancel"),
            new DelegateNext<string>(() => throw new OperationCanceledException(cts.Token)),
            cts.Token);
        await cancelAct.Should().ThrowAsync<OperationCanceledException>();

        var behaviorRedacted = new OpenTelemetryBehavior<SampleCommand, string>(
            new MediatorOpenTelemetryOptions
            {
                ActivitySourceName = "KillTest.Faults.Redacted",
                RecordErrorDescriptions = false
            });
        Func<Task> errAct = async () => await behaviorRedacted.Handle(
            new SampleCommand("boom"),
            new DelegateNext<string>(() => throw new InvalidOperationException("PII secret boom")),
            CancellationToken.None);
        await errAct.Should().ThrowAsync<InvalidOperationException>();

        stopped.Should().HaveCount(2);
        stopped[0].GetTagItem("mediator.canceled").Should().Be(true);
        stopped[0].Status.Should().Be(ActivityStatusCode.Unset);
        stopped[0].StatusDescription.Should().BeNull();

        stopped[1].Status.Should().Be(ActivityStatusCode.Error);
        stopped[1].StatusDescription.Should().BeNull();
    }

    [Fact]
    public async Task Constructor_NullOptionsAndRepeatedCustomSource_DefaultsErrorDescriptionTrueAndReusesActivitySourceInstance()
    {
        var capturedActivities = new List<Activity>();
        using var listener = new ActivityListener
        {
            ShouldListenTo = src => src.Name == "EricksonLopez.Mediator" || src.Name == "KillTest.CachedSource",
            Sample = (ref ActivityCreationOptions<ActivityContext> _) => ActivitySamplingResult.AllDataAndRecorded,
            ActivityStopped = a => capturedActivities.Add(a)
        };
        ActivitySource.AddActivityListener(listener);

        // Null options must default _recordErrorDescriptions to true (not false)
        var nullOptsBehavior = new OpenTelemetryBehavior<OutcomeCommand, CustomOutcomeResult>(options: null);
        await nullOptsBehavior.Handle(
            new OutcomeCommand("null-opts"),
            new DelegateNext<CustomOutcomeResult>(new CustomOutcomeResult(true, Error.Failure("E.NullOpts", "Visible when options is null"))),
            CancellationToken.None);

        // Repeated ResolveActivitySource with same custom name must return same cached ActivitySource instance
        var b1 = new OpenTelemetryBehavior<SampleCommand, string>(new MediatorOpenTelemetryOptions { ActivitySourceName = "KillTest.CachedSource" });
        var b2 = new OpenTelemetryBehavior<SampleCommand, string>(new MediatorOpenTelemetryOptions { ActivitySourceName = "KillTest.CachedSource" });
        await b1.Handle(new SampleCommand("1"), new DelegateNext<string>("ok"), CancellationToken.None);
        await b2.Handle(new SampleCommand("2"), new DelegateNext<string>("ok"), CancellationToken.None);

        capturedActivities.Should().HaveCount(3);
        capturedActivities[0].StatusDescription.Should().Be("Visible when options is null");
        object.ReferenceEquals(capturedActivities[1].Source, capturedActivities[2].Source).Should().BeTrue();
    }
}
