// Copyright © Erickson Lopez. MIT License.
using System;
using System.Reflection;
using System.Threading;
using System.Threading.Tasks;
using AwesomeAssertions;
using EricksonLopez.Mediator.Tests.Common;
using Microsoft.Extensions.DependencyInjection;
using Xunit;

namespace EricksonLopez.Mediator.Tests;

[CollectionDefinition("StaticMediator", DisableParallelization = true)]
public sealed class StaticMediatorCollectionDefinition;

[PublishStrategy(PublishStrategy.Parallel)]
public sealed record ForensicParallelNotif(bool FailAll) : INotification;

public sealed class ForensicParallelH1 : INotificationHandler<ForensicParallelNotif>
{
    public async ValueTask Handle(ForensicParallelNotif notification, CancellationToken cancellationToken = default)
    {
        await Task.Delay(15, cancellationToken);
        if (notification.FailAll) throw new InvalidOperationException("PAR_ERR_1");
    }
}

public sealed class ForensicParallelH2 : INotificationHandler<ForensicParallelNotif>
{
    public async ValueTask Handle(ForensicParallelNotif notification, CancellationToken cancellationToken = default)
    {
        await Task.Delay(15, cancellationToken);
        if (notification.FailAll) throw new InvalidOperationException("PAR_ERR_2");
    }
}

public readonly record struct ZeroAllocDiStructCmd(int Value) : ICommand<int>;

[ServiceLifetime(HandlerLifetime.Singleton)]
public sealed class ZeroAllocDiStructHandler : ICommandHandler<ZeroAllocDiStructCmd, int>
{
    public ValueTask<int> Handle(ZeroAllocDiStructCmd command, CancellationToken cancellationToken = default) =>
        new(command.Value + 1);
}

[Collection("StaticMediator")]
public sealed class ForensicAuditRemediationTests : IDisposable
{
    public ForensicAuditRemediationTests() => StaticMediator.Reset();

    public void Dispose() => StaticMediator.Reset();

    [Fact]
    public async Task StaticMediator_PublishWithParallelStrategy_AggregatesAllHandlerExceptionsLikeGeneratedMediator()
    {
        StaticMediator.RegisterNotificationHandler<ForensicParallelNotif>(new ForensicParallelH1());
        StaticMediator.RegisterNotificationHandler<ForensicParallelNotif>(new ForensicParallelH2());

        Func<Task> act = async () => await StaticMediator.Publish(new ForensicParallelNotif(FailAll: true));

        var ex = await act.Should().ThrowAsync<NotificationHandlerAggregateException>();
        ex.Which.HandlerExceptions.Should().HaveCount(2);
    }

    [Fact]
    public async Task StaticMediator_FreezeUnderConcurrentRegistration_PreventsAnyPostFreezeMutation()
    {
        int postFreezeMutations = 0;

        for (int trial = 0; trial < 25; trial++)
        {
            StaticMediator.Reset();
            using var barrier = new Barrier(5);
            var writers = new Task[4];
            for (int w = 0; w < 4; w++)
            {
                writers[w] = Task.Run(() =>
                {
                    barrier.SignalAndWait();
                    for (int k = 0; k < 40; k++)
                    {
                        try
                        {
                            StaticMediator.RegisterNotificationHandler<ForensicParallelNotif>(new ForensicParallelH1());
                        }
                        catch (InvalidOperationException)
                        {
                            // Expected after Freeze()
                        }
                    }
                });
            }

            barrier.SignalAndWait();
            Thread.SpinWait(150);
            StaticMediator.Freeze();
            int countAtFreezeReturn = GetRegisteredParallelHandlerCount();
            await Task.WhenAll(writers);
            int countAfterWritersSettle = GetRegisteredParallelHandlerCount();

            if (countAfterWritersSettle != countAtFreezeReturn)
            {
                postFreezeMutations++;
            }
        }

        postFreezeMutations.Should().Be(0);
    }

    [Fact]
    public void GeneratedMediator_SendCommandStructWithSingletonHandler_AllocatesZeroBytesViaContractExtension()
    {
        var services = new ServiceCollection();
        services.AddEricksonLopezMediator();
        using var sp = services.BuildServiceProvider(new ServiceProviderOptions { ValidateScopes = true });
        using var scope = sp.CreateScope();
        var sender = scope.ServiceProvider.GetRequiredService<ISender>();

        MediatorContractExtensions.AssertZeroAllocations(() =>
        {
            int val = sender.SendCommand<ZeroAllocDiStructCmd, int>(new ZeroAllocDiStructCmd(41)).GetAwaiter().GetResult();
            if (val != 42) throw new InvalidOperationException("Unexpected dispatch result.");
        });
    }

    private static int GetRegisteredParallelHandlerCount()
    {
        FieldInfo? field = typeof(StaticMediator).GetField("NotificationHandlers", BindingFlags.NonPublic | BindingFlags.Static);
        if (field?.GetValue(null) is System.Collections.IDictionary dict && dict.Contains(typeof(ForensicParallelNotif)))
        {
            return ((object[])dict[typeof(ForensicParallelNotif)]!).Length;
        }
        return 0;
    }
}
