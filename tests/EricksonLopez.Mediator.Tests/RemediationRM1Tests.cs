// Copyright © Erickson Lopez. MIT License.
using System;
using System.Collections.Generic;
using System.Reflection;
using System.Threading;
using System.Threading.Tasks;
using AwesomeAssertions;
using EricksonLopez.Mediator;
using EricksonLopez.Mediator.Behaviors;
using Xunit;

namespace EricksonLopez.Mediator.Tests;

#region Test Fixtures for RM1

public readonly record struct Rm1StructCommand(int Value) : ICommand<int>;

public sealed class Rm1StructCommandHandler : ICommandHandler<Rm1StructCommand, int>
{
    public ValueTask<int> Handle(Rm1StructCommand command, CancellationToken cancellationToken)
    {
        return new ValueTask<int>(command.Value * 2);
    }
}

public readonly record struct Rm1StructQuery(int Value) : IQuery<int>;

public sealed class Rm1StructQueryHandler : IQueryHandler<Rm1StructQuery, int>
{
    public ValueTask<int> Handle(Rm1StructQuery query, CancellationToken cancellationToken)
    {
        return new ValueTask<int>(query.Value * 3);
    }
}

[PublishStrategy(PublishStrategy.SequentialAggregateExceptions)]
public sealed record Rm1AggNotification(string Message) : INotification;

public sealed class Rm1FailingHandler1 : INotificationHandler<Rm1AggNotification>
{
    public ValueTask Handle(Rm1AggNotification notification, CancellationToken cancellationToken)
        => throw new InvalidOperationException("Failure from handler 1");
}

public sealed class Rm1SuccessHandler2 : INotificationHandler<Rm1AggNotification>
{
    public bool WasExecuted { get; private set; }

    public ValueTask Handle(Rm1AggNotification notification, CancellationToken cancellationToken)
    {
        WasExecuted = true;
        return ValueTask.CompletedTask;
    }
}

public sealed class Rm1FailingHandler3 : INotificationHandler<Rm1AggNotification>
{
    public ValueTask Handle(Rm1AggNotification notification, CancellationToken cancellationToken)
        => throw new ArgumentException("Failure from handler 3");
}

public sealed record Rm1OrderedNotification(string Message) : INotification;

[NotificationOrder(10)]
public sealed class Rm1Order10Handler(List<int> executionLog) : INotificationHandler<Rm1OrderedNotification>
{
    public ValueTask Handle(Rm1OrderedNotification notification, CancellationToken cancellationToken)
    {
        executionLog.Add(10);
        return ValueTask.CompletedTask;
    }
}

[NotificationOrder(-5)]
public sealed class Rm1OrderMinus5Handler(List<int> executionLog) : INotificationHandler<Rm1OrderedNotification>
{
    public ValueTask Handle(Rm1OrderedNotification notification, CancellationToken cancellationToken)
    {
        executionLog.Add(-5);
        return ValueTask.CompletedTask;
    }
}

[NotificationOrder(0)]
public sealed class Rm1OrderZeroHandler(List<int> executionLog) : INotificationHandler<Rm1OrderedNotification>
{
    public ValueTask Handle(Rm1OrderedNotification notification, CancellationToken cancellationToken)
    {
        executionLog.Add(0);
        return ValueTask.CompletedTask;
    }
}

public sealed class Rm1DefaultOrderHandler(string name, List<string> executionLog) : INotificationHandler<Rm1OrderedNotification>
{
    public ValueTask Handle(Rm1OrderedNotification notification, CancellationToken cancellationToken)
    {
        executionLog.Add(name);
        return ValueTask.CompletedTask;
    }
}

public sealed record Rm1PingRequest(int Depth);
public sealed record Rm1PongRequest(int Depth);

#endregion

[Collection("StaticMediator")]
public class RemediationRM1Tests
{
    // REM-02: Zero-Allocation Struct Command & Query Dispatch

    [Fact]
    public async Task REM02_StaticMediator_SendCommand_Struct_AllocatesZeroBytes()
    {
        StaticMediator.Reset();
        StaticMediator.RegisterCommandHandler(new Rm1StructCommandHandler());

        var cmd = new Rm1StructCommand(21);

        // Warm up JIT and any static type initializers
        var warmup = await StaticMediator.SendCommand<Rm1StructCommand, int>(cmd, CancellationToken.None);
        warmup.Should().Be(42);

        GC.Collect();
        GC.WaitForPendingFinalizers();
        GC.Collect();

        const int iterations = 1000;
        int sum = 0;
        long before = GC.GetAllocatedBytesForCurrentThread();
        for (int i = 0; i < iterations; i++)
        {
            sum += await StaticMediator.SendCommand<Rm1StructCommand, int>(cmd, CancellationToken.None);
        }
        long after = GC.GetAllocatedBytesForCurrentThread();

        sum.Should().Be(42 * iterations);
        (after - before).Should().Be(0, "StaticMediator.SendCommand struct dispatch must allocate strictly 0 bytes on the heap");
        StaticMediator.Reset();
    }

    [Fact]
    public async Task REM02_StaticMediator_SendQuery_Struct_AllocatesZeroBytes()
    {
        StaticMediator.Reset();
        StaticMediator.RegisterQueryHandler(new Rm1StructQueryHandler());

        var qry = new Rm1StructQuery(10);

        // Warm up JIT
        var warmup = await StaticMediator.SendQuery<Rm1StructQuery, int>(qry, CancellationToken.None);
        warmup.Should().Be(30);

        GC.Collect();
        GC.WaitForPendingFinalizers();
        GC.Collect();

        const int iterations = 1000;
        int sum = 0;
        long before = GC.GetAllocatedBytesForCurrentThread();
        for (int i = 0; i < iterations; i++)
        {
            sum += await StaticMediator.SendQuery<Rm1StructQuery, int>(qry, CancellationToken.None);
        }
        long after = GC.GetAllocatedBytesForCurrentThread();

        sum.Should().Be(30 * iterations);
        (after - before).Should().Be(0, "StaticMediator.SendQuery struct dispatch must allocate strictly 0 bytes on the heap");
        StaticMediator.Reset();
    }

    // REM-04: StaticMediator Freeze & Immutability

    [Fact]
    public async Task REM04_StaticMediator_Freeze_PreventsSubsequentRegistrations()
    {
        StaticMediator.Reset();
        StaticMediator.IsFrozen.Should().BeFalse();

        StaticMediator.RegisterCommandHandler(new Rm1StructCommandHandler());
        StaticMediator.Freeze();
        StaticMediator.IsFrozen.Should().BeTrue();

        // Existing registered handler works normally when frozen
        var result = await StaticMediator.SendCommand<Rm1StructCommand, int>(new Rm1StructCommand(5), CancellationToken.None);
        result.Should().Be(10);

        // Subsequent registrations must throw InvalidOperationException with ELM015
        var actCmd = () => StaticMediator.RegisterCommandHandler(new Rm1StructCommandHandler());
        actCmd.Should().Throw<InvalidOperationException>()
            .WithMessage("*ELM015*");

        var actQry = () => StaticMediator.RegisterQueryHandler(new Rm1StructQueryHandler());
        actQry.Should().Throw<InvalidOperationException>()
            .WithMessage("*ELM015*");

        var actNotif = () => StaticMediator.RegisterNotificationHandler(new Rm1SuccessHandler2());
        actNotif.Should().Throw<InvalidOperationException>()
            .WithMessage("*ELM015*");

        // Reset resets IsFrozen to false
        StaticMediator.Reset();
        StaticMediator.IsFrozen.Should().BeFalse();
    }

    // REM-14: NotificationOrderAttribute & SequentialAggregateExceptions

    [Fact]
    public async Task REM14_StaticMediator_SequentialAggregateExceptions_ExecutesAllHandlersAndAggregates()
    {
        StaticMediator.Reset();
        var handler1 = new Rm1FailingHandler1();
        var handler2 = new Rm1SuccessHandler2();
        var handler3 = new Rm1FailingHandler3();

        StaticMediator.RegisterNotificationHandler(handler1);
        StaticMediator.RegisterNotificationHandler(handler2);
        StaticMediator.RegisterNotificationHandler(handler3);

        var notification = new Rm1AggNotification("TestEvent");

        var act = async () => await StaticMediator.Publish(notification, CancellationToken.None);

        var ex = await act.Should().ThrowAsync<NotificationHandlerAggregateException>();
        ex.Which.HandlerExceptions.Should().HaveCount(2);
        ex.Which.HandlerExceptions[0].Should().BeOfType<InvalidOperationException>();
        ex.Which.HandlerExceptions[1].Should().BeOfType<ArgumentException>();

        // Crucial: Handler 2 between Handler 1 and Handler 3 must have executed!
        handler2.WasExecuted.Should().BeTrue("handler 2 must not be abandoned when handler 1 fails under SequentialAggregateExceptions");
        StaticMediator.Reset();
    }

    [Fact]
    public async Task REM14_StaticMediator_NotificationOrder_SortsHandlersStably()
    {
        StaticMediator.Reset();
        var executionLog = new List<int>();

        // Register out of order: 10, -5, 0
        StaticMediator.RegisterNotificationHandler(new Rm1Order10Handler(executionLog));
        StaticMediator.RegisterNotificationHandler(new Rm1OrderMinus5Handler(executionLog));
        StaticMediator.RegisterNotificationHandler(new Rm1OrderZeroHandler(executionLog));

        await StaticMediator.Publish(new Rm1OrderedNotification("TestOrder"), CancellationToken.None);

        // Expected sorted execution order: -5, 0, 10
        executionLog.Should().Equal(-5, 0, 10);
        StaticMediator.Reset();
    }

    [Fact]
    public async Task REM14_StaticMediator_NotificationOrder_PreservesFIFOForEqualOrders()
    {
        StaticMediator.Reset();
        var executionLog = new List<string>();

        // Both default order 0
        StaticMediator.RegisterNotificationHandler(new Rm1DefaultOrderHandler("First", executionLog));
        StaticMediator.RegisterNotificationHandler(new Rm1DefaultOrderHandler("Second", executionLog));

        await StaticMediator.Publish(new Rm1OrderedNotification("TestFIFO"), CancellationToken.None);

        executionLog.Should().Equal("First", "Second");
        StaticMediator.Reset();
    }

    // REM-03: MaxRecursionDepthBehavior & MediatorRecursionContext

    [Fact]
    public async Task REM03_MaxRecursionDepthBehavior_ThrowsMediatorRecursionException_WhenDepthExceeded()
    {
        MediatorRecursionContext.Reset();
        const int maxDepth = 4;
        var behavior = new MaxRecursionDepthBehavior<Rm1PingRequest, int>(maxDepth);

        // Simulate recursive dispatch pipeline
        async ValueTask<int> SimulateNext(int currentHop)
        {
            var next = new MockNext(async () =>
            {
                if (currentHop < 10)
                {
                    return await behavior.Handle(new Rm1PingRequest(currentHop + 1), new MockNext(() => SimulateNext(currentHop + 1)), CancellationToken.None);
                }
                return currentHop;
            });

            return await behavior.Handle(new Rm1PingRequest(currentHop), next, CancellationToken.None);
        }

        var act = async () => await SimulateNext(1);

        var ex = await act.Should().ThrowAsync<MediatorRecursionException>();
        ex.Which.MaxDepth.Should().Be(maxDepth);
        ex.Which.CurrentDepth.Should().Be(maxDepth);
        ex.Which.RequestType.Should().Be(typeof(Rm1PingRequest));
        ex.Which.Message.Should().Contain("ELM014");

        // Confirms it derives from InvalidOperationException for backwards compatibility
        ex.Which.Should().BeAssignableTo<InvalidOperationException>();

        // Confirms context unwound cleanly
        MediatorRecursionContext.CurrentDepth.Should().Be(0);
    }

    [Fact]
    public async Task REM03_MaxRecursionDepthBehavior_CrossTypeRecursion_SharesRecursionDepth()
    {
        MediatorRecursionContext.Reset();
        const int maxDepth = 4;
        var behaviorPing = new MaxRecursionDepthBehavior<Rm1PingRequest, int>(maxDepth);
        var behaviorPong = new MaxRecursionDepthBehavior<Rm1PongRequest, int>(maxDepth);

        // Ping -> Pong -> Ping -> Pong recursion
        async ValueTask<int> DispatchPing(int hop)
        {
            return await behaviorPing.Handle(
                new Rm1PingRequest(hop),
                new MockNext(() => DispatchPong(hop + 1)),
                CancellationToken.None);
        }

        async ValueTask<int> DispatchPong(int hop)
        {
            return await behaviorPong.Handle(
                new Rm1PongRequest(hop),
                new MockNext(() => DispatchPing(hop + 1)),
                CancellationToken.None);
        }

        var act = async () => await DispatchPing(1);

        var ex = await act.Should().ThrowAsync<MediatorRecursionException>();
        ex.Which.MaxDepth.Should().Be(maxDepth);
        ex.Which.CurrentDepth.Should().Be(maxDepth);

        // Verify unwound
        MediatorRecursionContext.CurrentDepth.Should().Be(0);
    }

    // Helper struct implementing INext<int> for unit testing pipeline behavior
    private readonly struct MockNext(Func<ValueTask<int>> callback) : INext<int>
    {
        public ValueTask<int> InvokeAsync() => callback();
    }
}
