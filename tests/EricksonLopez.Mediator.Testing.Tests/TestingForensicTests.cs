// Copyright © Erickson Lopez. MIT License.
using System;
using System.Threading;
using System.Threading.Tasks;
using AwesomeAssertions;
using Xunit;

namespace EricksonLopez.Mediator.Testing.Tests;

public sealed class TestingForensicTests
{
    private sealed record SampleCmd(int Id) : ICommand<int>;
    private sealed record SampleQuery(int Id) : IQuery<int>;
    private sealed record SampleNotif(int Id) : INotification;
    private sealed record SampleStream(int Id) : IStreamRequest<int>;

    [Fact]
    public void FakeMediator_SetupAndPredicateMethods_WhenGivenNullDelegate_ThrowArgumentNullExceptionImmediately()
    {
        var fake = new FakeMediator();

        Action setupCmdSync = () => fake.SetupCommand<SampleCmd, int>((Func<SampleCmd, int>)null!);
        Action setupCmdAsync = () => fake.SetupCommand<SampleCmd, int>((Func<SampleCmd, CancellationToken, ValueTask<int>>)null!);
        Action setupQuerySync = () => fake.SetupQuery<SampleQuery, int>((Func<SampleQuery, int>)null!);
        Action setupQueryAsync = () => fake.SetupQuery<SampleQuery, int>((Func<SampleQuery, CancellationToken, ValueTask<int>>)null!);
        Action setupNotif = () => fake.SetupNotification<SampleNotif>((Func<SampleNotif, CancellationToken, ValueTask>)null!);
        Action setupStream = () => fake.SetupStream<SampleStream, int>(null!);
        Action shouldPred = () => fake.ShouldHaveReceived<SampleCmd>(null!);

        setupCmdSync.Should().Throw<ArgumentNullException>();
        setupCmdAsync.Should().Throw<ArgumentNullException>();
        setupQuerySync.Should().Throw<ArgumentNullException>();
        setupQueryAsync.Should().Throw<ArgumentNullException>();
        setupNotif.Should().Throw<ArgumentNullException>();
        setupStream.Should().Throw<ArgumentNullException>();
        shouldPred.Should().Throw<ArgumentNullException>();
    }

    [Fact]
    public async Task DefaultDelegateNextStructs_WhenInvokedUninitialized_ThrowInvalidOperationExceptionInsteadOfNullReference()
    {
        DelegateNext voidDefault = default;
        DelegateNext<int> typedDefault = default;

        Func<Task> actVoid = async () => await voidDefault.InvokeAsync();
        Func<Task> actTyped = async () => await typedDefault.InvokeAsync();

        await actVoid.Should().ThrowAsync<InvalidOperationException>();
        await actTyped.Should().ThrowAsync<InvalidOperationException>();
    }
}
