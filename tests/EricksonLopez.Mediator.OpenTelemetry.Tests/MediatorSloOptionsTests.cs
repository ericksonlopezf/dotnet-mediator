// Copyright © Erickson Lopez. MIT License.
using System.Diagnostics;
using System.Threading;
using System.Threading.Tasks;
using AwesomeAssertions;
using EricksonLopez.Mediator;
using EricksonLopez.Mediator.OpenTelemetry;
using EricksonLopez.Result;
using Xunit;

namespace EricksonLopez.Mediator.OpenTelemetry.Tests;

[Collection("OpenTelemetryTests")]
public sealed class MediatorSloOptionsTests
{
    public sealed record SloSampleCommand : ICommand<Result<string>>;

    private readonly struct ResultNext(Result<string> outcome) : INext<Result<string>>
    {
        public ValueTask<Result<string>> InvokeAsync() => new(outcome);
    }

    [Fact]
    public async Task OpenTelemetryBehavior_TagsResultFailureWithoutReflectionAndAppliesSloOptions()
    {
        Activity? captured = null;
        using var listener = new ActivityListener
        {
            ShouldListenTo = static src => src.Name == "Custom.Slo.Meter",
            Sample = static (ref ActivityCreationOptions<ActivityContext> _) => ActivitySamplingResult.AllDataAndRecorded,
            ActivityStopped = act => captured = act
        };
        ActivitySource.AddActivityListener(listener);

        var slo = new MediatorSloOptions
        {
            MeterName = "Custom.Slo.Meter",
            AvailabilityTarget = 0.9995,
            LatencyP95Ms = 150,
            LatencyP99Ms = 300
        };

        var behavior = new OpenTelemetryBehavior<SloSampleCommand, Result<string>>(slo);
        var failed = Result<string>.Failure(Error.Validation("Order.InvalidTotal", "Order total must be positive."));

        var response = await behavior.Handle(new SloSampleCommand(), new ResultNext(failed), CancellationToken.None);

        response.IsFailure.Should().BeTrue();
        captured.Should().NotBeNull();
        captured!.Status.Should().Be(ActivityStatusCode.Error);
        captured.GetTagItem("mediator.error.code").Should().Be("Order.InvalidTotal");
    }
}
