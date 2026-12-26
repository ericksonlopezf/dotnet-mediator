// Copyright © Erickson Lopez. MIT License.
using System;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using AwesomeAssertions;
using EricksonLopez.Mediator;
using EricksonLopez.Mediator.Behaviors;
using EricksonLopez.Mediator.Generated;
using Microsoft.Extensions.DependencyInjection;
using Xunit;

namespace EricksonLopez.Mediator.Tests;

#region REM-05 Parallel Scope Isolation Fixtures

public sealed class AdvScopedDbContext : IDisposable
{
    private int _inFlightOperations;
    public Guid InstanceId { get; } = Guid.NewGuid();
    public bool IsDisposed { get; private set; }

    public async Task SimulateConcurrentDbWorkAsync(CancellationToken ct)
    {
        ObjectDisposedException.ThrowIf(IsDisposed, this);

        // Strict EF Core Concurrency Check: If same instance is used concurrently, crash!
        if (Interlocked.Increment(ref _inFlightOperations) > 1)
        {
            throw new InvalidOperationException(
                "A second operation was started on this context instance before a previous operation completed. " +
                "This is usually caused by different threads using the same instance of DbContext concurrently.");
        }

        try
        {
            await Task.Delay(30, ct).ConfigureAwait(false);
        }
        finally
        {
            Interlocked.Decrement(ref _inFlightOperations);
        }
    }

    public void Dispose()
    {
        IsDisposed = true;
    }
}

[PublishStrategy(PublishStrategy.Parallel)]
public sealed class AdvParallelScopedNotification : INotification
{
    public ConcurrentBag<Guid> ObservedInstanceIds { get; } = new();
    public ConcurrentBag<AdvScopedDbContext> ObservedContexts { get; } = new();
}

public sealed class AdvParallelScopeHandler1(AdvScopedDbContext db) : INotificationHandler<AdvParallelScopedNotification>
{
    public async ValueTask Handle(AdvParallelScopedNotification notification, CancellationToken cancellationToken)
    {
        notification.ObservedInstanceIds.Add(db.InstanceId);
        notification.ObservedContexts.Add(db);
        await db.SimulateConcurrentDbWorkAsync(cancellationToken);
    }
}

public sealed class AdvParallelScopeHandler2(AdvScopedDbContext db) : INotificationHandler<AdvParallelScopedNotification>
{
    public async ValueTask Handle(AdvParallelScopedNotification notification, CancellationToken cancellationToken)
    {
        notification.ObservedInstanceIds.Add(db.InstanceId);
        notification.ObservedContexts.Add(db);
        await db.SimulateConcurrentDbWorkAsync(cancellationToken);
    }
}

[PublishStrategy(PublishStrategy.Parallel)]
public sealed class AdvParallelFaultNotification : INotification;

public sealed class AdvParallelFaultHandler1 : INotificationHandler<AdvParallelFaultNotification>
{
    public ValueTask Handle(AdvParallelFaultNotification notification, CancellationToken cancellationToken)
        => throw new InvalidOperationException("Parallel fault 1");
}

public sealed class AdvParallelFaultHandler2 : INotificationHandler<AdvParallelFaultNotification>
{
    public ValueTask Handle(AdvParallelFaultNotification notification, CancellationToken cancellationToken)
        => throw new ArgumentException("Parallel fault 2");
}

#endregion

#region REM-03 Ping-Pong Recursion Fixtures

public sealed record AdvPingPingRequest(int Step, int MaxSteps);
public sealed record AdvPongPongRequest(int Step, int MaxSteps);

public readonly struct AdvMockNext<TResponse>(Func<ValueTask<TResponse>> callback) : INext<TResponse>
{
    public ValueTask<TResponse> InvokeAsync() => callback();
}

#endregion

public class ChallengerRM1AdversarialTests2
{
    // SECTION 1: REM-03 (Recursion Guard & Cross-Type Circular Ping-Pong)

    [Fact]
    public async Task Adv_REM03_CircularPingPongRecursion_TrapsCleanlyAtConfiguredLimit()
    {
        MediatorRecursionContext.Reset();
        const int maxDepth = 12;

        var pingBehavior = new MaxRecursionDepthBehavior<AdvPingPingRequest, int>(maxDepth);
        var pongBehavior = new MaxRecursionDepthBehavior<AdvPongPongRequest, int>(maxDepth);

        // Circular mutual recursion: Ping -> Pong -> Ping -> Pong ...
        async ValueTask<int> StepPing(int step)
        {
            var req = new AdvPingPingRequest(step, 1000);
            return await pingBehavior.Handle(req, new AdvMockNext<int>(() => StepPong(step + 1)), CancellationToken.None);
        }

        async ValueTask<int> StepPong(int step)
        {
            var req = new AdvPongPongRequest(step, 1000);
            return await pongBehavior.Handle(req, new AdvMockNext<int>(() => StepPing(step + 1)), CancellationToken.None);
        }

        // Act
        var act = async () => await StepPing(1);

        // Assert: MUST trap with MediatorRecursionException (not 0xC00000FD)
        var ex = await act.Should().ThrowAsync<MediatorRecursionException>();
        ex.Which.MaxDepth.Should().Be(maxDepth);
        ex.Which.CurrentDepth.Should().Be(maxDepth);
        ex.Which.Message.Should().Contain($"ELM014: Maximum mediator dispatch recursion depth of {maxDepth} exceeded");

        // Derives from InvalidOperationException for backwards compatibility
        ex.Which.Should().BeAssignableTo<InvalidOperationException>();

        // AsyncLocal depth must be cleanly unwound to 0
        MediatorRecursionContext.CurrentDepth.Should().Be(0);
        MediatorRecursionContext.Depth.Should().Be(0);
    }

    [Fact]
    public async Task Adv_REM03_DepthUnwindsToZero_SubsequentDispatchSucceedsCleanly()
    {
        MediatorRecursionContext.Reset();
        const int maxDepth = 6;
        var behavior = new MaxRecursionDepthBehavior<AdvPingPingRequest, int>(maxDepth);

        // 1. Trigger recursion trap
        async ValueTask<int> InfiniteRecursion(int step)
        {
            return await behavior.Handle(
                new AdvPingPingRequest(step, 100),
                new AdvMockNext<int>(() => InfiniteRecursion(step + 1)),
                CancellationToken.None);
        }

        await Assert.ThrowsAsync<MediatorRecursionException>(async () => await InfiniteRecursion(1));

        // Depth unwound to 0
        MediatorRecursionContext.CurrentDepth.Should().Be(0);

        // 2. Perform a subsequent valid request: MUST succeed
        var normalCall = await behavior.Handle(
            new AdvPingPingRequest(1, 1),
            new AdvMockNext<int>(() => new ValueTask<int>(999)),
            CancellationToken.None);

        normalCall.Should().Be(999);
        MediatorRecursionContext.CurrentDepth.Should().Be(0);
    }

    [Fact]
    public async Task Adv_REM03_HandlerException_PreservesZeroDepthUnwinding()
    {
        MediatorRecursionContext.Reset();
        var behavior = new MaxRecursionDepthBehavior<AdvPingPingRequest, int>(10);

        async ValueTask<int> ThrowingHandler(int step)
        {
            if (step >= 4)
            {
                throw new InvalidOperationException("Simulated domain handler failure");
            }

            return await behavior.Handle(
                new AdvPingPingRequest(step, 10),
                new AdvMockNext<int>(() => ThrowingHandler(step + 1)),
                CancellationToken.None);
        }

        // Act & Assert
        var ex = await Assert.ThrowsAsync<InvalidOperationException>(async () => await ThrowingHandler(1));
        ex.Message.Should().Be("Simulated domain handler failure");

        // Depth must be 0 even after domain exception
        MediatorRecursionContext.CurrentDepth.Should().Be(0);
    }

    [Fact]
    public async Task Adv_REM03_BoundaryCondition_DepthEqualsMaxDepthMinusOne_Succeeds()
    {
        MediatorRecursionContext.Reset();
        const int maxDepth = 5;
        var behavior = new MaxRecursionDepthBehavior<AdvPingPingRequest, int>(maxDepth);

        // Max allowed depth is 5, so a chain of exactly 4 hops reaches depth 4 (< 5) and completes
        async ValueTask<int> BoundedRecursion(int step, int target)
        {
            if (step == target)
            {
                return step;
            }

            return await behavior.Handle(
                new AdvPingPingRequest(step, target),
                new AdvMockNext<int>(() => BoundedRecursion(step + 1, target)),
                CancellationToken.None);
        }

        var result = await BoundedRecursion(1, 4);
        result.Should().Be(4);
        MediatorRecursionContext.CurrentDepth.Should().Be(0);

        // Reaching 5 hops (target 7 attempts to call Handle at depth 5 >= 5) triggers trap
        await Assert.ThrowsAsync<MediatorRecursionException>(async () => await BoundedRecursion(1, 7));
        MediatorRecursionContext.CurrentDepth.Should().Be(0);
    }

    [Fact]
    public void Adv_REM03_MaxDepth_ConstructorValidation()
    {
        var actZero = () => new MaxRecursionDepthBehavior<AdvPingPingRequest, int>(0);
        actZero.Should().Throw<ArgumentOutOfRangeException>()
            .WithParameterName("maxDepth");

        var actNeg = () => new MaxRecursionDepthBehavior<AdvPingPingRequest, int>(-10);
        actNeg.Should().Throw<ArgumentOutOfRangeException>()
            .WithParameterName("maxDepth");

        var defaultBehavior = new MaxRecursionDepthBehavior<AdvPingPingRequest, int>();
        defaultBehavior.MaxDepth.Should().Be(MaxRecursionDepthBehavior<AdvPingPingRequest, int>.DefaultMaxDepth);
        defaultBehavior.MaxDepth.Should().Be(64);
    }

    [Fact]
    public async Task Adv_REM03_HighConcurrency_AsyncLocalTotalIsolation()
    {
        MediatorRecursionContext.Reset();
        const int concurrentCallers = 50;
        var behavior = new MaxRecursionDepthBehavior<AdvPingPingRequest, int>(8);
        var exceptions = new ConcurrentBag<Exception>();
        var trappedCount = 0;
        var successCount = 0;

        async Task ExecuteCaller(int id)
        {
            var targetHops = (id % 2 == 0) ? 5 : 12; // Even succeeds (5 hops < 8), Odd traps (12 hops >= 8)

            async ValueTask<int> Chain(int current)
            {
                if (current >= targetHops) return current;

                return await behavior.Handle(
                    new AdvPingPingRequest(current, targetHops),
                    new AdvMockNext<int>(() => Chain(current + 1)),
                    CancellationToken.None);
            }

            try
            {
                await Chain(1);
                Interlocked.Increment(ref successCount);
            }
            catch (MediatorRecursionException)
            {
                Interlocked.Increment(ref trappedCount);
            }
            catch (Exception ex)
            {
                exceptions.Add(ex);
            }
        }

        var tasks = Enumerable.Range(0, concurrentCallers).Select(ExecuteCaller);
        await Task.WhenAll(tasks);

        exceptions.Should().BeEmpty("AsyncLocal recursion depth context must NOT cross-contaminate between threads");
        successCount.Should().Be(25);
        trappedCount.Should().Be(25);
        MediatorRecursionContext.CurrentDepth.Should().Be(0);
    }

    [Fact]
    public async Task Adv_REM03_PreCancellation_ThrowsBeforeIncrementingDepth()
    {
        MediatorRecursionContext.Reset();
        var behavior = new MaxRecursionDepthBehavior<AdvPingPingRequest, int>(10);

        using var cts = new CancellationTokenSource();
        cts.Cancel();

        var act = async () => await behavior.Handle(
            new AdvPingPingRequest(1, 1),
            new AdvMockNext<int>(() => new ValueTask<int>(1)),
            cts.Token);

        await act.Should().ThrowAsync<OperationCanceledException>();
        MediatorRecursionContext.CurrentDepth.Should().Be(0);
    }

    // SECTION 2: REM-05 (Parallel Publish Child Scope Isolation & Thread Safety)

    [Fact]
    public async Task Adv_REM05_ParallelPublish_EachHandlerRunsInIsolatedScope_DifferentScopedInstances()
    {
        var services = new ServiceCollection();
        services.AddScoped<AdvScopedDbContext>();
        services.AddEricksonLopezMediator();

        var provider = services.BuildServiceProvider();
        var mediator = provider.GetRequiredService<IMediator>();

        var notification = new AdvParallelScopedNotification();

        // Act: Publish parallel notification
        await mediator.Publish(notification);

        // Assert: Both handlers executed
        notification.ObservedInstanceIds.Should().HaveCount(2);

        // CRITICAL: Scope Isolation Invariant - Both handlers MUST have received DISTINCT DbContext instances!
        var idList = notification.ObservedInstanceIds.ToList();
        idList[0].Should().NotBe(idList[1],
            "Each parallel notification handler MUST execute within an isolated child scope with distinct scoped service instances");

        // CRITICAL: Scope Disposal Invariant - Both child scopes MUST have been disposed via 'await using var childScope'
        notification.ObservedContexts.Should().HaveCount(2);
        notification.ObservedContexts.All(c => c.IsDisposed).Should().BeTrue(
            "Both child scopes must be disposed on exit, disposing their scoped services");
    }

    [Fact]
    public async Task Adv_REM05_ParallelPublish_MultipleConcurrentPublishCalls_RemainThreadSafe()
    {
        var services = new ServiceCollection();
        services.AddScoped<AdvScopedDbContext>();
        services.AddEricksonLopezMediator();

        var provider = services.BuildServiceProvider();
        var mediator = provider.GetRequiredService<IMediator>();

        const int iterations = 10;
        var tasks = Enumerable.Range(0, iterations).Select(async _ =>
        {
            var notification = new AdvParallelScopedNotification();
            await mediator.Publish(notification);
            notification.ObservedInstanceIds.Distinct().Should().HaveCount(2);
            notification.ObservedContexts.All(c => c.IsDisposed).Should().BeTrue();
        });

        await Task.WhenAll(tasks);
    }

    [Fact]
    public async Task Adv_REM05_ParallelPublish_SingleHandlerFailure_WrappedInNotificationHandlerAggregateException()
    {
        var services = new ServiceCollection();
        services.AddEricksonLopezMediator();

        var provider = services.BuildServiceProvider();
        var mediator = provider.GetRequiredService<IMediator>();

        var notification = new AdvParallelFaultNotification();

        // Act & Assert
        var act = async () => await mediator.Publish(notification);

        var aggEx = await act.Should().ThrowAsync<NotificationHandlerAggregateException>();
        aggEx.Which.HandlerExceptions.Should().HaveCount(2);
        aggEx.Which.HandlerExceptions.Any(e => e is InvalidOperationException && e.Message == "Parallel fault 1").Should().BeTrue();
        aggEx.Which.HandlerExceptions.Any(e => e is ArgumentException && e.Message == "Parallel fault 2").Should().BeTrue();
    }
}
