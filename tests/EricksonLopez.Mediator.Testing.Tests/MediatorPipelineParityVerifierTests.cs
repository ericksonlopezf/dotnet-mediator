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

public sealed class MediatorPipelineParityVerifierTests
{
    public sealed class FirstTestBehavior<TRequest, TResponse> : IPipelineBehavior<TRequest, TResponse>
    {
        public ValueTask<TResponse> Handle<TNext>(TRequest request, TNext next, CancellationToken cancellationToken)
            where TNext : struct, INext<TResponse>
            => next.InvokeAsync();
    }

    public sealed class SecondTestBehavior<TRequest, TResponse> : IPipelineBehavior<TRequest, TResponse>
    {
        public ValueTask<TResponse> Handle<TNext>(TRequest request, TNext next, CancellationToken cancellationToken)
            where TNext : struct, INext<TResponse>
            => next.InvokeAsync();
    }

    private static Assembly BuildDynamicAssemblyWithGlobalBehaviors(params (Type BehaviorType, int Order)[] behaviors)
    {
        var asmName = new AssemblyName($"DynamicMediatorParityTest_{Guid.NewGuid():N}");
        AssemblyBuilder builder = AssemblyBuilder.DefineDynamicAssembly(asmName, AssemblyBuilderAccess.Run);
        ConstructorInfo ctor = typeof(UseGlobalBehaviorAttribute).GetConstructor([typeof(Type), typeof(int)])!;

        foreach (var (behaviorType, order) in behaviors)
        {
            builder.SetCustomAttribute(new CustomAttributeBuilder(ctor, [behaviorType, order]));
        }

        return builder;
    }

    [Fact]
    public void AssertParity_SucceedsWhenDiRegistrationsAndOrderedGlobalAttributesMatch()
    {
        Assembly asm = BuildDynamicAssemblyWithGlobalBehaviors(
            (typeof(FirstTestBehavior<,>), 1),
            (typeof(SecondTestBehavior<,>), 2));

        var services = new ServiceCollection();
        services.AddTransient(typeof(IPipelineBehavior<,>), typeof(FirstTestBehavior<,>));
        services.AddTransient(typeof(IPipelineBehavior<,>), typeof(SecondTestBehavior<,>));

        MediatorPipelineParityVerifier.AssertParity(
            asm,
            services,
            [typeof(FirstTestBehavior<,>), typeof(SecondTestBehavior<,>)]);
    }

    [Fact]
    public void AssertParity_ThrowsWhenBehaviorRegisteredInDiIsMissingGlobalAttribute()
    {
        Assembly asm = BuildDynamicAssemblyWithGlobalBehaviors(
            (typeof(FirstTestBehavior<,>), 1));

        var services = new ServiceCollection();
        services.AddTransient(typeof(IPipelineBehavior<,>), typeof(FirstTestBehavior<,>));
        services.AddTransient(typeof(IPipelineBehavior<,>), typeof(SecondTestBehavior<,>));

        Action act = () => MediatorPipelineParityVerifier.AssertParity(asm, services);
        act.Should().Throw<FakeAssertionException>()
            .WithMessage("*SecondTestBehavior*");
    }
}
