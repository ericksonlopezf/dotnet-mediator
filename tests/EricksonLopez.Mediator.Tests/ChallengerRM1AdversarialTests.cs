// Copyright © Erickson Lopez. MIT License.
using System;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using AwesomeAssertions;
using EricksonLopez.Mediator;
using Xunit;

namespace EricksonLopez.Mediator.Tests;

#region Adversarial Fixtures

public readonly record struct AdvPingStructCommand(int Value) : ICommand<int>;

public sealed class AdvPingStructCommandHandler : ICommandHandler<AdvPingStructCommand, int>
{
    public ValueTask<int> Handle(AdvPingStructCommand command, CancellationToken cancellationToken)
    {
        return new ValueTask<int>(command.Value * 3);
    }
}

public readonly record struct AdvLargeStructCommand(
    long A, long B, long C, long D,
    long E, long F, long G, long H,
    long I, long J, long K, long L,
    long M, long N, long O, long P) : ICommand<long>
{
    public long Sum => A + B + C + D + E + F + G + H + I + J + K + L + M + N + O + P;
}

public sealed class AdvLargeStructCommandHandler : ICommandHandler<AdvLargeStructCommand, long>
{
    public ValueTask<long> Handle(AdvLargeStructCommand command, CancellationToken cancellationToken)
    {
        return new ValueTask<long>(command.Sum);
    }
}

#pragma warning disable ELM013 // Intentional adversarial struct-with-array test fixture
public readonly record struct AdvRefStructCommand(string Name, int[] Data) : ICommand<int>;
#pragma warning restore ELM013

public sealed class AdvRefStructCommandHandler : ICommandHandler<AdvRefStructCommand, int>
{
    public ValueTask<int> Handle(AdvRefStructCommand command, CancellationToken cancellationToken)
    {
        return new ValueTask<int>(command.Name.Length + command.Data.Length);
    }
}

public readonly record struct AdvPingStructQuery(int Multiplier) : IQuery<int>;

public sealed class AdvPingStructQueryHandler : IQueryHandler<AdvPingStructQuery, int>
{
    public ValueTask<int> Handle(AdvPingStructQuery query, CancellationToken cancellationToken)
    {
        return new ValueTask<int>(query.Multiplier * 7);
    }
}

public readonly record struct AdvStructResponse(int Value, bool Success);

public readonly record struct AdvComplexStructQuery(int Seed) : IQuery<AdvStructResponse>;

public sealed class AdvComplexStructQueryHandler : IQueryHandler<AdvComplexStructQuery, AdvStructResponse>
{
    public ValueTask<AdvStructResponse> Handle(AdvComplexStructQuery query, CancellationToken cancellationToken)
    {
        return new ValueTask<AdvStructResponse>(new AdvStructResponse(query.Seed * 10, true));
    }
}

public sealed record AdvPingClassCommand(string Payload) : ICommand<string>;

public sealed class AdvPingClassCommandHandler : ICommandHandler<AdvPingClassCommand, string>
{
    public ValueTask<string> Handle(AdvPingClassCommand command, CancellationToken cancellationToken)
    {
        return new ValueTask<string>("ClassEcho: " + command.Payload);
    }
}

public sealed record AdvPingClassQuery(string Key) : IQuery<string>;

public sealed class AdvPingClassQueryHandler : IQueryHandler<AdvPingClassQuery, string>
{
    public ValueTask<string> Handle(AdvPingClassQuery query, CancellationToken cancellationToken)
    {
        return new ValueTask<string>("QueryEcho: " + query.Key);
    }
}

public sealed record AdvPingNotification(string Topic) : INotification;

public sealed class AdvRecordingNotificationHandler : INotificationHandler<AdvPingNotification>
{
    public ConcurrentBag<string> ReceivedTopics { get; } = new();

    public ValueTask Handle(AdvPingNotification notification, CancellationToken cancellationToken)
    {
        ReceivedTopics.Add(notification.Topic);
        return ValueTask.CompletedTask;
    }
}

#endregion

[Collection("StaticMediator")]
public class ChallengerRM1AdversarialTests
{
    // DIMENSION 1: REM-02 (Struct Command/Query Zero-Allocation Verification)

    [Fact]
    public async Task Adv_REM02_StructCommand_ZeroAlloc_10kIterations()
    {
        StaticMediator.Reset();
        StaticMediator.RegisterCommandHandler(new AdvPingStructCommandHandler());

        var cmd = new AdvPingStructCommand(7);

        // Warmup
        var warmup = await StaticMediator.SendCommand<AdvPingStructCommand, int>(cmd, CancellationToken.None);
        warmup.Should().Be(21);

        GC.Collect();
        GC.WaitForPendingFinalizers();
        GC.Collect();

        const int iterations = 10_000;
        int sum = 0;
        long before = GC.GetAllocatedBytesForCurrentThread();
        for (int i = 0; i < iterations; i++)
        {
            sum += await StaticMediator.SendCommand<AdvPingStructCommand, int>(cmd, CancellationToken.None);
        }
        long after = GC.GetAllocatedBytesForCurrentThread();

        sum.Should().Be(21 * iterations);
        (after - before).Should().Be(0, "StaticMediator.SendCommand struct dispatch MUST allocate strictly 0 bytes on heap across 10,000 iterations");
        StaticMediator.Reset();
    }

    [Fact]
    public async Task Adv_REM02_LargeStructCommand_ZeroAlloc()
    {
        StaticMediator.Reset();
        StaticMediator.RegisterCommandHandler(new AdvLargeStructCommandHandler());

        var cmd = new AdvLargeStructCommand(1, 2, 3, 4, 5, 6, 7, 8, 9, 10, 11, 12, 13, 14, 15, 16);
        long expectedSum = cmd.Sum; // 136

        // Warmup
        var warmup = await StaticMediator.SendCommand<AdvLargeStructCommand, long>(cmd, CancellationToken.None);
        warmup.Should().Be(expectedSum);

        GC.Collect();
        GC.WaitForPendingFinalizers();
        GC.Collect();

        const int iterations = 2_000;
        long sum = 0;
        long before = GC.GetAllocatedBytesForCurrentThread();
        for (int i = 0; i < iterations; i++)
        {
            sum += await StaticMediator.SendCommand<AdvLargeStructCommand, long>(cmd, CancellationToken.None);
        }
        long after = GC.GetAllocatedBytesForCurrentThread();

        sum.Should().Be(expectedSum * iterations);
        (after - before).Should().Be(0, "Large (128-byte) struct command dispatch MUST allocate strictly 0 bytes on heap");
        StaticMediator.Reset();
    }

    [Fact]
    public async Task Adv_REM02_StructCommand_WithReferenceFields_ZeroAlloc()
    {
        StaticMediator.Reset();
        StaticMediator.RegisterCommandHandler(new AdvRefStructCommandHandler());

        var cmd = new AdvRefStructCommand("AdversarialTestString", new int[] { 1, 2, 3, 4, 5 });

        // Warmup
        var warmup = await StaticMediator.SendCommand<AdvRefStructCommand, int>(cmd, CancellationToken.None);
        warmup.Should().Be("AdversarialTestString".Length + 5);

        GC.Collect();
        GC.WaitForPendingFinalizers();
        GC.Collect();

        const int iterations = 2_000;
        int sum = 0;
        long before = GC.GetAllocatedBytesForCurrentThread();
        for (int i = 0; i < iterations; i++)
        {
            sum += await StaticMediator.SendCommand<AdvRefStructCommand, int>(cmd, CancellationToken.None);
        }
        long after = GC.GetAllocatedBytesForCurrentThread();

        sum.Should().Be(warmup * iterations);
        (after - before).Should().Be(0, "Struct containing reference fields MUST allocate 0 bytes during dispatch");
        StaticMediator.Reset();
    }

    [Fact]
    public async Task Adv_REM02_StructQuery_ZeroAlloc_10kIterations()
    {
        StaticMediator.Reset();
        StaticMediator.RegisterQueryHandler(new AdvPingStructQueryHandler());

        var qry = new AdvPingStructQuery(5);

        // Warmup
        var warmup = await StaticMediator.SendQuery<AdvPingStructQuery, int>(qry, CancellationToken.None);
        warmup.Should().Be(35);

        GC.Collect();
        GC.WaitForPendingFinalizers();
        GC.Collect();

        const int iterations = 10_000;
        int sum = 0;
        long before = GC.GetAllocatedBytesForCurrentThread();
        for (int i = 0; i < iterations; i++)
        {
            sum += await StaticMediator.SendQuery<AdvPingStructQuery, int>(qry, CancellationToken.None);
        }
        long after = GC.GetAllocatedBytesForCurrentThread();

        sum.Should().Be(35 * iterations);
        (after - before).Should().Be(0, "StaticMediator.SendQuery struct dispatch MUST allocate strictly 0 bytes on heap across 10,000 iterations");
        StaticMediator.Reset();
    }

    [Fact]
    public async Task Adv_REM02_StructQuery_ComplexStructResult_ZeroAlloc()
    {
        StaticMediator.Reset();
        StaticMediator.RegisterQueryHandler(new AdvComplexStructQueryHandler());

        var qry = new AdvComplexStructQuery(4);

        // Warmup
        var warmup = await StaticMediator.SendQuery<AdvComplexStructQuery, AdvStructResponse>(qry, CancellationToken.None);
        warmup.Value.Should().Be(40);
        warmup.Success.Should().BeTrue();

        GC.Collect();
        GC.WaitForPendingFinalizers();
        GC.Collect();

        const int iterations = 2_000;
        int sum = 0;
        long before = GC.GetAllocatedBytesForCurrentThread();
        for (int i = 0; i < iterations; i++)
        {
            var res = await StaticMediator.SendQuery<AdvComplexStructQuery, AdvStructResponse>(qry, CancellationToken.None);
            sum += res.Value;
        }
        long after = GC.GetAllocatedBytesForCurrentThread();

        sum.Should().Be(40 * iterations);
        (after - before).Should().Be(0, "Complex struct response query dispatch MUST allocate strictly 0 bytes");
        StaticMediator.Reset();
    }

    // DIMENSION 1B: Polymorphic Fallback & Edge Cases (REM-02)

    [Fact]
    public async Task Adv_REM02_StructCommand_DispatchedVia_ICommandInterface_ResolvesAndExecutes()
    {
        StaticMediator.Reset();
        StaticMediator.RegisterCommandHandler(new AdvPingStructCommandHandler());

        // Cast struct to interface reference (polymorphic invocation)
        ICommand<int> polymorphicCmd = new AdvPingStructCommand(15);
        var result = await StaticMediator.SendCommand<ICommand<int>, int>(polymorphicCmd, CancellationToken.None);

        result.Should().Be(45);
        StaticMediator.Reset();
    }

    [Fact]
    public async Task Adv_REM02_ClassCommand_DispatchedVia_ICommandInterface_ResolvesAndExecutes()
    {
        StaticMediator.Reset();
        StaticMediator.RegisterCommandHandler(new AdvPingClassCommandHandler());

        ICommand<string> polymorphicCmd = new AdvPingClassCommand("HelloPolymorphic");
        var result = await StaticMediator.SendCommand<ICommand<string>, string>(polymorphicCmd, CancellationToken.None);

        result.Should().Be("ClassEcho: HelloPolymorphic");
        StaticMediator.Reset();
    }

    [Fact]
    public async Task Adv_REM02_StructQuery_DispatchedVia_IQueryInterface_ResolvesAndExecutes()
    {
        StaticMediator.Reset();
        StaticMediator.RegisterQueryHandler(new AdvPingStructQueryHandler());

        IQuery<int> polymorphicQry = new AdvPingStructQuery(9);
        var result = await StaticMediator.SendQuery<IQuery<int>, int>(polymorphicQry, CancellationToken.None);

        result.Should().Be(63);
        StaticMediator.Reset();
    }

    [Fact]
    public async Task Adv_REM02_ClassQuery_DispatchedVia_IQueryInterface_ResolvesAndExecutes()
    {
        StaticMediator.Reset();
        StaticMediator.RegisterQueryHandler(new AdvPingClassQueryHandler());

        IQuery<string> polymorphicQry = new AdvPingClassQuery("ConfigKey");
        var result = await StaticMediator.SendQuery<IQuery<string>, string>(polymorphicQry, CancellationToken.None);

        result.Should().Be("QueryEcho: ConfigKey");
        StaticMediator.Reset();
    }

    [Fact]
    public async Task Adv_REM02_UnregisteredCommand_ThrowsInvalidOperationException()
    {
        StaticMediator.Reset();
        var act = async () => await StaticMediator.SendCommand<AdvPingStructCommand, int>(new AdvPingStructCommand(1), CancellationToken.None);

        await act.Should().ThrowAsync<InvalidOperationException>()
            .WithMessage("*No static command handler registered*");
    }

    [Fact]
    public async Task Adv_REM02_UnregisteredQuery_ThrowsInvalidOperationException()
    {
        StaticMediator.Reset();
        var act = async () => await StaticMediator.SendQuery<AdvPingStructQuery, int>(new AdvPingStructQuery(1), CancellationToken.None);

        await act.Should().ThrowAsync<InvalidOperationException>()
            .WithMessage("*No static query handler registered*");
    }

    [Fact]
    public async Task Adv_REM02_CancelledCancellationToken_ThrowsOperationCanceledException()
    {
        StaticMediator.Reset();
        StaticMediator.RegisterCommandHandler(new AdvPingStructCommandHandler());

        using var cts = new CancellationTokenSource();
        cts.Cancel();

        var cmd = new AdvPingStructCommand(10);

        var act = async () => await StaticMediator.SendCommand<AdvPingStructCommand, int>(cmd, cts.Token);
        await act.Should().ThrowAsync<OperationCanceledException>();

        StaticMediator.Reset();
    }

    [Fact]
    public async Task Adv_REM02_DefaultStruct_DispatchesWithoutNullCheckFailure()
    {
        StaticMediator.Reset();
        StaticMediator.RegisterCommandHandler(new AdvPingStructCommandHandler());

        // Default struct has Value = 0
        var defaultCmd = default(AdvPingStructCommand);
        var result = await StaticMediator.SendCommand<AdvPingStructCommand, int>(defaultCmd, CancellationToken.None);

        result.Should().Be(0);
        StaticMediator.Reset();
    }

    [Fact]
    public async Task Adv_REM02_NullClassCommand_ThrowsArgumentNullException()
    {
        StaticMediator.Reset();
        StaticMediator.RegisterCommandHandler(new AdvPingClassCommandHandler());

        AdvPingClassCommand nullCmd = null!;
        var act = async () => await StaticMediator.SendCommand<AdvPingClassCommand, string>(nullCmd, CancellationToken.None);

        await act.Should().ThrowAsync<ArgumentNullException>()
            .WithParameterName("command");
        StaticMediator.Reset();
    }

    // DIMENSION 2: REM-04 (StaticMediator.Freeze & Handler Hijacking Invariant)

    [Fact]
    public async Task Adv_REM04_Freeze_BlocksCommandHandlerRegistration_DoesNotMutateExisting()
    {
        StaticMediator.Reset();
        StaticMediator.IsFrozen.Should().BeFalse();

        var originalHandler = new AdvPingStructCommandHandler();
        StaticMediator.RegisterCommandHandler(originalHandler);

        StaticMediator.Freeze();
        StaticMediator.IsFrozen.Should().BeTrue();

        // Attempting to hijack the registered command handler MUST throw ELM015
        var fakeHandler = new FakeHijackCommandHandler();
        var act = () => StaticMediator.RegisterCommandHandler(fakeHandler);

        act.Should().Throw<InvalidOperationException>()
            .WithMessage("*ELM015*");

        // Verify the original handler is preserved and remains intact
        var result = await StaticMediator.SendCommand<AdvPingStructCommand, int>(new AdvPingStructCommand(10), CancellationToken.None);
        result.Should().Be(30, "Original handler must remain active; hijack attempt must have had 0 effect");

        StaticMediator.Reset();
    }

    [Fact]
    public async Task Adv_REM04_Freeze_BlocksQueryHandlerRegistration_DoesNotMutateExisting()
    {
        StaticMediator.Reset();
        StaticMediator.IsFrozen.Should().BeFalse();

        var originalHandler = new AdvPingStructQueryHandler();
        StaticMediator.RegisterQueryHandler(originalHandler);

        StaticMediator.Freeze();
        StaticMediator.IsFrozen.Should().BeTrue();

        // Attempting to hijack the query handler
        var fakeHandler = new FakeHijackQueryHandler();
        var act = () => StaticMediator.RegisterQueryHandler(fakeHandler);

        act.Should().Throw<InvalidOperationException>()
            .WithMessage("*ELM015*");

        // Original handler remains intact
        var result = await StaticMediator.SendQuery<AdvPingStructQuery, int>(new AdvPingStructQuery(10), CancellationToken.None);
        result.Should().Be(70, "Original query handler must remain active");

        StaticMediator.Reset();
    }

    [Fact]
    public async Task Adv_REM04_Freeze_BlocksNotificationHandlerRegistration_DoesNotMutateExisting()
    {
        StaticMediator.Reset();
        StaticMediator.IsFrozen.Should().BeFalse();

        var originalHandler = new AdvRecordingNotificationHandler();
        StaticMediator.RegisterNotificationHandler(originalHandler);

        StaticMediator.Freeze();
        StaticMediator.IsFrozen.Should().BeTrue();

        // Attempting to register an unauthorized notification handler
        var fakeHandler = new AdvRecordingNotificationHandler();
        var act = () => StaticMediator.RegisterNotificationHandler(fakeHandler);

        act.Should().Throw<InvalidOperationException>()
            .WithMessage("*ELM015*");

        // Publish notification and verify only original handler received it
        await StaticMediator.Publish(new AdvPingNotification("SecuredEvent"), CancellationToken.None);

        originalHandler.ReceivedTopics.Should().ContainSingle().Which.Should().Be("SecuredEvent");
        fakeHandler.ReceivedTopics.Should().BeEmpty("Unauthorized handler must never have been registered");

        StaticMediator.Reset();
    }

    [Fact]
    public void Adv_REM04_Freeze_NullHandler_StillThrowsELM015()
    {
        StaticMediator.Reset();
        StaticMediator.Freeze();

        // When frozen, ThrowIfFrozen should execute first, rejecting null handler with ELM015
        var actCmd = () => StaticMediator.RegisterCommandHandler<AdvPingStructCommand, int>(null!);
        actCmd.Should().Throw<InvalidOperationException>()
            .WithMessage("*ELM015*");

        var actQry = () => StaticMediator.RegisterQueryHandler<AdvPingStructQuery, int>(null!);
        actQry.Should().Throw<InvalidOperationException>()
            .WithMessage("*ELM015*");

        var actNotif = () => StaticMediator.RegisterNotificationHandler<AdvPingNotification>(null!);
        actNotif.Should().Throw<InvalidOperationException>()
            .WithMessage("*ELM015*");

        StaticMediator.Reset();
    }

    [Fact]
    public void Adv_REM04_Freeze_IsIdempotent()
    {
        StaticMediator.Reset();
        StaticMediator.Freeze();
        StaticMediator.IsFrozen.Should().BeTrue();

        // Call Freeze multiple times
        StaticMediator.Freeze();
        StaticMediator.Freeze();
        StaticMediator.IsFrozen.Should().BeTrue();

        StaticMediator.Reset();
        StaticMediator.IsFrozen.Should().BeFalse();
    }

    [Fact]
    public async Task Adv_REM04_Reset_ClearsAllHandlersAndUnfreezes()
    {
        StaticMediator.Reset();
        StaticMediator.RegisterCommandHandler(new AdvPingStructCommandHandler());
        StaticMediator.RegisterQueryHandler(new AdvPingStructQueryHandler());
        StaticMediator.RegisterNotificationHandler(new AdvRecordingNotificationHandler());
        StaticMediator.Freeze();
        StaticMediator.IsFrozen.Should().BeTrue();

        // Now reset
        StaticMediator.Reset();
        StaticMediator.IsFrozen.Should().BeFalse();

        // Dispatching previously registered commands must now throw InvalidOperationException
        var actCmd = async () => await StaticMediator.SendCommand<AdvPingStructCommand, int>(new AdvPingStructCommand(1), CancellationToken.None);
        await actCmd.Should().ThrowAsync<InvalidOperationException>();

        var actQry = async () => await StaticMediator.SendQuery<AdvPingStructQuery, int>(new AdvPingStructQuery(1), CancellationToken.None);
        await actQry.Should().ThrowAsync<InvalidOperationException>();

        // Re-registration must succeed after Reset
        var reRegCmd = () => StaticMediator.RegisterCommandHandler(new AdvPingStructCommandHandler());
        reRegCmd.Should().NotThrow();

        var reRegQry = () => StaticMediator.RegisterQueryHandler(new AdvPingStructQueryHandler());
        reRegQry.Should().NotThrow();

        var reResult = await StaticMediator.SendCommand<AdvPingStructCommand, int>(new AdvPingStructCommand(5), CancellationToken.None);
        reResult.Should().Be(15);

        StaticMediator.Reset();
    }

    // DIMENSION 3: Concurrency & Stress Harness (REM-02 & REM-04)

    [Fact]
    public void Adv_REM04_ConcurrentDispatchesWhileFrozen_HighThroughput()
    {
        StaticMediator.Reset();
        StaticMediator.RegisterCommandHandler(new AdvPingStructCommandHandler());
        StaticMediator.RegisterQueryHandler(new AdvPingStructQueryHandler());
        StaticMediator.Freeze();

        const int threadCount = 16;
        const int opsPerThread = 20_000;
        var exceptions = new ConcurrentBag<Exception>();

        Parallel.For(0, threadCount, _ =>
        {
            try
            {
                var cmd = new AdvPingStructCommand(3);
                var qry = new AdvPingStructQuery(4);

                for (int i = 0; i < opsPerThread; i++)
                {
                    var cRes = StaticMediator.SendCommand<AdvPingStructCommand, int>(cmd, CancellationToken.None).GetAwaiter().GetResult();
                    if (cRes != 9)
                    {
                        throw new InvalidOperationException($"Unexpected command response: {cRes}");
                    }

                    var qRes = StaticMediator.SendQuery<AdvPingStructQuery, int>(qry, CancellationToken.None).GetAwaiter().GetResult();
                    if (qRes != 28)
                    {
                        throw new InvalidOperationException($"Unexpected query response: {qRes}");
                    }
                }
            }
            catch (Exception ex)
            {
                exceptions.Add(ex);
            }
        });

        exceptions.Should().BeEmpty("Concurrent dispatches while frozen must be 100% thread-safe with 0 race conditions");
        StaticMediator.Reset();
    }

    [Fact]
    public async Task Adv_REM04_ConcurrentHijackingAttempts_AllBlockedUnderFreeze()
    {
        StaticMediator.Reset();
        StaticMediator.RegisterCommandHandler(new AdvPingStructCommandHandler());
        StaticMediator.Freeze();

        const int threadCount = 20;
        int blockedCount = 0;
        var otherExceptions = new ConcurrentBag<Exception>();

        Parallel.For(0, threadCount, _ =>
        {
            try
            {
                StaticMediator.RegisterCommandHandler(new FakeHijackCommandHandler());
            }
            catch (InvalidOperationException ex) when (ex.Message.Contains("ELM015"))
            {
                Interlocked.Increment(ref blockedCount);
            }
            catch (Exception ex)
            {
                otherExceptions.Add(ex);
            }
        });

        blockedCount.Should().Be(threadCount, "All concurrent registration attempts MUST be blocked with ELM015");
        otherExceptions.Should().BeEmpty();

        // Verify original handler was not corrupted or hijacked
        var res = await StaticMediator.SendCommand<AdvPingStructCommand, int>(new AdvPingStructCommand(2), CancellationToken.None);
        res.Should().Be(6);

        StaticMediator.Reset();
    }

    [Fact]
    public async Task Adv_REM04_ConcurrentFreezeAndDispatchRace()
    {
        StaticMediator.Reset();
        StaticMediator.RegisterCommandHandler(new AdvPingStructCommandHandler());

        var cts = new CancellationTokenSource(TimeSpan.FromSeconds(3));
        var exceptions = new ConcurrentBag<Exception>();
        long totalDispatches = 0;

        var dispatchTasks = Enumerable.Range(0, 8).Select(_ => Task.Run(() =>
        {
            var cmd = new AdvPingStructCommand(5);
            while (!cts.Token.IsCancellationRequested)
            {
                try
                {
                    var res = StaticMediator.SendCommand<AdvPingStructCommand, int>(cmd, CancellationToken.None).GetAwaiter().GetResult();
                    if (res != 15) throw new InvalidOperationException($"Invalid result: {res}");
                    Interlocked.Increment(ref totalDispatches);
                }
                catch (Exception ex)
                {
                    exceptions.Add(ex);
                }
            }
        })).ToArray();

        // Worker thread freezing mid-execution
        var freezeTask = Task.Run(async () =>
        {
            await Task.Delay(50);
            StaticMediator.Freeze();
            StaticMediator.IsFrozen.Should().BeTrue();
        });

        await Task.WhenAll([.. dispatchTasks, freezeTask]);

        exceptions.Should().BeEmpty("Concurrent dispatches during freeze transition must encounter 0 errors");
        totalDispatches.Should().BeGreaterThan(1_000);

        StaticMediator.Reset();
    }

    private sealed class FakeHijackCommandHandler : ICommandHandler<AdvPingStructCommand, int>
    {
        public ValueTask<int> Handle(AdvPingStructCommand command, CancellationToken cancellationToken)
        {
            return new ValueTask<int>(-999);
        }
    }

    private sealed class FakeHijackQueryHandler : IQueryHandler<AdvPingStructQuery, int>
    {
        public ValueTask<int> Handle(AdvPingStructQuery query, CancellationToken cancellationToken)
        {
            return new ValueTask<int>(-999);
        }
    }
}
