// Copyright © Erickson Lopez. MIT License.
using System.Collections.Generic;
using System.Collections.Immutable;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using AwesomeAssertions;
using EricksonLopez.Mediator.Generator.Analyzers;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Xunit;

namespace EricksonLopez.Mediator.Generator.Tests;

public class PipelineRegistrationParityAnalyzerTests
{
    [Fact]
    public void PipelineRegistrationParityAnalyzer_SupportedDiagnostics_ExposesELM014()
    {
        var analyzer = new PipelineRegistrationParityAnalyzer();
        PipelineRegistrationParityAnalyzer.DiagnosticId.Should().Be("ELM014");
        analyzer.SupportedDiagnostics.Should().ContainSingle(d => d.Id == "ELM014");
    }

    [Fact]
    public async Task PipelineRegistrationParityAnalyzer_MissingMediatorSymbols_EmitsNoDiagnostics()
    {
        var tree = CSharpSyntaxTree.ParseText("public class Empty { }");
        var compilation = CSharpCompilation.Create(
            "EmptyComp",
            new[] { tree },
            new[] { MetadataReference.CreateFromFile(typeof(object).Assembly.Location) },
            new CSharpCompilationOptions(OutputKind.DynamicallyLinkedLibrary));

        var diags = await RoslynTestHelper.RunAnalyzerAsync(compilation, new PipelineRegistrationParityAnalyzer());
        diags.Should().BeEmpty();
    }

    [Fact]
    public async Task PipelineRegistrationParityAnalyzer_WithoutUseGlobalBehaviorAttributes_EmitsNoDiagnostics()
    {
        string source = @"
using EricksonLopez.Mediator;
using System.Threading;
using System.Threading.Tasks;

namespace TestApp
{
    public class MissingBehavior<TReq, TRes> : IPipelineBehavior<TReq, TRes> where TReq : notnull
    {
        public ValueTask<TRes> Handle<TNext>(TReq request, TNext next, CancellationToken ct) where TNext : struct, INext<TRes>
            => next.Invoke(request, ct);
    }

    public static class ServiceSetup
    {
        public static void AddTransient(System.Type service, System.Type impl) { }
        public static void Configure() => AddTransient(typeof(IPipelineBehavior<,>), typeof(MissingBehavior<,>));
    }
}";
        var compilation = RoslynTestHelper.CreateCompilation(source, "NoGlobalAttrComp");
        var diags = await RoslynTestHelper.RunAnalyzerAsync(compilation, new PipelineRegistrationParityAnalyzer());
        diags.Where(d => d.Id == "ELM014").Should().BeEmpty();
    }

    [Theory]
    [InlineData("AddTransient")]
    [InlineData("AddScoped")]
    [InlineData("AddSingleton")]
    [InlineData("TryAddTransient")]
    [InlineData("TryAddScoped")]
    [InlineData("TryAddSingleton")]
    public async Task PipelineRegistrationParityAnalyzer_DirectDiRegistrationsWithoutUseGlobalBehavior_EmitsELM014(string methodName)
    {
        string source = $@"
using System;
using System.Threading;
using System.Threading.Tasks;
using EricksonLopez.Mediator;

[assembly: UseGlobalBehavior(typeof(TestApp.RegisteredBehavior<,>), 1)]

namespace TestApp
{{
    public class RegisteredBehavior<TReq, TRes> : IPipelineBehavior<TReq, TRes> where TReq : notnull
    {{
        public ValueTask<TRes> Handle<TNext>(TReq request, TNext next, CancellationToken ct) where TNext : struct, INext<TRes>
            => next.Invoke(request, ct);
    }}

    public class UnlistedBehavior<TReq, TRes> : IPipelineBehavior<TReq, TRes> where TReq : notnull
    {{
        public ValueTask<TRes> Handle<TNext>(TReq request, TNext next, CancellationToken ct) where TNext : struct, INext<TRes>
            => next.Invoke(request, ct);
    }}

    public interface IOtherService {{ }}
    public class OtherImpl : IOtherService {{ }}
    public class NonGenericBehavior {{ }}

    public class Registry
    {{
        public Registry {methodName}(Type service, Type impl) => this;
        public Registry {methodName}(Type service) => this;
        public Registry Unrelated(Type service, Type impl) => this;

        public void Configure()
        {{
            this.{methodName}(typeof(IPipelineBehavior<,>), typeof(UnlistedBehavior<,>));
            this.{methodName}(typeof(IPipelineBehavior<,>), typeof(RegisteredBehavior<,>));
            this.{methodName}(typeof(IOtherService), typeof(OtherImpl));
            this.{methodName}(typeof(IPipelineBehavior<,>), typeof(NonGenericBehavior));
            this.{methodName}(typeof(IPipelineBehavior<,>));
            this.Unrelated(typeof(IPipelineBehavior<,>), typeof(UnlistedBehavior<,>));
            {methodName}(typeof(IPipelineBehavior<,>), typeof(UnlistedBehavior<,>));
        }}
    }}
}}";
        var compilation = RoslynTestHelper.CreateCompilation(source, $"Direct_{methodName}");
        var diags = await RoslynTestHelper.RunAnalyzerAsync(compilation, new PipelineRegistrationParityAnalyzer());
        diags.Should().NotContain(d => d.Id == "AD0001");
        var elm014 = diags.Where(d => d.Id == "ELM014").ToArray();
        elm014.Should().HaveCount(2);
        elm014.Should().OnlyContain(d => d.GetMessage().Contains("UnlistedBehavior<,>"));
    }

    [Fact]
    public async Task PipelineRegistrationParityAnalyzer_TryAddEnumerable_EmitsELM014OnlyWhenMissing()
    {
        string source = @"
using System;
using System.Threading;
using System.Threading.Tasks;
using EricksonLopez.Mediator;

[assembly: UseGlobalBehavior(typeof(TestApp.RegisteredBehavior<,>), 1)]

namespace TestApp
{
    public class RegisteredBehavior<TReq, TRes> : IPipelineBehavior<TReq, TRes> where TReq : notnull
    {
        public ValueTask<TRes> Handle<TNext>(TReq request, TNext next, CancellationToken ct) where TNext : struct, INext<TRes>
            => next.Invoke(request, ct);
    }

    public class MissingEnumBehavior<TReq, TRes> : IPipelineBehavior<TReq, TRes> where TReq : notnull
    {
        public ValueTask<TRes> Handle<TNext>(TReq request, TNext next, CancellationToken ct) where TNext : struct, INext<TRes>
            => next.Invoke(request, ct);
    }

    public class TwoArgIgnoredEnumBehavior<TReq, TRes> : IPipelineBehavior<TReq, TRes> where TReq : notnull
    {
        public ValueTask<TRes> Handle<TNext>(TReq request, TNext next, CancellationToken ct) where TNext : struct, INext<TRes>
            => next.Invoke(request, ct);
    }

    public static class ServiceDescriptor
    {
        public static object Transient(Type service, Type impl) => new object();
        public static object Single(Type service) => new object();
    }

    public static class Registry
    {
        public static void TryAddEnumerable(object descriptor) { }
        public static void TryAddEnumerable(object a, object b) { }

        public static void Configure()
        {
            TryAddEnumerable(ServiceDescriptor.Transient(typeof(IPipelineBehavior<,>), typeof(MissingEnumBehavior<,>)));
            TryAddEnumerable(ServiceDescriptor.Transient(typeof(IPipelineBehavior<,>), typeof(RegisteredBehavior<,>)));
            TryAddEnumerable(ServiceDescriptor.Single(typeof(IPipelineBehavior<,>)));
            TryAddEnumerable(ServiceDescriptor.Transient(typeof(IPipelineBehavior<,>), typeof(TwoArgIgnoredEnumBehavior<,>)), new object());
        }
    }
}";
        var compilation = RoslynTestHelper.CreateCompilation(source, "TryAddEnumComp");
        var diags = await RoslynTestHelper.RunAnalyzerAsync(compilation, new PipelineRegistrationParityAnalyzer());
        var elm014 = diags.Where(d => d.Id == "ELM014").ToArray();
        elm014.Should().ContainSingle();
        elm014[0].GetMessage().Should().Contain("MissingEnumBehavior<,>");
    }

    [Theory]
    [InlineData("AddMediatorFluentValidation", "ValidationPipelineBehavior")]
    [InlineData("AddMediatorCaching", "CachingPipelineBehavior")]
    [InlineData("AddMediatorCacheInvalidation", "CacheInvalidationPipelineBehavior")]
    [InlineData("AddMediatorOpenTelemetry", "OpenTelemetryBehavior")]
    [InlineData("AddMediatorRateLimiting", "RateLimitingBehavior")]
    public async Task PipelineRegistrationParityAnalyzer_HelperExtensionMethods_DetectMissingAndDeclaredBehaviors(
        string helperMethod,
        string behaviorName)
    {
        string stubs = @"
using System.Threading;
using System.Threading.Tasks;
using EricksonLopez.Mediator;

namespace EricksonLopez.Mediator.FluentValidation
{
    public class ValidationPipelineBehavior<TReq, TRes> : IPipelineBehavior<TReq, TRes> where TReq : notnull
    {
        public ValueTask<TRes> Handle<TNext>(TReq r, TNext n, CancellationToken ct) where TNext : struct, INext<TRes> => n.Invoke(r, ct);
    }
}
namespace EricksonLopez.Mediator.Caching
{
    public class CachingPipelineBehavior<TReq, TRes> : IPipelineBehavior<TReq, TRes> where TReq : notnull
    {
        public ValueTask<TRes> Handle<TNext>(TReq r, TNext n, CancellationToken ct) where TNext : struct, INext<TRes> => n.Invoke(r, ct);
    }
    public class CacheInvalidationPipelineBehavior<TReq, TRes> : IPipelineBehavior<TReq, TRes> where TReq : notnull
    {
        public ValueTask<TRes> Handle<TNext>(TReq r, TNext n, CancellationToken ct) where TNext : struct, INext<TRes> => n.Invoke(r, ct);
    }
}
namespace EricksonLopez.Mediator.OpenTelemetry
{
    public class OpenTelemetryBehavior<TReq, TRes> : IPipelineBehavior<TReq, TRes> where TReq : notnull
    {
        public ValueTask<TRes> Handle<TNext>(TReq r, TNext n, CancellationToken ct) where TNext : struct, INext<TRes> => n.Invoke(r, ct);
    }
}
namespace EricksonLopez.Mediator.RateLimiting
{
    public class RateLimitingBehavior<TReq, TRes> : IPipelineBehavior<TReq, TRes> where TReq : notnull
    {
        public ValueTask<TRes> Handle<TNext>(TReq r, TNext n, CancellationToken ct) where TNext : struct, INext<TRes> => n.Invoke(r, ct);
    }
}
namespace TestApp
{
    public class OtherGlobalBehavior<TReq, TRes> : IPipelineBehavior<TReq, TRes> where TReq : notnull
    {
        public ValueTask<TRes> Handle<TNext>(TReq r, TNext n, CancellationToken ct) where TNext : struct, INext<TRes> => n.Invoke(r, ct);
    }
    public static class Helpers
    {
        public static void AddMediatorFluentValidation() { }
        public static void AddMediatorCaching() { }
        public static void AddMediatorCacheInvalidation() { }
        public static void AddMediatorOpenTelemetry() { }
        public static void AddMediatorRateLimiting() { }
        public static void Configure() => " + helperMethod + @"();
    }
}";

        string missingAttrSource = "[assembly: EricksonLopez.Mediator.UseGlobalBehavior(typeof(TestApp.OtherGlobalBehavior<,>), 0)]\n" + stubs;
        var missingComp = RoslynTestHelper.CreateCompilation(missingAttrSource, $"HelperMissing_{helperMethod}");
        var missingDiags = await RoslynTestHelper.RunAnalyzerAsync(missingComp, new PipelineRegistrationParityAnalyzer());
        var elm = missingDiags.Where(d => d.Id == "ELM014").ToArray();
        elm.Should().ContainSingle();
        elm[0].GetMessage().Should().Contain($"{behaviorName}<,>");

        string declaredAttrSource = $@"
[assembly: EricksonLopez.Mediator.UseGlobalBehavior(typeof(EricksonLopez.Mediator.FluentValidation.ValidationPipelineBehavior<,>), 0)]
[assembly: EricksonLopez.Mediator.UseGlobalBehavior(typeof(EricksonLopez.Mediator.Caching.CachingPipelineBehavior<,>), 1)]
[assembly: EricksonLopez.Mediator.UseGlobalBehavior(typeof(EricksonLopez.Mediator.Caching.CacheInvalidationPipelineBehavior<,>), 2)]
[assembly: EricksonLopez.Mediator.UseGlobalBehavior(typeof(EricksonLopez.Mediator.OpenTelemetry.OpenTelemetryBehavior<,>), 3)]
[assembly: EricksonLopez.Mediator.UseGlobalBehavior(typeof(EricksonLopez.Mediator.RateLimiting.RateLimitingBehavior<,>), 4)]
" + stubs;
        var declaredComp = RoslynTestHelper.CreateCompilation(declaredAttrSource, $"HelperDeclared_{helperMethod}");
        var declaredDiags = await RoslynTestHelper.RunAnalyzerAsync(declaredComp, new PipelineRegistrationParityAnalyzer());
        declaredDiags.Where(d => d.Id == "ELM014").Should().BeEmpty();
    }

    [Fact]
    public async Task PipelineRegistrationParityAnalyzer_GeneratedCodeAndInvalidUseGlobalAttr_SkipsCleanly()
    {
        string attrSource = @"
using System;
using System.Threading;
using System.Threading.Tasks;
using EricksonLopez.Mediator;

[assembly: UseGlobalBehavior(typeof(TestApp.ValidGlobal<,>), 1)]

namespace TestApp
{
    public class ValidGlobal<TReq, TRes> : IPipelineBehavior<TReq, TRes> where TReq : notnull
    {
        public ValueTask<TRes> Handle<TNext>(TReq r, TNext n, CancellationToken ct) where TNext : struct, INext<TRes> => n.Invoke(r, ct);
    }
    public class MissingGen<TReq, TRes> : IPipelineBehavior<TReq, TRes> where TReq : notnull
    {
        public ValueTask<TRes> Handle<TNext>(TReq r, TNext n, CancellationToken ct) where TNext : struct, INext<TRes> => n.Invoke(r, ct);
    }
}";
        string generatedSource = @"
using System;
using EricksonLopez.Mediator;
namespace TestApp
{
    public static class GeneratedDi
    {
        public static void AddTransient(Type s, Type i) { }
        public static void Wire() => AddTransient(typeof(IPipelineBehavior<,>), typeof(MissingGen<,>));
    }
}";
        var baseComp = RoslynTestHelper.CreateCompilation(attrSource, "GeneratedSkipComp");
        var genTree = CSharpSyntaxTree.ParseText(generatedSource, path: "GeneratedWire.g.cs");
        var fullComp = baseComp.AddSyntaxTrees(genTree);

        var diags = await RoslynTestHelper.RunAnalyzerAsync(fullComp, new PipelineRegistrationParityAnalyzer());
        diags.Where(d => d.Id == "ELM014").Should().BeEmpty();
    }

    [Fact]
    public async Task ImmutabilityAnalyzer_GeneratedCodeInterfacesEnumsAndReadonlyMutableCollections_BehaveAsContracted()
    {
        string source = @"
using System.Collections.Generic;
using EricksonLopez.Mediator;

namespace TestApp
{
    public interface IMutableInterfaceCommand : ICommand<int>
    {
        int MutableProp { get; set; }
    }

    public enum StatusCommand { Pending }

    public class ReadonlyMutableFieldCommand : ICommand<int>
    {
        public readonly List<int> PublicItems = new();
        internal readonly int[] InternalScores = new int[1];
        protected readonly Queue<string> ProtectedQueue = new();
        protected internal readonly Stack<int> ProtectedInternalStack = new();
        private readonly List<int> PrivateAllowed = new();
        public IReadOnlyList<int> ImmutableItems => PublicItems;
    }
}";
        string generatedSource = @"
using EricksonLopez.Mediator;
namespace TestApp
{
    public class GeneratedMutableCommand : ICommand<int>
    {
        public int BadSetter { get; set; }
    }
}";
        var baseComp = RoslynTestHelper.CreateCompilation(source, "ImmutabilityEdgeComp");
        var genTree = CSharpSyntaxTree.ParseText(generatedSource, path: "GeneratedCommand.g.cs");
        var fullComp = baseComp.AddSyntaxTrees(genTree);

        var diags = await RoslynTestHelper.RunAnalyzerAsync(fullComp, new ImmutabilityAnalyzer());
        var elm013 = diags.Where(d => d.Id == "ELM013").ToArray();
        elm013.Should().HaveCount(4);
        elm013.Should().Contain(d => d.GetMessage().Contains("PublicItems"));
        elm013.Should().Contain(d => d.GetMessage().Contains("InternalScores"));
        elm013.Should().Contain(d => d.GetMessage().Contains("ProtectedQueue"));
        elm013.Should().Contain(d => d.GetMessage().Contains("ProtectedInternalStack"));
        elm013.Should().NotContain(d => d.GetMessage().Contains("PrivateAllowed"));
        elm013.Should().NotContain(d => d.GetMessage().Contains("BadSetter"));
        elm013.Should().NotContain(d => d.GetMessage().Contains("IMutableInterfaceCommand"));
    }
}
