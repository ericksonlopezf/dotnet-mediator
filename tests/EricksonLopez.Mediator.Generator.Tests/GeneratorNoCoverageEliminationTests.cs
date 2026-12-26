// Copyright © Erickson Lopez. MIT License.
using System;
using System.Collections.Immutable;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Runtime.Loader;
using System.Text;
using System.Threading;
using System.Threading.Tasks;
using AwesomeAssertions;
using EricksonLopez.Mediator.Generator.Analyzers;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.Extensions.DependencyInjection;
using Xunit;

namespace EricksonLopez.Mediator.Generator.Tests;

public class GeneratorNoCoverageEliminationTests
{
    [Fact]
    public async Task DispatcherGenerator_ChunkedCommandAndQueryDispatchOver500Handlers_ExecutesChunksAndMissingThrowsELM001()
    {
        var sb = new StringBuilder();
        sb.AppendLine("using System;");
        sb.AppendLine("using System.Threading;");
        sb.AppendLine("using System.Threading.Tasks;");
        sb.AppendLine("using EricksonLopez.Mediator;");
        sb.AppendLine("namespace ChunkScaleTest {");
        sb.AppendLine("public sealed record UnhandledCmd : ICommand<int>;");
        sb.AppendLine("public sealed record UnhandledQry : IQuery<int>;");
        for (int i = 0; i < 502; i++)
        {
            sb.AppendLine($"public sealed record Cmd{i}(int V) : ICommand<int>;");
            sb.AppendLine($"public sealed class Cmd{i}Handler : ICommandHandler<Cmd{i}, int> {{ public ValueTask<int> Handle(Cmd{i} c, CancellationToken ct) => ValueTask.FromResult(c.V + {i}); }}");
            sb.AppendLine($"public sealed record Qry{i}(int V) : IQuery<int>;");
            sb.AppendLine($"public sealed class Qry{i}Handler : IQueryHandler<Qry{i}, int> {{ public ValueTask<int> Handle(Qry{i} q, CancellationToken ct) => ValueTask.FromResult(q.V + {i} + 1000); }}");
        }
        sb.AppendLine("}");

        var diRefs = new[]
        {
            MetadataReference.CreateFromFile(typeof(IServiceCollection).Assembly.Location),
            MetadataReference.CreateFromFile(typeof(ServiceCollection).Assembly.Location),
            MetadataReference.CreateFromFile(typeof(ServiceProviderServiceExtensions).Assembly.Location)
        };
        var compilation = RoslynTestHelper.CreateCompilation(sb.ToString(), "ChunkedDispatchComp", diRefs);
        RoslynTestHelper.RunMediatorGenerator(compilation, out var outputCompilation, out var diags);
        diags.Where(d => d.Severity == DiagnosticSeverity.Error && d.Id != "ELM001").Should().BeEmpty();

        string generated = outputCompilation.SyntaxTrees
            .First(t => t.FilePath.EndsWith("GeneratedMediator.g.cs", StringComparison.Ordinal))
            .ToString();

        generated.Should().Contain("if (TryDispatchCommandChunk_0<TResponse>(command, cancellationToken, out var result_0)) return result_0;");
        generated.Should().Contain("if (TryDispatchCommandChunk_1<TResponse>(command, cancellationToken, out var result_1)) return result_1;");
        generated.Should().Contain("private bool TryDispatchCommandChunk_0<TResponse>(ICommand<TResponse> command, CancellationToken cancellationToken, out ValueTask<TResponse> result)");
        generated.Should().Contain("private bool TryDispatchCommandChunk_1<TResponse>(ICommand<TResponse> command, CancellationToken cancellationToken, out ValueTask<TResponse> result)");
        generated.Should().NotContain("TryDispatchCommandChunk_2");
        generated.Should().Contain("if (TryDispatchQueryChunk_0<TResponse>(query, cancellationToken, out var result_0)) return result_0;");
        generated.Should().Contain("if (TryDispatchQueryChunk_1<TResponse>(query, cancellationToken, out var result_1)) return result_1;");
        generated.Should().Contain("private bool TryDispatchQueryChunk_0<TResponse>(IQuery<TResponse> query, CancellationToken cancellationToken, out ValueTask<TResponse> result)");
        generated.Should().Contain("private bool TryDispatchQueryChunk_1<TResponse>(IQuery<TResponse> query, CancellationToken cancellationToken, out ValueTask<TResponse> result)");
        generated.Should().NotContain("TryDispatchQueryChunk_2");
        generated.Should().Contain("throw new InvalidOperationException($\"ELM001: No command handler found for {command.GetType()}\");");
        generated.Should().Contain("throw new InvalidOperationException($\"ELM001: No query handler found for {query.GetType()}\");");

        outputCompilation.GetDiagnostics().Where(d => d.Severity == DiagnosticSeverity.Error).Should().BeEmpty();
        await Task.CompletedTask;
    }

    [Fact]
    public void DispatcherGenerator_WhenSafeNamesNullAndDecimalRangePresent_ComputesSanitizedStructNamesAndDecimalSuffixes()
    {
        var validations = new EquatableArray<PropertyValidation>(new[]
        {
            new PropertyValidation("Amount", "decimal", "Range", null, 1.5, 9.5, 0, 0, null),
            new PropertyValidation("Items", "System.Collections.Generic.IEnumerable<int>", "Length", null, 0, 0, 1, 3, null, IsGuid: false, HasLength: false, HasCount: false)
        });

        var cmd = new HandlerDefinition(
            HandlerType: "global::Test.Outer+InnerHandler",
            RequestType: "global::Test.Outer+Inner<System.Int32[], System.String>",
            ResponseType: "int",
            Behaviors: new EquatableArray<string>(new[] { "global::Test.GlobalBehavior<global::Test.Outer+Inner<System.Int32[], System.String>, int>" }),
            Lifetime: "Transient",
            Validations: validations,
            RequestSafeName: null);

        var qry = new HandlerDefinition(
            HandlerType: "global::Test.QueryHandler",
            RequestType: "global::Test.QueryType:Alias[]",
            ResponseType: "string",
            Behaviors: EquatableArray<string>.Empty,
            Lifetime: "Transient",
            Validations: EquatableArray<PropertyValidation>.Empty,
            RequestSafeName: null);

        var notifHandler = new HandlerDefinition(
            HandlerType: "global::Test.EventHandler",
            RequestType: "global::Test.Event+Nested<int>",
            ResponseType: "void",
            Behaviors: EquatableArray<string>.Empty,
            Lifetime: "Transient",
            Validations: EquatableArray<PropertyValidation>.Empty,
            RequestSafeName: null);

        var notif = new NotificationDefinition(
            NotificationType: "global::Test.Event+Nested<int>",
            Behaviors: EquatableArray<string>.Empty,
            PublishStrategy: "Sequential",
            Handlers: new EquatableArray<HandlerDefinition>(new[] { notifHandler }),
            NotificationSafeName: null);

        var model = new MediatorModel(
            CommandHandlers: new EquatableArray<HandlerDefinition>(new[] { cmd }),
            QueryHandlers: new EquatableArray<HandlerDefinition>(new[] { qry }),
            NotificationHandlers: new EquatableArray<HandlerDefinition>(new[] { notifHandler }),
            Notifications: new EquatableArray<NotificationDefinition>(new[] { notif }),
            StreamHandlers: EquatableArray<HandlerDefinition>.Empty,
            AllBehaviors: EquatableArray<BehaviorDefinition>.Empty,
            ResultResponseTypes: EquatableArray<string>.Empty);

        string code = DispatcherGenerator.Generate(model);
        code.Should().Contain("Dispatch_Test_Outer_Inner_System_Int32___System_String_");
        code.Should().Contain("Dispatch_Test_QueryType_Alias__");
        code.Should().Contain("DispatchNotification_Test_Event_Nested_int_");
        code.Should().Contain("1.5m");
        code.Should().Contain("9.5m");
        code.Should().Contain("global::System.Linq.Enumerable.Count(req.Items)");
    }

    [Fact]
    public void MediatorSourceGenerator_GenericBehaviorConstraintsAndPropertyValidationEdgeCases_FilterAccurately()
    {
        string source = @"
using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;
using EricksonLopez.Mediator;

[assembly: UseGlobalBehavior(typeof(TestApp.ClassOnlyBehavior<,>), 1)]
[assembly: UseGlobalBehavior(typeof(TestApp.StructOnlyBehavior<,>), 2)]
[assembly: UseGlobalBehavior(typeof(TestApp.NewOnlyBehavior<,>), 3)]

namespace TestApp
{
    public class ClassOnlyBehavior<TReq, TRes> : IPipelineBehavior<TReq, TRes>
        where TReq : class
        where TRes : notnull
    {
        public ValueTask<TRes> Handle<TNext>(TReq r, TNext n, CancellationToken ct) where TNext : struct, INext<TRes> => n.Invoke(r, ct);
    }

    public class StructOnlyBehavior<TReq, TRes> : IPipelineBehavior<TReq, TRes>
        where TReq : struct
        where TRes : unmanaged
    {
        public ValueTask<TRes> Handle<TNext>(TReq r, TNext n, CancellationToken ct) where TNext : struct, INext<TRes> => n.Invoke(r, ct);
    }

    public class NewOnlyBehavior<TReq, TRes> : IPipelineBehavior<TReq, TRes>
        where TReq : new()
    {
        public ValueTask<TRes> Handle<TNext>(TReq r, TNext n, CancellationToken ct) where TNext : struct, INext<TRes> => n.Invoke(r, ct);
    }

    public sealed class ClassWithDefaultCtorCmd : ICommand<int> { }
    public sealed class ClassNoDefaultCtorCmd : ICommand<int>
    {
        public ClassNoDefaultCtorCmd(int x) { }
    }
    public readonly record struct StructCmd(int X) : ICommand<int>;

    public sealed class CustomWrapper
    {
        private int Length => 1;
        public static int Count => 2;
    }

    public sealed record ValidationEdgeCmd(
        [property: ValidateRange(1.0, 10.0)] decimal Amount,
        [property: ValidateLength(1, 5)] CustomWrapper Wrapper) : ICommand<int>;

    public sealed class H1 : ICommandHandler<ClassWithDefaultCtorCmd, int> { public ValueTask<int> Handle(ClassWithDefaultCtorCmd r, CancellationToken ct) => new(1); }
    public sealed class H2 : ICommandHandler<ClassNoDefaultCtorCmd, int> { public ValueTask<int> Handle(ClassNoDefaultCtorCmd r, CancellationToken ct) => new(2); }
    public sealed class H3 : ICommandHandler<StructCmd, int> { public ValueTask<int> Handle(StructCmd r, CancellationToken ct) => new(3); }
    public sealed class H4 : ICommandHandler<ValidationEdgeCmd, int> { public ValueTask<int> Handle(ValidationEdgeCmd r, CancellationToken ct) => new(4); }
}";
        var compilation = RoslynTestHelper.CreateCompilation(source, "ConstraintEdgeComp");
        RoslynTestHelper.RunMediatorGenerator(compilation, out var outputCompilation, out var diags);
        diags.Where(d => d.Severity == DiagnosticSeverity.Error).Should().BeEmpty();

        string generated = outputCompilation.SyntaxTrees
            .First(t => t.FilePath.EndsWith("GeneratedMediator.g.cs", StringComparison.Ordinal))
            .ToString();

        generated.Should().Contain("ClassOnlyBehavior<global::TestApp.ClassWithDefaultCtorCmd, int>");
        generated.Should().Contain("NewOnlyBehavior<global::TestApp.ClassWithDefaultCtorCmd, int>");
        generated.Should().NotContain("StructOnlyBehavior<global::TestApp.ClassWithDefaultCtorCmd");
        generated.Should().NotContain("NewOnlyBehavior<global::TestApp.ClassNoDefaultCtorCmd");
        generated.Should().Contain("StructOnlyBehavior<global::TestApp.StructCmd, int>");
        generated.Should().NotContain("ClassOnlyBehavior<global::TestApp.StructCmd");
        generated.Should().Contain("1m");
        generated.Should().Contain("10m");
    }

    [Fact]
    public async Task StaticMediatorCaptiveDependencyAnalyzer_ScopedDepDisposableMemberAndFactoryReturn_EmitsELM012()
    {
        string source = @"
using System;
using System.Threading;
using System.Threading.Tasks;
using EricksonLopez.Mediator;

namespace TestApp
{
    public record Cmd(int Id) : ICommand<int>;

    [ServiceLifetime(HandlerLifetime.Scoped)]
    public sealed class ScopedUnit { }

    public sealed class DisposableDep : IDisposable { public void Dispose() { } }

    public sealed class ScopedCtorHandler : ICommandHandler<Cmd, int>
    {
        public ScopedCtorHandler(ScopedUnit unit) { }
        public ValueTask<int> Handle(Cmd c, CancellationToken ct) => new(1);
    }

    public sealed class DisposableFieldHandler : ICommandHandler<Cmd, int>
    {
        private readonly DisposableDep _dep = new();
        public ValueTask<int> Handle(Cmd c, CancellationToken ct) => new(1);
    }

    public sealed class CleanHandler : ICommandHandler<Cmd, int>
    {
        public ValueTask<int> Handle(Cmd c, CancellationToken ct) => new(1);
    }

    public static class Wire
    {
        private static ICommandHandler<Cmd, int> CreateFromFactory(bool flag)
        {
            static void LocalHelper() { return; }
            LocalHelper();
            if (flag)
            {
                return null!;
            }
            return new DisposableFieldHandler();
        }

        public static void Register(ICommandHandler<Cmd, int> opaque)
        {
            StaticMediator.RegisterCommandHandler(new ScopedCtorHandler(new ScopedUnit()));
            StaticMediator.RegisterCommandHandler(new DisposableFieldHandler());
            StaticMediator.RegisterCommandHandler(CreateFromFactory(false));
            StaticMediator.RegisterCommandHandler(opaque);
            StaticMediator.RegisterCommandHandler(new CleanHandler());
        }
    }
}";
        var compilation = RoslynTestHelper.CreateCompilation(source, "CaptiveExtraComp");
        var diags = await RoslynTestHelper.RunAnalyzerAsync(compilation, new StaticMediatorCaptiveDependencyAnalyzer());
        var elm012 = diags.Where(d => d.Id == "ELM012").ToArray();
        elm012.Should().Contain(d => d.GetMessage().Contains("injects scoped dependency 'unit' of type 'ScopedUnit'"));
        elm012.Should().Contain(d => d.GetMessage().Contains("holds disposable member '_dep' of type 'DisposableDep'"));
        elm012.Should().HaveCount(3);
    }
}
