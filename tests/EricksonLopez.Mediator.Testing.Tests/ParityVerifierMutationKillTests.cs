// Copyright © Erickson Lopez. MIT License.
using System;
using System.Reflection;
using System.Reflection.Emit;
using System.Threading;
using System.Threading.Tasks;
using AwesomeAssertions;
using EricksonLopez.Mediator;
using EricksonLopez.Mediator.Testing;
using Microsoft.Extensions.DependencyInjection;
using Xunit;

namespace EricksonLopez.Mediator.Testing.Tests;

public sealed class ParityVerifierMutationKillTests
{
    public sealed class AlphaBehavior<TRequest, TResponse> : IPipelineBehavior<TRequest, TResponse>
    {
        public ValueTask<TResponse> Handle<TNext>(TRequest request, TNext next, CancellationToken cancellationToken)
            where TNext : struct, INext<TResponse> => next.InvokeAsync();
    }

    public sealed class BetaBehavior<TRequest, TResponse> : IPipelineBehavior<TRequest, TResponse>
    {
        public ValueTask<TResponse> Handle<TNext>(TRequest request, TNext next, CancellationToken cancellationToken)
            where TNext : struct, INext<TResponse> => next.InvokeAsync();
    }

    public sealed class GammaBehavior<TRequest, TResponse> : IPipelineBehavior<TRequest, TResponse>
    {
        public ValueTask<TResponse> Handle<TNext>(TRequest request, TNext next, CancellationToken cancellationToken)
            where TNext : struct, INext<TResponse> => next.InvokeAsync();
    }

    public sealed class DeltaBehavior<TRequest, TResponse> : IPipelineBehavior<TRequest, TResponse>
    {
        public ValueTask<TResponse> Handle<TNext>(TRequest request, TNext next, CancellationToken cancellationToken)
            where TNext : struct, INext<TResponse> => next.InvokeAsync();
    }

    private sealed class DummyCommand : ICommand<string>;

    private sealed class ClosedBehavior : IPipelineBehavior<DummyCommand, string>
    {
        public ValueTask<string> Handle<TNext>(DummyCommand request, TNext next, CancellationToken cancellationToken)
            where TNext : struct, INext<string> => next.InvokeAsync();
    }

    private sealed record SampleNotification(string Tag) : INotification;

    private static Assembly BuildDynamicAssemblyWithGlobalBehaviors(string name, params (Type BehaviorType, int Order)[] attributes)
    {
        var ctor = typeof(UseGlobalBehaviorAttribute).GetConstructor(new[] { typeof(Type), typeof(int) })!;
        var builders = new CustomAttributeBuilder[attributes.Length];
        for (int i = 0; i < attributes.Length; i++)
        {
            builders[i] = new CustomAttributeBuilder(ctor, new object[] { attributes[i].BehaviorType, attributes[i].Order });
        }

        return AssemblyBuilder.DefineDynamicAssembly(new AssemblyName(name), AssemblyBuilderAccess.Run, builders);
    }

    [Fact]
    public async Task FakeMediator_SetupNotificationSyncAndNullGuard_BehaveAsContracted()
    {
        var fake = new FakeMediator();
        Action nullAct = () => fake.SetupNotification<SampleNotification>((Action<SampleNotification>)null!);
        nullAct.Should().Throw<ArgumentNullException>().WithParameterName("handler");

        string? captured = null;
        fake.SetupNotification<SampleNotification>(n => captured = n.Tag);

        await fake.Publish(new SampleNotification("sync-ok"));
        captured.Should().Be("sync-ok");
    }

    [Fact]
    public async Task DelegateNext_DefaultUninitialized_ThrowsDescriptiveMessage()
    {
        DelegateNext defaultVoid = default;
        Func<Task> actVoid = async () => await defaultVoid.InvokeAsync();
        await actVoid.Should().ThrowAsync<InvalidOperationException>()
            .WithMessage("*DelegateNext was not initialized with a continuation delegate.*");

        DelegateNext<int> defaultTyped = default;
        Func<Task> actTyped = async () => await defaultTyped.InvokeAsync();
        await actTyped.Should().ThrowAsync<InvalidOperationException>()
            .WithMessage("*DelegateNext<TResponse> was not initialized with a continuation delegate.*");
    }

    [Fact]
    public void AssertParity_NullArguments_ThrowArgumentNullException()
    {
        var services = new ServiceCollection();
        Action nullAsm = () => MediatorPipelineParityVerifier.AssertParity(null!, services);
        nullAsm.Should().Throw<ArgumentNullException>().WithParameterName("applicationAssembly");

        Action nullServices = () => MediatorPipelineParityVerifier.AssertParity(typeof(ParityVerifierMutationKillTests).Assembly, null!);
        nullServices.Should().Throw<ArgumentNullException>().WithParameterName("services");
    }

    [Fact]
    public void AssertParity_DuplicateOrders_ThrowsFakeAssertionExceptionWithDetails()
    {
        var asm = BuildDynamicAssemblyWithGlobalBehaviors(
            "DupOrderAsm",
            (typeof(AlphaBehavior<,>), 7),
            (typeof(BetaBehavior<,>), 7));

        var services = new ServiceCollection();
        services.AddTransient(typeof(IPipelineBehavior<,>), typeof(AlphaBehavior<,>));
        services.AddTransient(typeof(IPipelineBehavior<,>), typeof(BetaBehavior<,>));

        Action act = () => MediatorPipelineParityVerifier.AssertParity(asm, services);
        var ex = act.Should().Throw<FakeAssertionException>().Which;
        ex.Message.Should().Contain("Duplicate [UseGlobalBehavior] Order values detected in 'DupOrderAsm': ");
        ex.Message.Should().Contain("Order 7: [AlphaBehavior`2, BetaBehavior`2]");
    }

    [Fact]
    public void AssertParity_MissingInDiAndMissingInAttributes_ThrowsSortedListsIgnoringClosedAndOtherServices()
    {
        var asm = BuildDynamicAssemblyWithGlobalBehaviors(
            "MismatchAsm",
            (typeof(BetaBehavior<,>), 1),
            (typeof(AlphaBehavior<,>), 2));

        var services = new ServiceCollection();
        services.AddTransient<IDisposable>(_ => null!);
        services.AddTransient<IPipelineBehavior<DummyCommand, string>, ClosedBehavior>();
        services.AddTransient(typeof(IPipelineBehavior<,>), typeof(DeltaBehavior<,>));
        services.AddTransient(typeof(IPipelineBehavior<,>), typeof(GammaBehavior<,>));

        Action act = () => MediatorPipelineParityVerifier.AssertParity(asm, services);
        var ex = act.Should().Throw<FakeAssertionException>().Which;

        ex.Message.Should().Contain("Mediator pipeline parity mismatch in 'MismatchAsm'.");
        ex.Message.Should().Contain(
            $"Registered in DI but missing [UseGlobalBehavior]: [{typeof(DeltaBehavior<,>).FullName}, {typeof(GammaBehavior<,>).FullName}]");
        ex.Message.Should().Contain(
            $"Declared in [UseGlobalBehavior] but missing in DI: [{typeof(AlphaBehavior<,>).FullName}, {typeof(BetaBehavior<,>).FullName}]");
    }

    [Fact]
    public void AssertParity_ExpectedOrderCheckClosedAndNonGenericNormalization_Enforced()
    {
        var asm = BuildDynamicAssemblyWithGlobalBehaviors(
            "OrderedAsm",
            (typeof(BetaBehavior<,>), 2),
            (typeof(AlphaBehavior<,>), 1));

        var services = new ServiceCollection();
        services.AddTransient(typeof(IPipelineBehavior<,>), typeof(AlphaBehavior<,>));
        services.AddTransient(typeof(IPipelineBehavior<,>), typeof(BetaBehavior<,>));

        // Exact order with closed generic in expected list should pass
        MediatorPipelineParityVerifier.AssertParity(
            asm,
            services,
            new[] { typeof(AlphaBehavior<DummyCommand, string>), typeof(BetaBehavior<,>) });

        // Non-generic type in expected list should NOT throw InvalidOperationException from GetGenericTypeDefinition
        Action nonGenericExpected = () => MediatorPipelineParityVerifier.AssertParity(
            asm,
            services,
            new[] { typeof(ClosedBehavior), typeof(BetaBehavior<,>) });
        nonGenericExpected.Should().Throw<FakeAssertionException>()
            .WithMessage("*Expected: [ClosedBehavior -> BetaBehavior`2]*Actual: [AlphaBehavior`2 -> BetaBehavior`2]*");

        // Wrong order should throw with Expected and Actual details
        Action wrongOrder = () => MediatorPipelineParityVerifier.AssertParity(
            asm,
            services,
            new[] { typeof(BetaBehavior<,>), typeof(AlphaBehavior<,>) });

        wrongOrder.Should().Throw<FakeAssertionException>()
            .WithMessage("*execution order mismatch*Expected: [BetaBehavior`2 -> AlphaBehavior`2]*Actual: [AlphaBehavior`2 -> BetaBehavior`2]*");
    }
}
