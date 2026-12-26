// Copyright © Erickson Lopez. MIT License.
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using AwesomeAssertions;
using Microsoft.Extensions.DependencyInjection;
using Xunit;

namespace EricksonLopez.Mediator.RateLimiting.Tests;

public sealed class RateLimitingForensicTests
{
    private sealed class PriorOpenBehavior<TRequest, TResponse> : IPipelineBehavior<TRequest, TResponse>
    {
        public ValueTask<TResponse> Handle<TNext>(TRequest request, TNext next, CancellationToken cancellationToken = default)
            where TNext : struct, INext<TResponse>
            => next.InvokeAsync();
    }

    [Fact]
    public void AddMediatorRateLimiting_WhenAnotherOpenBehaviorExists_PreservesBothRegistrations()
    {
        var services = new ServiceCollection();
        services.AddTransient(typeof(IPipelineBehavior<,>), typeof(PriorOpenBehavior<,>));
        services.AddMediatorRateLimiting();

        services.Count(d => d.ServiceType == typeof(IPipelineBehavior<,>)).Should().Be(2);
    }
}
