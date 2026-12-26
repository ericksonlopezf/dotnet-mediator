// Copyright © Erickson Lopez. MIT License.
using System;
using System.Threading;
using System.Threading.Tasks;
using AwesomeAssertions;
using EricksonLopez.Mediator;
using Xunit;

namespace EricksonLopez.Mediator.Tests;

[Collection("StaticMediator")]
public class StructBoxingMitigationTests : IDisposable
{
    public readonly record struct PingStructCommand(int Value) : ICommand<int>;
    public readonly record struct PingStructQuery(int Value) : IQuery<int>;

    public class PingStructCommandHandler : ICommandHandler<PingStructCommand, int>
    {
        public ValueTask<int> Handle(PingStructCommand command, CancellationToken cancellationToken)
        {
            return new ValueTask<int>(command.Value * 2);
        }
    }

    public class PingStructQueryHandler : IQueryHandler<PingStructQuery, int>
    {
        public ValueTask<int> Handle(PingStructQuery query, CancellationToken cancellationToken)
        {
            return new ValueTask<int>(query.Value * 3);
        }
    }

    public StructBoxingMitigationTests()
    {
        StaticMediator.Reset();
    }

    public void Dispose()
    {
        StaticMediator.Reset();
        GC.SuppressFinalize(this);
    }

    [Fact]
    public async Task StructCommand_Dispatch_AllocatesZeroBytesOnHeap()
    {
        var structHandler = new PingStructCommandHandler();
        StaticMediator.RegisterCommandHandler(structHandler);

        var structCmd = new PingStructCommand(42);

        // Warmup JIT & cache
        for (int i = 0; i < 50; i++)
        {
            _ = await StaticMediator.SendCommand<PingStructCommand, int>(structCmd);
        }

        GC.Collect();
        GC.WaitForPendingFinalizers();
        GC.Collect();

        const int iterations = 1000;
        int sum = 0;
        long allocBefore = GC.GetAllocatedBytesForCurrentThread();
        for (int i = 0; i < iterations; i++)
        {
            sum += await StaticMediator.SendCommand<PingStructCommand, int>(structCmd);
        }
        long allocAfter = GC.GetAllocatedBytesForCurrentThread();

        long totalAlloc = allocAfter - allocBefore;
        sum.Should().Be(84 * iterations);
        totalAlloc.Should().Be(0, "REM-02 ensures static struct command dispatch executes with strictly 0 B heap allocation.");
    }

    [Fact]
    public async Task StructQuery_Dispatch_AllocatesZeroBytesOnHeap()
    {
        var queryHandler = new PingStructQueryHandler();
        StaticMediator.RegisterQueryHandler(queryHandler);

        var structQry = new PingStructQuery(10);

        // Warmup JIT & cache
        for (int i = 0; i < 50; i++)
        {
            _ = await StaticMediator.SendQuery<PingStructQuery, int>(structQry);
        }

        GC.Collect();
        GC.WaitForPendingFinalizers();
        GC.Collect();

        const int iterations = 1000;
        int sum = 0;
        long allocBefore = GC.GetAllocatedBytesForCurrentThread();
        for (int i = 0; i < iterations; i++)
        {
            sum += await StaticMediator.SendQuery<PingStructQuery, int>(structQry);
        }
        long allocAfter = GC.GetAllocatedBytesForCurrentThread();

        long totalAlloc = allocAfter - allocBefore;
        sum.Should().Be(30 * iterations);
        totalAlloc.Should().Be(0, "REM-02 ensures static struct query dispatch executes with strictly 0 B heap allocation.");
    }
}
