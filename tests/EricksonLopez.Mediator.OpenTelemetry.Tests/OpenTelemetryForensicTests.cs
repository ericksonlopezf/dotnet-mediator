// Copyright © Erickson Lopez. MIT License.
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using AwesomeAssertions;
using EricksonLopez.Result;
using Microsoft.Extensions.DependencyInjection;
using Xunit;

namespace EricksonLopez.Mediator.OpenTelemetry.Tests;

[Collection("OpenTelemetryTests")]
public sealed class OpenTelemetryForensicTests
{
    public sealed record SampleOtelCmd(string Id) : ICommand<Result<string>>;

    private sealed class DummyFirstBehavior<TReq, TRes> : IPipelineBehavior<TReq, TRes>
    {
        public ValueTask<TRes> Handle<TNext>(TReq request, TNext next, CancellationToken cancellationToken = default)
            where TNext : struct, INext<TRes>
            => next.InvokeAsync();
    }

    [Fact]
    public void DiActivation_WhenBothOpenTelemetryOptionsAndSloOptionsAreRegistered_ResolvesWithoutAmbiguity()
    {
        var services = new ServiceCollection();
        services.AddMediatorOpenTelemetry(o => o.ActivitySourceName = "CustomMediatorSource");
        services.AddSingleton(new MediatorSloOptions { LatencyP95Ms = 150.0 });

        using var sp = services.BuildServiceProvider();
        var behavior = sp.GetRequiredService<IPipelineBehavior<SampleOtelCmd, Result<string>>>();

        behavior.Should().NotBeNull();
    }

    [Fact]
    public void AddMediatorOpenTelemetry_WhenAnotherOpenBehaviorExists_PreservesAllRegistrationsViaEnumerable()
    {
        var services = new ServiceCollection();
        services.AddTransient(typeof(IPipelineBehavior<,>), typeof(DummyFirstBehavior<,>));
        services.AddMediatorOpenTelemetry();

        services.Count(d => d.ServiceType == typeof(IPipelineBehavior<,>)).Should().Be(2);
    }

    [Fact]
    public void ActivitySourceCache_WhenFloodedWithDynamicSourceNames_CapsCachedEntryCount()
    {
        var cacheField = typeof(OpenTelemetryBehavior<SampleOtelCmd, Result<string>>)
            .GetField("ActivitySourceCache", System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Static);
        cacheField.Should().NotBeNull();

        for (int i = 0; i < 600; i++)
        {
            _ = new OpenTelemetryBehavior<SampleOtelCmd, Result<string>>(new MediatorOpenTelemetryOptions
            {
                ActivitySourceName = $"FloodTenant_{i}"
            });
        }

        int count = (int)cacheField!.GetValue(null)!.GetType().GetProperty("Count")!.GetValue(cacheField.GetValue(null))!;
        count.Should().BeLessThanOrEqualTo(256);
    }
}
