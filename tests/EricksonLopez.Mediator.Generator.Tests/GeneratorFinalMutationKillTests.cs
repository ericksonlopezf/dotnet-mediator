// Copyright © Erickson Lopez. MIT License.
using System;
using System.Collections;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.IO;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using AwesomeAssertions;
using EricksonLopez.Mediator.Generator.Analyzers;
using EricksonLopez.Result;
using EricksonLopez.Validation;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.Extensions.DependencyInjection;
using Xunit;

namespace EricksonLopez.Mediator.Generator.Tests;

public class GeneratorFinalMutationKillTests
{
    [Fact]
    public async Task ImmutabilityAnalyzer_All17MutableCollectionTypesAndIRequest_EmitELM013()
    {
        string source = @"
using System.Collections;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using EricksonLopez.Mediator;

namespace TestApp
{
    public class AllCollectionsCmd : ICommand<int>
    {
        public List<int> P1 { get; init; } = new();
        public Dictionary<int, int> P2 { get; init; } = new();
        public HashSet<int> P3 { get; init; } = new();
        public Queue<int> P4 { get; init; } = new();
        public Stack<int> P5 { get; init; } = new();
        public LinkedList<int> P6 { get; init; } = new();
        public SortedList<int, int> P7 { get; init; } = new();
        public SortedDictionary<int, int> P8 { get; init; } = new();
        public SortedSet<int> P9 { get; init; } = new();
        public Collection<int> P10 { get; init; } = new();
        public ObservableCollection<int> P11 { get; init; } = new();
        public IList<int> P12 { get; init; } = new List<int>();
        public ICollection<int> P13 { get; init; } = new List<int>();
        public IDictionary<int, int> P14 { get; init; } = new Dictionary<int, int>();
        public ISet<int> P15 { get; init; } = new HashSet<int>();
        public ArrayList P16 { get; init; } = new();
        public Hashtable P17 { get; init; } = new();
        public int[] P18 { get; init; } = System.Array.Empty<int>();
    }

    public class MutableIRequest : IRequest<int>
    {
        public int BadProp { get; set; }
    }
}";
        var refs = new[]
        {
            MetadataReference.CreateFromFile(typeof(ObservableCollection<>).Assembly.Location),
            MetadataReference.CreateFromFile(typeof(ArrayList).Assembly.Location),
            MetadataReference.CreateFromFile(typeof(Hashtable).Assembly.Location),
            MetadataReference.CreateFromFile(typeof(Collection<>).Assembly.Location)
        };
        var compilation = RoslynTestHelper.CreateCompilation(source, "AllMutableColsComp", refs);
        var diags = await RoslynTestHelper.RunAnalyzerAsync(compilation, new ImmutabilityAnalyzer());
        var elm013 = diags.Where(d => d.Id == "ELM013").ToArray();
        elm013.Should().HaveCount(19);
        elm013.Should().Contain(d => d.GetMessage().Contains("exposes mutable array"));
        elm013.Should().Contain(d => d.GetMessage().Contains("exposes mutable collection"));
        elm013.Should().Contain(d => d.GetMessage().Contains("MutableIRequest"));
    }

    [Fact]
    public async Task StaticMediatorCaptiveDependencyAnalyzer_MultiIssueStopAtFirstStaticFieldInterfaceFactoryAndDbSubclass_EmitsExactELM012()
    {
        string source = @"
using System;
using System.Threading;
using System.Threading.Tasks;
using EricksonLopez.Mediator;

namespace TestApp
{
    public record Cmd(int Id) : ICommand<int>;

    [AttributeUsage(AttributeTargets.Class)]
    public sealed class UnrelatedTagAttribute : Attribute { }

    public class DbContext { }
    public sealed class AppStore : DbContext { }

    [UnrelatedTag]
    [ServiceLifetime(HandlerLifetime.Singleton)]
    public sealed class SafeSingletonDep { }

    [ServiceLifetime(HandlerLifetime.Scoped)]
    public sealed class ScopedDep { }

    public sealed class DispDep : IDisposable { public void Dispose() { } }

    public sealed class MultiCtorIssueHandler : ICommandHandler<Cmd, int>
    {
        public MultiCtorIssueHandler(DispDep d, ScopedDep s) { }
        public ValueTask<int> Handle(Cmd c, CancellationToken ct) => new(1);
    }

    public sealed class MultiMemberIssueHandler : ICommandHandler<Cmd, int>
    {
        private readonly DispDep _a = new();
        private readonly AppStore _b = new();
        public ValueTask<int> Handle(Cmd c, CancellationToken ct) => new(1);
    }

    public sealed class DirectInterfaceParamHandler : ICommandHandler<Cmd, int>
    {
        public DirectInterfaceParamHandler(IAsyncDisposable asyncDisp) { }
        public ValueTask<int> Handle(Cmd c, CancellationToken ct) => new(1);
    }

    public sealed class SubclassDbParamHandler : ICommandHandler<Cmd, int>
    {
        public SubclassDbParamHandler(AppStore store, SafeSingletonDep ok) { }
        public ValueTask<int> Handle(Cmd c, CancellationToken ct) => new(1);
    }

    public sealed class CleanWithStaticDispHandler : ICommandHandler<Cmd, int>
    {
        public static readonly DispDep SharedStatic = new();
        public SafeSingletonDep Ok { get; } = new();
        public ValueTask<int> Handle(Cmd c, CancellationToken ct) => new(1);
    }

    public static class Setup
    {
        private static ICommandHandler<Cmd, int> MakeOpaque() => new CleanWithStaticDispHandler();
        private static ICommandHandler<Cmd, int> GetIface(ICommandHandler<Cmd, int> h) => h;

        public static void Register()
        {
            ICommandHandler<Cmd, int> ifaceLocal = MakeOpaque();
            StaticMediator.RegisterCommandHandler(new MultiCtorIssueHandler(new DispDep(), new ScopedDep()));
            StaticMediator.RegisterCommandHandler(new MultiMemberIssueHandler());
            StaticMediator.RegisterCommandHandler(new DirectInterfaceParamHandler(null!));
            StaticMediator.RegisterCommandHandler(new SubclassDbParamHandler(new AppStore(), new SafeSingletonDep()));
            StaticMediator.RegisterCommandHandler(new CleanWithStaticDispHandler());
            StaticMediator.RegisterCommandHandler(ifaceLocal);
            StaticMediator.RegisterCommandHandler(GetIface(ifaceLocal));
        }
    }
}";
        var compilation = RoslynTestHelper.CreateCompilation(source, "CaptivePrecisionComp");
        var diags = await RoslynTestHelper.RunAnalyzerAsync(compilation, new StaticMediatorCaptiveDependencyAnalyzer());
        var elm012 = diags.Where(d => d.Id == "ELM012").ToArray();
        elm012.Should().HaveCount(4);
        elm012.Count(d => d.GetMessage().Contains("MultiCtorIssueHandler")).Should().Be(1);
        elm012.Count(d => d.GetMessage().Contains("MultiMemberIssueHandler")).Should().Be(1);
        elm012.Count(d => d.GetMessage().Contains("DirectInterfaceParamHandler")).Should().Be(1);
        elm012.Count(d => d.GetMessage().Contains("SubclassDbParamHandler")).Should().Be(1);
        elm012.Should().NotContain(d => d.GetMessage().Contains("CleanWithStaticDispHandler"));
    }

    [Fact]
    public void DependencyInjectionGenerator_VerbatimResultAndValidationFactories_MatchExactLines()
    {
        var model = new MediatorModel(
            CommandHandlers: EquatableArray<HandlerDefinition>.Empty,
            QueryHandlers: EquatableArray<HandlerDefinition>.Empty,
            NotificationHandlers: EquatableArray<HandlerDefinition>.Empty,
            Notifications: EquatableArray<NotificationDefinition>.Empty,
            StreamHandlers: EquatableArray<HandlerDefinition>.Empty,
            AllBehaviors: EquatableArray<BehaviorDefinition>.Empty,
            ResultResponseTypes: new EquatableArray<string>(new[] { "global::EricksonLopez.Result.Result<int>" }),
            HasResultFactoryContract: true,
            HasValidationFailureFactoryContract: true);

        string di = DependencyInjectionGenerator.Generate(model).Replace("\r\n", "\n");

        string expectedResultFactory = string.Join("\n", new[]
        {
            "    [global::System.CodeDom.Compiler.GeneratedCode(\"EricksonLopez.Mediator.Generator\", \"2.0.0\")]",
            "    [global::System.Runtime.CompilerServices.CompilerGenerated]",
            "    internal sealed class ResultFactory_EricksonLopez_Result_Result_int_ : global::EricksonLopez.Mediator.Result.IResultFactory<global::EricksonLopez.Result.Result<int>>",
            "    {",
            "        public global::EricksonLopez.Result.Result<int> CreateFailure(global::EricksonLopez.Result.Error error)",
            "        {",
            "            return global::EricksonLopez.Result.Result<int>.Failure(error);",
            "        }",
            "    }"
        });

        string expectedValidationFactory = string.Join("\n", new[]
        {
            "    [global::System.CodeDom.Compiler.GeneratedCode(\"EricksonLopez.Mediator.Generator\", \"2.0.0\")]",
            "    [global::System.Diagnostics.CodeAnalysis.ExcludeFromCodeCoverage]",
            "    [global::System.Runtime.CompilerServices.CompilerGenerated]",
            "    internal sealed class ValidationFailureFactory_EricksonLopez_Result_Result_int_ : global::EricksonLopez.Validation.IValidationFailureFactory<global::EricksonLopez.Result.Result<int>>",
            "    {",
            "        public global::EricksonLopez.Result.Result<int> CreateFailure(global::EricksonLopez.Validation.ValidationResult validationResult)",
            "        {",
            "            var failures = validationResult.Failures;",
            "            var innerErrors = new global::EricksonLopez.Result.Error[failures.Count];",
            "            for (int i = 0; i < failures.Count; i++)",
            "            {",
            "                var failure = failures[i];",
            "                var errorCode = failure.ErrorCode is { Length: > 0 } code && !string.IsNullOrWhiteSpace(code)",
            "                    ? code",
            "                    : string.IsNullOrWhiteSpace(failure.PropertyName)",
            "                        ? \"Validation.Model\"",
            "                        : $\"Validation.{failure.PropertyName}\";",
            "                var builder = global::EricksonLopez.Result.Error.Create(errorCode, failure.ErrorMessage)",
            "                    .WithType(global::EricksonLopez.Result.ErrorType.Validation)",
            "                    .WithSeverity(global::EricksonLopez.Result.ErrorSeverity.Error)",
            "                    .WithMetadata(\"propertyName\", failure.PropertyName);",
            "                innerErrors[i] = builder.Build();",
            "            }",
            "",
            "            var error = global::EricksonLopez.Result.Error.Create(",
            "                    \"Validation.Failed\",",
            "                    $\"{failures.Count} validation error(s) occurred.\")",
            "                .WithType(global::EricksonLopez.Result.ErrorType.Validation)",
            "                .WithSeverity(global::EricksonLopez.Result.ErrorSeverity.Warning)",
            "                .WithInnerErrors(innerErrors)",
            "                .Build();",
            "            return global::EricksonLopez.Result.Result<int>.Failure(error);",
            "        }",
            "    }"
        });

        di.Should().Contain(expectedResultFactory);
        di.Should().Contain(expectedValidationFactory);
    }

    [Fact]
    public void DispatcherGenerator_VerbatimMethodsRuntimeMergeChunk1000AndNonGlobalSafeName_MatchSpec()
    {
        var cmdWith2Behaviors = new HandlerDefinition(
            HandlerType: "MyApp.CmdH",
            RequestType: "MyApp.Cmd",
            ResponseType: "int",
            Behaviors: new EquatableArray<string>(new[] { "MyApp.Beh1", "MyApp.Beh2" }),
            Lifetime: "Transient",
            Validations: default,
            RequestSafeName: null);

        var notifWith1Behavior = new NotificationDefinition(
            NotificationType: "MyApp.Notif",
            Behaviors: new EquatableArray<string>(new[] { "MyApp.NBeh" }),
            PublishStrategy: "Sequential",
            Handlers: new EquatableArray<HandlerDefinition>(new[]
            {
                new HandlerDefinition("MyApp.NH", "MyApp.Notif", "void", EquatableArray<string>.Empty, "Transient", RequestSafeName: null)
            }),
            NotificationSafeName: null);

        var model = new MediatorModel(
            new EquatableArray<HandlerDefinition>(new[] { cmdWith2Behaviors }),
            EquatableArray<HandlerDefinition>.Empty,
            EquatableArray<HandlerDefinition>.Empty,
            new EquatableArray<NotificationDefinition>(new[] { notifWith1Behavior }),
            EquatableArray<HandlerDefinition>.Empty,
            EquatableArray<BehaviorDefinition>.Empty,
            EquatableArray<string>.Empty);

        string gen = DispatcherGenerator.Generate(model).Replace("\r\n", "\n");

        // Non-global:: safe name (kills Substring(8) conditional)
        gen.Should().Contain("internal readonly struct MyApp_CmdHandlerNext : INext<int>");
        gen.Should().Contain("internal readonly struct MyApp_NotifNotificationNext : INext");
        gen.Should().Contain("private static readonly global::System.Type[] s_attributedTypes_MyApp_Cmd = new global::System.Type[2] { typeof(MyApp.Beh1), typeof(MyApp.Beh2) };");

        // Exact GeneratedMediator header + SendCommand + Dispatch helper + Notification struct blocks
        string expectedClassHeader = string.Join("\n", new[]
        {
            "    [global::System.CodeDom.Compiler.GeneratedCode(\"EricksonLopez.Mediator.Generator\", \"2.0.0\")]",
            "    [global::System.Runtime.CompilerServices.CompilerGenerated]",
            "    public sealed class GeneratedMediator : IMediator"
        });
        gen.Should().Contain(expectedClassHeader);

        string expectedStaticCmd = string.Join("\n", new[]
        {
            "            if (typeof(TCommand) == typeof(MyApp.Cmd))",
            "            {",
            "                ref var typedCmd = ref global::System.Runtime.CompilerServices.Unsafe.As<TCommand, MyApp.Cmd>(ref command);",
            "                return Dispatch_MyApp_Cmd<TResponse>(typedCmd, cancellationToken);",
            "            }"
        });
        gen.Should().Contain(expectedStaticCmd);

        string expectedDispatchBody = string.Join("\n", new[]
        {
            "        private ValueTask<TResponse> Dispatch_MyApp_Cmd<TResponse>(MyApp.Cmd req, CancellationToken cancellationToken)",
            "        {",
            "            var handlerNext = new MyApp_CmdHandlerNext(_serviceProvider, req, cancellationToken);",
            "            var runtimeBehaviors = ResolveRuntimeBehaviors<MyApp.Cmd, int>(_serviceProvider);",
            "            if (runtimeBehaviors.Length > 0)",
            "            {",
            "                var mergedBehaviors = MergePipelineBehaviors<MyApp.Cmd, int>(_serviceProvider, runtimeBehaviors, s_attributedTypes_MyApp_Cmd);",
            "                var pipelineResult = InvokeRuntimePipeline<MyApp.Cmd, int, MyApp_CmdHandlerNext>(req, mergedBehaviors, handlerNext, cancellationToken);",
            "                return Unsafe.As<ValueTask<int>, ValueTask<TResponse>>(ref pipelineResult);",
            "            }"
        });
        gen.Should().Contain(expectedDispatchBody);

        string expectedMergeHelpers = string.Join("\n", new[]
        {
            "        private static IPipelineBehavior<TRequest, TResponse>[] ResolveRuntimeBehaviors<TRequest, TResponse>(IServiceProvider serviceProvider)",
            "        {",
            "            if (!global::System.Runtime.CompilerServices.RuntimeFeature.IsDynamicCodeSupported && (typeof(TRequest).IsValueType || typeof(TResponse).IsValueType))",
            "            {",
            "                try",
            "                {",
            "                    var aotServices = serviceProvider.GetServices<IPipelineBehavior<TRequest, TResponse>>();",
            "                    return aotServices is IPipelineBehavior<TRequest, TResponse>[] aotArray ? aotArray : global::System.Linq.Enumerable.ToArray(aotServices);",
            "                }",
            "                catch (global::System.InvalidOperationException)",
            "                {",
            "                    return global::System.Array.Empty<IPipelineBehavior<TRequest, TResponse>>();",
            "                }",
            "            }",
            "            var services = serviceProvider.GetServices<IPipelineBehavior<TRequest, TResponse>>();",
            "            if (services is IPipelineBehavior<TRequest, TResponse>[] array)",
            "            {",
            "                return array;",
            "            }",
            "            return global::System.Linq.Enumerable.ToArray(services);",
            "        }",
            "",
            "        private static IPipelineBehavior<TRequest, TResponse>[] MergePipelineBehaviors<TRequest, TResponse>(",
            "            IServiceProvider serviceProvider,",
            "            IPipelineBehavior<TRequest, TResponse>[] runtimeBehaviors,",
            "            global::System.Type[] attributedTypes)",
            "        {",
            "            bool allAttributedPresent = true;",
            "            for (int i = 0; i < attributedTypes.Length; i++)",
            "            {",
            "                var targetType = attributedTypes[i];",
            "                bool found = false;",
            "                for (int j = 0; j < runtimeBehaviors.Length; j++)",
            "                {",
            "                    if (runtimeBehaviors[j].GetType() == targetType)",
            "                    {",
            "                        found = true;",
            "                        break;",
            "                    }",
            "                }",
            "                if (!found)",
            "                {",
            "                    allAttributedPresent = false;",
            "                    break;",
            "                }",
            "            }",
            "            if (allAttributedPresent)",
            "            {",
            "                return runtimeBehaviors;",
            "            }",
            "            var merged = new List<IPipelineBehavior<TRequest, TResponse>>(runtimeBehaviors.Length + attributedTypes.Length);",
            "            for (int i = 0; i < runtimeBehaviors.Length; i++)",
            "            {",
            "                merged.Add(runtimeBehaviors[i]);",
            "            }",
            "            for (int i = 0; i < attributedTypes.Length; i++)",
            "            {",
            "                var targetType = attributedTypes[i];",
            "                bool exists = false;",
            "                for (int j = 0; j < merged.Count; j++)",
            "                {",
            "                    if (merged[j].GetType() == targetType)",
            "                    {",
            "                        exists = true;",
            "                        break;",
            "                    }",
            "                }",
            "                if (exists)",
            "                {",
            "                    continue;",
            "                }",
            "                if (serviceProvider.GetService(targetType) is not IPipelineBehavior<TRequest, TResponse> resolved)",
            "                {",
            "                    continue;",
            "                }",
            "                int insertIndex = -1;",
            "                for (int nextIdx = i + 1; nextIdx < attributedTypes.Length && insertIndex < 0; nextIdx++)",
            "                {",
            "                    var successorType = attributedTypes[nextIdx];",
            "                    for (int m = 0; m < merged.Count; m++)",
            "                    {",
            "                        if (merged[m].GetType() == successorType)",
            "                        {",
            "                            insertIndex = m;",
            "                            break;",
            "                        }",
            "                    }",
            "                }",
            "                if (insertIndex >= 0)",
            "                {",
            "                    merged.Insert(insertIndex, resolved);",
            "                }",
            "                else",
            "                {",
            "                    merged.Add(resolved);",
            "                }",
            "            }",
            "            return merged.ToArray();",
            "        }"
        });
        gen.Should().Contain(expectedMergeHelpers);

        string expectedHandlerNext = string.Join("\n", new[]
        {
            "    [global::System.CodeDom.Compiler.GeneratedCode(\"EricksonLopez.Mediator.Generator\", \"2.0.0\")]",
            "    [global::System.Runtime.CompilerServices.CompilerGenerated]",
            "    internal readonly struct MyApp_CmdHandlerNext : INext<int>",
            "    {",
            "        private readonly IServiceProvider _sp;",
            "        private readonly MyApp.Cmd _request;",
            "        private readonly CancellationToken _ct;",
            "",
            "        public MyApp_CmdHandlerNext(IServiceProvider sp, MyApp.Cmd request, CancellationToken ct)",
            "        {",
            "            _sp = sp;",
            "            _request = request;",
            "            _ct = ct;",
            "        }",
            "",
            "        public ValueTask<int> InvokeAsync() => _sp.GetRequiredService<MyApp.CmdH>().Handle(_request, _ct);",
            "    }"
        });
        gen.Should().Contain(expectedHandlerNext);

        string expectedBehStruct = string.Join("\n", new[]
        {
            "    [global::System.CodeDom.Compiler.GeneratedCode(\"EricksonLopez.Mediator.Generator\", \"2.0.0\")]",
            "    [global::System.Runtime.CompilerServices.CompilerGenerated]",
            "    internal readonly struct MyApp_CmdBehavior1Next : INext<int>",
            "    {",
            "        private readonly MyApp.Beh2 _behavior;",
            "        private readonly MyApp_CmdHandlerNext _next;",
            "        private readonly MyApp.Cmd _request;",
            "        private readonly CancellationToken _ct;"
        });
        gen.Should().Contain(expectedBehStruct);

        string expectedNotifNext = string.Join("\n", new[]
        {
            "    [global::System.CodeDom.Compiler.GeneratedCode(\"EricksonLopez.Mediator.Generator\", \"2.0.0\")]",
            "    [global::System.Runtime.CompilerServices.CompilerGenerated]",
            "    internal readonly struct MyApp_NotifNotificationNext : INext",
            "    {",
            "        private readonly IServiceProvider _sp;",
            "        private readonly MyApp.Notif _n;",
            "        private readonly CancellationToken _ct;",
            "",
            "        public MyApp_NotifNotificationNext(IServiceProvider sp, MyApp.Notif n, CancellationToken ct)",
            "        {",
            "            _sp = sp;",
            "            _n = n;",
            "            _ct = ct;",
            "        }"
        });
        gen.Should().Contain(expectedNotifNext);

        string expectedNotifBehStruct = string.Join("\n", new[]
        {
            "    [global::System.CodeDom.Compiler.GeneratedCode(\"EricksonLopez.Mediator.Generator\", \"2.0.0\")]",
            "    [global::System.Runtime.CompilerServices.CompilerGenerated]",
            "    internal readonly struct MyApp_NotifBehavior0Next : INext",
            "    {",
            "        private readonly MyApp.NBeh _behavior;"
        });
        gen.Should().Contain(expectedNotifBehStruct);

        // Exactly 1000 commands & 1000 queries -> must emit Chunk_0 and Chunk_1, NOT Chunk_2 (kills i <= handlers.Count!)
        var cmds1000 = Enumerable.Range(0, 1000)
            .Select(i => new HandlerDefinition($"global::T.CH{i}", $"global::T.C{i}", "int", EquatableArray<string>.Empty, "Transient", RequestSafeName: $"C{i}"))
            .ToArray();
        var qrys1000 = Enumerable.Range(0, 1000)
            .Select(i => new HandlerDefinition($"global::T.QH{i}", $"global::T.Q{i}", "int", EquatableArray<string>.Empty, "Transient", RequestSafeName: $"Q{i}"))
            .ToArray();
        var model1000 = new MediatorModel(
            new EquatableArray<HandlerDefinition>(cmds1000),
            new EquatableArray<HandlerDefinition>(qrys1000),
            EquatableArray<HandlerDefinition>.Empty,
            EquatableArray<NotificationDefinition>.Empty,
            EquatableArray<HandlerDefinition>.Empty,
            EquatableArray<BehaviorDefinition>.Empty,
            EquatableArray<string>.Empty);
        string code1000 = DispatcherGenerator.Generate(model1000);
        code1000.Should().Contain("TryDispatchCommandChunk_0");
        code1000.Should().Contain("TryDispatchCommandChunk_1");
        code1000.Should().NotContain("TryDispatchCommandChunk_2");
        code1000.Should().Contain("TryDispatchQueryChunk_0");
        code1000.Should().Contain("TryDispatchQueryChunk_1");
        code1000.Should().NotContain("TryDispatchQueryChunk_2");
    }

    [Fact]
    public void MediatorModelBuilder_SafeNameCollisionsSanitizationConstraintsAndIndexZeroCollections_BehaveDeterministically()
    {
        string source = @"
using System;
using System.Collections;
using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;
using EricksonLopez.Mediator;

[assembly: UseGlobalBehavior(typeof(TestApp.NewBeh<,>), 1)]

namespace Alpha_Beta
{
    public sealed record DupNameCmd : ICommand<int>;
    public sealed class DupNameCmdHandler : ICommandHandler<DupNameCmd, int> { public ValueTask<int> Handle(DupNameCmd c, CancellationToken ct) => new(1); }
}

namespace Alpha.Beta
{
    public sealed record DupNameCmd : ICommand<int>;
    public sealed class DupNameCmdHandler : ICommandHandler<DupNameCmd, int> { public ValueTask<int> Handle(DupNameCmd c, CancellationToken ct) => new(2); }
}

namespace TestApp
{
    public sealed class Outer { public sealed class Inner<T1, T2> { } }
    public sealed record GenericSanitizeCmd<T> : ICommand<int>;
    public sealed class GenericSanitizeHandler : ICommandHandler<GenericSanitizeCmd<Outer.Inner<int, int?[]>>, int>
    {
        public ValueTask<int> Handle(GenericSanitizeCmd<Outer.Inner<int, int?[]>> c, CancellationToken ct) => new(3);
    }

    public sealed class NewBeh<TReq, TRes> : IPipelineBehavior<TReq, TRes> where TReq : new()
    {
        public ValueTask<TRes> Handle<TNext>(TReq r, TNext n, CancellationToken ct) where TNext : struct, INext<TRes> => n.Invoke(r, ct);
    }

    public sealed class PrivateCtorCmd : ICommand<int> { private PrivateCtorCmd() { } }
    public sealed class PrivateCtorHandler : ICommandHandler<PrivateCtorCmd, int> { public ValueTask<int> Handle(PrivateCtorCmd c, CancellationToken ct) => new(4); }

    public readonly struct ValueNewCmd : ICommand<int> { }
    public sealed class ValueNewHandler : ICommandHandler<ValueNewCmd, int> { public ValueTask<int> Handle(ValueNewCmd c, CancellationToken ct) => new(5); }

    public abstract class AbstractCmd : ICommand<int> { }

    public sealed class DoubleQueryBad : IQuery<int>, IQuery<string> { }
    public sealed class DoubleStreamBad : IStreamRequest<int>, IStreamRequest<string> { }

    public sealed class PrivateAndStaticLengths
    {
        private int Length => 1;
        public static int LengthStatic => 2;
        private int Count => 3;
        public static int CountStatic => 4;
    }

    public sealed class GenericWithLength<T> { public int Length => 5; }
    public sealed class QueueStart { }
    public sealed class ListStart { }
    public sealed class SetStart { }
    public sealed class CollectionStart { }
    public sealed class DictionaryStart { }

    public sealed class IndexZeroValidationCmd : ICommand<int>
    {
        [ValidateLength(1, 2)] public PrivateAndStaticLengths NonPub { get; init; } = new();
        [ValidateLength(1, 2)] public GenericWithLength<int> GenLen { get; init; } = new();
        [ValidateLength(1, 2)] public QueueStart Q { get; init; } = new();
        [ValidateLength(1, 2)] public ListStart L { get; init; } = new();
        [ValidateLength(1, 2)] public SetStart S { get; init; } = new();
        [ValidateLength(1, 2)] public CollectionStart C { get; init; } = new();
        [ValidateLength(1, 2)] public DictionaryStart D { get; init; } = new();
        [ValidateLength(1, 2)] public ICollection NonGenCol { get; init; } = Array.Empty<int>();
    }
    public sealed class IndexZeroHandler : ICommandHandler<IndexZeroValidationCmd, int> { public ValueTask<int> Handle(IndexZeroValidationCmd c, CancellationToken ct) => new(6); }

    [AttributeUsage(AttributeTargets.Class)]
    public sealed class DummyNotifOrderAttribute : Attribute { }

    public sealed record OrderedNotif : INotification;
    [NotificationOrder(2)]
    public sealed class OrderedNotifH2 : INotificationHandler<OrderedNotif> { public ValueTask Handle(OrderedNotif n, CancellationToken ct) => ValueTask.CompletedTask; }
    [NotificationOrder(1)]
    public sealed class OrderedNotifH1 : INotificationHandler<OrderedNotif> { public ValueTask Handle(OrderedNotif n, CancellationToken ct) => ValueTask.CompletedTask; }
}";
        var compilation = RoslynTestHelper.CreateCompilation(source, "CollisionsAndEdgeComp");
        RoslynTestHelper.RunMediatorGenerator(compilation, out var outputCompilation, out var diags);

        string generated = outputCompilation.SyntaxTrees
            .First(t => t.FilePath.EndsWith("GeneratedMediator.g.cs", StringComparison.Ordinal))
            .ToString();

        // Collision overrides: Alpha.Beta < Alpha_Beta alphabetically (exact pairing!)
        generated.Should().Contain("case global::Alpha.Beta.DupNameCmd req:\n                    return Dispatch_Alpha_Beta_DupNameCmd<TResponse>(req, cancellationToken);".Replace("\n", Environment.NewLine));
        generated.Should().Contain("case global::Alpha_Beta.DupNameCmd req:\n                    return Dispatch_Alpha_Beta_DupNameCmd_2<TResponse>(req, cancellationToken);".Replace("\n", Environment.NewLine));
        generated.Should().Contain("s_attributedTypes_Alpha_Beta_DupNameCmd_2");
        generated.Should().NotContain("_3<");

        // Generic sanitization (+, ., <, >, ,, [], ?)
        generated.Should().Contain("Dispatch_TestApp_GenericSanitizeCmd_TestApp_Outer_Inner_int_int_Nullable___<");

        // new() constraint: applies to ValueNewCmd struct, NOT PrivateCtorCmd
        generated.Should().Contain("NewBeh<global::TestApp.ValueNewCmd, int>");
        generated.Should().NotContain("NewBeh<global::TestApp.PrivateCtorCmd");

        // HasLength / HasCount precision: PrivateAndStaticLengths -> Enumerable.Count; GenLen -> .Length; IndexOf == 0 -> .Count
        generated.Should().Contain("global::System.Linq.Enumerable.Count(req.NonPub)");
        generated.Should().Contain("req.GenLen.Length");
        generated.Should().Contain("req.Q.Count");
        generated.Should().Contain("req.L.Count");
        generated.Should().Contain("req.S.Count");
        generated.Should().Contain("req.C.Count");
        generated.Should().Contain("req.D.Count");
        generated.Should().Contain("req.NonGenCol.Count");

        // DoubleQuery & DoubleStream -> ELM004, NOT ELM001/ELM009
        diags.Count(d => d.Id == "ELM004").Should().BeGreaterThanOrEqualTo(2);
        diags.Where(d => d.Id is "ELM001" or "ELM009").Should().BeEmpty();
    }

    [Fact]
    public void MediatorModelBuilder_DiscoverHandlersWithoutLocalTypesAndMetadataMissingHandler_BehavesCleanly()
    {
        // External compiled assembly with an unhandled command (metadata location -> !IsInSource -> DiagnosticInfo HasLocation=false)
        string extSource = @"
using EricksonLopez.Mediator;
namespace ExternalMod
{
    public sealed class ExtMarker { }
    public sealed record ExtUnhandledCmd : ICommand<int>;
}";
        var extComp = RoslynTestHelper.CreateCompilation(extSource, "ExtModAsm");
        using var ms = new MemoryStream();
        extComp.Emit(ms).Success.Should().BeTrue();
        var extRef = MetadataReference.CreateFromImage(ms.ToArray());

        string mainSource = @"[assembly: EricksonLopez.Mediator.DiscoverHandlers(typeof(ExternalMod.ExtMarker))]";
        var mainComp = RoslynTestHelper.CreateCompilation(mainSource, "MainDiscoverOnlyComp", new[] { extRef });
        RoslynTestHelper.RunMediatorGenerator(mainComp, out var outputComp, out var diags);

        outputComp.SyntaxTrees.Should().Contain(t => t.FilePath.EndsWith("GeneratedMediator.g.cs", StringComparison.Ordinal));
        var elm001 = diags.Single(d => d.Id == "ELM001");
        elm001.Location.Should().Be(Location.None);
    }

    [Fact]
    public void MediatorModelBuilder_BuildWithExplicitExternalTypesAndMissingNotificationSymbol_CombinesExternalAndFallsBackSafely()
    {
        string extSource = @"
using System.Threading;
using System.Threading.Tasks;
using EricksonLopez.Mediator;
namespace ExtNotifMod
{
    public sealed record ExtNotif : INotification;
    public sealed record ExtCmd : ICommand<int>;
    public sealed class ExtCmdHandler : ICommandHandler<ExtCmd, int> { public ValueTask<int> Handle(ExtCmd c, CancellationToken ct) => new(1); }
}";
        var extComp = RoslynTestHelper.CreateCompilation(extSource, "ExtNotifAsm");
        using var ms = new MemoryStream();
        extComp.Emit(ms).Success.Should().BeTrue();
        var extRef = MetadataReference.CreateFromImage(ms.ToArray());

        string mainSource = @"
using System.Threading;
using System.Threading.Tasks;
using EricksonLopez.Mediator;
[assembly: DiscoverHandlers(typeof(ExtNotifMod.ExtCmd))]
namespace MainApp
{
    public sealed class LocalNotifHandler : INotificationHandler<ExtNotifMod.ExtNotif>
    {
        public ValueTask Handle(ExtNotifMod.ExtNotif n, CancellationToken ct) => ValueTask.CompletedTask;
    }
}";
        var mainComp = RoslynTestHelper.CreateCompilation(mainSource, "MainNotifFallbackComp", new[] { extRef });
        var handlerSym = mainComp.GetTypeByMetadataName("MainApp.LocalNotifHandler")!;

        // explicitTypes does NOT contain ExtNotif -> allTypes misses ExtNotif, hitting reqTypeSymbol == null fallback!
        var model = MediatorModelBuilder.Build(mainComp, new List<INamedTypeSymbol> { handlerSym }, default);
        model.Should().NotBeNull();
        model!.CommandHandlers.Should().ContainSingle(h => h.RequestType.EndsWith("ExtCmd", StringComparison.Ordinal));
        var notifDef = model.Notifications.Should().ContainSingle().Subject;
        notifDef.PublishStrategy.Should().Be("Sequential");
        notifDef.NotificationSafeName.Should().Contain("ExtNotif");
    }

    [Fact]
    public void DispatcherGenerator_InvokeRuntimePipelineCancellationAndDecimalVariants_MatchVerbatim()
    {
        var validations = new EquatableArray<PropertyValidation>(new[]
        {
            new PropertyValidation("D1", "decimal?", "Range", null, 1.0, 2.0, 0, 0, null),
            new PropertyValidation("D2", "System.Decimal", "Range", null, 3.0, 4.0, 0, 0, null),
            new PropertyValidation("D3", "System.Decimal?", "Range", null, 5.0, 6.0, 0, 0, null),
            new PropertyValidation("D4", "global::System.Decimal", "Range", null, 7.0, 8.0, 0, 0, null)
        });
        var cmd = new HandlerDefinition("MyApp.CH", "MyApp.C", "int", EquatableArray<string>.Empty, "Transient", validations, "MyApp_C");
        var notif = new NotificationDefinition(
            "MyApp.N",
            EquatableArray<string>.Empty,
            "Sequential",
            new EquatableArray<HandlerDefinition>(new[] { new HandlerDefinition("MyApp.NH", "MyApp.N", "void", EquatableArray<string>.Empty, "Transient", RequestSafeName: "MyApp_N") }),
            "MyApp_N");
        var model = new MediatorModel(
            new EquatableArray<HandlerDefinition>(new[] { cmd }),
            EquatableArray<HandlerDefinition>.Empty,
            EquatableArray<HandlerDefinition>.Empty,
            new EquatableArray<NotificationDefinition>(new[] { notif }),
            EquatableArray<HandlerDefinition>.Empty,
            EquatableArray<BehaviorDefinition>.Empty,
            EquatableArray<string>.Empty);

        string gen = DispatcherGenerator.Generate(model).Replace("\r\n", "\n");

        gen.Should().Contain("1m || req.D1 > 2m");
        gen.Should().Contain("3m || req.D2 > 4m");
        gen.Should().Contain("5m || req.D3 > 6m");
        gen.Should().Contain("7m || req.D4 > 8m");

        gen.Should().Contain(string.Join("\n", new[]
        {
            "        [global::System.Runtime.CompilerServices.MethodImpl(global::System.Runtime.CompilerServices.MethodImplOptions.AggressiveInlining)]",
            "        private ValueTask<TResponse> Dispatch_MyApp_C<TResponse>(MyApp.C req, CancellationToken cancellationToken)"
        }));
        gen.Should().Contain(string.Join("\n", new[]
        {
            "        [global::System.Runtime.CompilerServices.MethodImpl(global::System.Runtime.CompilerServices.MethodImplOptions.NoInlining)]",
            "        private async ValueTask DispatchNotification_MyApp_N(MyApp.N n, CancellationToken cancellationToken)"
        }));
        gen.Should().Contain(string.Join("\n", new[]
        {
            "        [global::System.Runtime.CompilerServices.MethodImpl(global::System.Runtime.CompilerServices.MethodImplOptions.AggressiveInlining)]",
            "        private static ValueTask<TResponse> InvokeRuntimePipeline<TRequest, TResponse, THandlerNext>(",
            "            TRequest request,",
            "            IPipelineBehavior<TRequest, TResponse>[] behaviors,",
            "            THandlerNext handlerNext,",
            "            CancellationToken cancellationToken)",
            "            where THandlerNext : struct, INext<TResponse>",
            "        {",
            "            var next = new IndexedPipelineNext<TRequest, TResponse, THandlerNext>(behaviors, 1, request, handlerNext, cancellationToken);",
            "            return behaviors[0].Handle(request, next, cancellationToken);",
            "        }",
            "",
            "        private readonly struct IndexedPipelineNext<TRequest, TResponse, THandlerNext> : INext<TResponse>",
            "            where THandlerNext : struct, INext<TResponse>",
            "        {",
            "            private readonly IPipelineBehavior<TRequest, TResponse>[] _behaviors;",
            "            private readonly int _index;",
            "            private readonly TRequest _request;",
            "            private readonly THandlerNext _handlerNext;",
            "            private readonly CancellationToken _ct;",
            "",
            "            public IndexedPipelineNext(",
            "                IPipelineBehavior<TRequest, TResponse>[] behaviors,",
            "                int index,",
            "                TRequest request,",
            "                THandlerNext handlerNext,",
            "                CancellationToken ct)",
            "            {",
            "                _behaviors = behaviors;",
            "                _index = index;",
            "                _request = request;",
            "                _handlerNext = handlerNext;",
            "                _ct = ct;",
            "            }",
            "",
            "            public ValueTask<TResponse> InvokeAsync()",
            "            {",
            "                if (_index < _behaviors.Length)",
            "                {",
            "                    var next = new IndexedPipelineNext<TRequest, TResponse, THandlerNext>(_behaviors, _index + 1, _request, _handlerNext, _ct);",
            "                    return _behaviors[_index].Handle(_request, next, _ct);",
            "                }",
            "                return _handlerNext.InvokeAsync();",
            "            }",
            "        }"
        }));
    }

    [Fact]
    public void MediatorModelBuilder_DepthThenByOrderingSingleParamConstraintsStaticLengthCountAndMultiInterface_KillRemainingMutants()
    {
        string source = @"
using System;
using System.Collections;
using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;
using EricksonLopez.Mediator;
using EricksonLopez.Result;

[assembly: UseGlobalBehavior(typeof(TestApp.SingleParamBeh<>), 1)]
[assembly: UseGlobalBehavior(typeof(TestApp.DualCtorBeh<,>), 2)]
[assembly: UseGlobalBehavior(typeof(TestApp.SingleNotifBeh<>), 3)]

namespace CustomOrder
{
    [AttributeUsage(AttributeTargets.Class)]
    public sealed class NotificationOrderAttribute : Attribute { }
}

namespace FakeMediatorNs
{
    public interface INotificationHandler<T> { }
}

namespace TestApp
{
    [AttributeUsage(AttributeTargets.Property | AttributeTargets.Parameter)]
    public sealed class ParamTagAttribute : Attribute { }

    public interface IMarker<T> { }

    public sealed class SingleParamBeh<TReq> : IPipelineBehavior<TReq, int>
        where TReq : IEquatable<TReq>
    {
        public ValueTask<int> Handle<TNext>(TReq r, TNext n, CancellationToken ct) where TNext : struct, INext<int> => n.Invoke(r, ct);
    }

    public sealed class DualCtorBeh<TReq, TRes> : IPipelineBehavior<TReq, TRes>
        where TReq : new()
    {
        public ValueTask<TRes> Handle<TNext>(TReq r, TNext n, CancellationToken ct) where TNext : struct, INext<TRes> => n.Invoke(r, ct);
    }

    public sealed class SingleNotifBeh<TNotif> : INotificationBehavior<TNotif>
        where TNotif : IEquatable<TNotif>
    {
        public ValueTask Handle<TNext>(TNotif n, TNext next, CancellationToken ct) where TNext : struct, INext => next.InvokeAsync();
    }

    public sealed record AlphaResCmd([property: ParamTag] string Name) : ICommand<Result<AlphaItem>>;
    public sealed record BetaResCmd : ICommand<Result<BetaItem>>;
    public sealed record AlphaItem;
    public sealed record BetaItem;

    public sealed class AlphaCmd : ICommand<int>, IEquatable<AlphaCmd>, IMarker<int>
    {
        public AlphaCmd() { }
        public AlphaCmd(int x) { }
        public bool Equals(AlphaCmd? other) => false;
    }

    public sealed class StaticLenProp { public static int Length => 1; }
    public sealed class StaticCountProp { public static int Count => 1; }
    public sealed class GenStaticLenProp<T> { public static int Length => 1; }
    public sealed class GenStaticCountProp<T> { public static int Count => 1; }
    public sealed class ExplicitRoCol : IReadOnlyCollection<int>
    {
        int IReadOnlyCollection<int>.Count => 0;
        public IEnumerator<int> GetEnumerator() { yield break; }
        IEnumerator IEnumerable.GetEnumerator() => GetEnumerator();
    }
    public sealed class ExplicitCol : ICollection
    {
        int ICollection.Count => 0;
        bool ICollection.IsSynchronized => false;
        object ICollection.SyncRoot => this;
        public void CopyTo(Array array, int index) { }
        public IEnumerator GetEnumerator() { yield break; }
    }

    public sealed class BetaCmd : ICommand<int>
    {
        [ValidateLength(1, 3)] public StaticLenProp SL { get; init; } = new();
        [ValidateLength(1, 3)] public StaticCountProp SC { get; init; } = new();
        [ValidateLength(1, 3)] public GenStaticLenProp<int> GSL { get; init; } = new();
        [ValidateLength(1, 3)] public GenStaticCountProp<int> GSC { get; init; } = new();
        [ValidateLength(1, 3)] public ExplicitRoCol ERC { get; init; } = new();
        [ValidateLength(1, 3)] public ExplicitCol EC { get; init; } = new();
    }

    public sealed class AlphaResHandler : ICommandHandler<AlphaResCmd, Result<AlphaItem>> { public ValueTask<Result<AlphaItem>> Handle(AlphaResCmd c, CancellationToken ct) => new(Result<AlphaItem>.Success(new())); }
    public sealed class BetaResHandler : ICommandHandler<BetaResCmd, Result<BetaItem>> { public ValueTask<Result<BetaItem>> Handle(BetaResCmd c, CancellationToken ct) => new(Result<BetaItem>.Success(new())); }
    public sealed class AlphaCmdHandler : ICommandHandler<AlphaCmd, int> { public ValueTask<int> Handle(AlphaCmd c, CancellationToken ct) => new(1); }
    public sealed class BetaCmdHandler : ICommandHandler<BetaCmd, int> { public ValueTask<int> Handle(BetaCmd c, CancellationToken ct) => new(2); }

    public sealed record AlphaNotif(int X) : INotification, IEquatable<AlphaNotif>;
    public sealed class BetaNotif : INotification { }

    [CustomOrder.NotificationOrder]
    public sealed class AlphaNotifHandler : INotificationHandler<AlphaNotif>, IDisposable
    {
        public ValueTask Handle(AlphaNotif n, CancellationToken ct) => ValueTask.CompletedTask;
        public void Dispose() { }
    }
    public sealed class BetaNotifHandler : INotificationHandler<BetaNotif>, FakeMediatorNs.INotificationHandler<BetaNotif>
    {
        public ValueTask Handle(BetaNotif n, CancellationToken ct) => ValueTask.CompletedTask;
    }

    public sealed record AlphaStream : IStreamRequest<int>;
    public sealed record BetaStream : IStreamRequest<int>;
    public sealed class AlphaStreamHandler : IStreamRequestHandler<AlphaStream, int> { public async IAsyncEnumerable<int> Handle(AlphaStream r, CancellationToken ct) { yield return 1; await Task.CompletedTask; } }
    public sealed class BetaStreamHandler : IStreamRequestHandler<BetaStream, int> { public async IAsyncEnumerable<int> Handle(BetaStream r, CancellationToken ct) { yield return 2; await Task.CompletedTask; } }
}";
        var compilation = RoslynTestHelper.CreateCompilation(source, "OrderingAndConstraintsComp");
        var allTypes = new List<INamedTypeSymbol>();
        void Walk(INamespaceOrTypeSymbol c)
        {
            foreach (var t in c.GetTypeMembers()) { allTypes.Add(t); Walk(t); }
            if (c is INamespaceSymbol ns) foreach (var child in ns.GetNamespaceMembers()) Walk(child);
        }
        Walk(compilation.Assembly.GlobalNamespace);

        var model = MediatorModelBuilder.Build(compilation, allTypes, default);
        model.Should().NotBeNull();

        // Alphabetical ordering at equal depth across ALL collections
        model!.CommandHandlers.Select(h => h.RequestType).Should().BeInAscendingOrder(StringComparer.Ordinal);
        model.Notifications.Select(n => n.NotificationType).Should().BeInAscendingOrder(StringComparer.Ordinal);
        model.NotificationHandlers.Select(h => h.RequestType).Should().BeInAscendingOrder(StringComparer.Ordinal);
        model.StreamHandlers.Select(h => h.RequestType).Should().BeInAscendingOrder(StringComparer.Ordinal);
        model.AllBehaviors.Select(b => b.BehaviorType).Should().BeInAscendingOrder(StringComparer.Ordinal);
        model.ResultResponseTypes.Should().BeInAscendingOrder(StringComparer.Ordinal);

        string gen = DispatcherGenerator.Generate(model);
        // 1-arg behavior substitution & DualCtor new() constraint
        gen.Should().Contain("SingleParamBeh<global::TestApp.AlphaCmd>");
        gen.Should().Contain("DualCtorBeh<global::TestApp.AlphaCmd, int>");
        gen.Should().Contain("SingleNotifBeh<global::TestApp.AlphaNotif>");
        gen.Should().NotContain("SingleParamBeh<global::TestApp.BetaCmd>");
        gen.Should().NotContain("SingleNotifBeh<global::TestApp.BetaNotif>");

        // Static Length/Count ignored -> Enumerable.Count; Explicit IReadOnlyCollection/ICollection -> .Count
        gen.Should().Contain("global::System.Linq.Enumerable.Count(req.SL)");
        gen.Should().Contain("global::System.Linq.Enumerable.Count(req.SC)");
        gen.Should().Contain("global::System.Linq.Enumerable.Count(req.GSL)");
        gen.Should().Contain("global::System.Linq.Enumerable.Count(req.GSC)");
        gen.Should().Contain("req.ERC.Count");
        gen.Should().Contain("req.EC.Count");
    }

    [Fact]
    public async Task StaticMediatorCaptiveDependencyAnalyzer_DisposablePropertyStaticPropertyNoArgAttrAndInterfaceArg_EmitExactELM012()
    {
        string source = @"
using System;
using System.Threading;
using System.Threading.Tasks;
using EricksonLopez.Mediator;

namespace TestApp
{
    public record Cmd(int Id) : ICommand<int>;
    public sealed class DispDep : IDisposable { public void Dispose() { } }

    [AttributeUsage(AttributeTargets.Class)]
    public sealed class ServiceLifetimeAttribute : Attribute { }

    [ServiceLifetime]
    public sealed class NoArgLifetimeDep { }

    public interface IBadDispHandler : ICommandHandler<Cmd, int>, IDisposable { }

    public sealed class DispPropHandler : ICommandHandler<Cmd, int>
    {
        public DispDep DispProp => new();
        public ValueTask<int> Handle(Cmd c, CancellationToken ct) => new(1);
    }

    public sealed class CleanPropHandler : ICommandHandler<Cmd, int>
    {
        public CleanPropHandler(NoArgLifetimeDep ok) { }
        public static DispDep StaticProp => new();
        public ValueTask<int> Handle(Cmd c, CancellationToken ct) => new(1);
    }

    public static class Wire
    {
        private static IBadDispHandler GetOpaque() => null!;
        public static void Register()
        {
            StaticMediator.RegisterCommandHandler(new DispPropHandler());
            StaticMediator.RegisterCommandHandler(new CleanPropHandler(new NoArgLifetimeDep()));
            StaticMediator.RegisterCommandHandler(GetOpaque());
        }
    }
}";
        var compilation = RoslynTestHelper.CreateCompilation(source, "CaptivePropAndAttrComp");
        var diags = await RoslynTestHelper.RunAnalyzerAsync(compilation, new StaticMediatorCaptiveDependencyAnalyzer());
        diags.Should().NotContain(d => d.Id == "AD0001");
        var elm012 = diags.Where(d => d.Id == "ELM012").ToArray();
        elm012.Should().ContainSingle();
        elm012[0].GetMessage().Should().Contain("holds disposable member 'DispProp'");
    }

    [Fact]
    public async Task FinalMarginKills_QueryNotifCollisionsMultiContractDepthParamAttrAndInterfaceLocal_KillAllTargets()
    {
        string source = @"
using System;
using System.Threading;
using System.Threading.Tasks;
using EricksonLopez.Mediator;

namespace FakeMed
{
    public interface INotification { }
}

namespace Col_One
{
    public sealed record DupQry : IQuery<int>;
    public sealed class DupQryH : IQueryHandler<DupQry, int> { public ValueTask<int> Handle(DupQry q, CancellationToken ct) => new(1); }
    public sealed record DupNotif : INotification;
    public sealed class DupNotifH : INotificationHandler<DupNotif> { public ValueTask Handle(DupNotif n, CancellationToken ct) => ValueTask.CompletedTask; }
}

namespace Col.One
{
    public sealed record DupQry : IQuery<int>;
    public sealed class DupQryH : IQueryHandler<DupQry, int> { public ValueTask<int> Handle(DupQry q, CancellationToken ct) => new(2); }
    public sealed record DupNotif : INotification;
    public sealed class DupNotifH : INotificationHandler<DupNotif> { public ValueTask Handle(DupNotif n, CancellationToken ct) => ValueTask.CompletedTask; }
}

namespace MarginApp
{
    [AttributeUsage(AttributeTargets.Property | AttributeTargets.Parameter)]
    public sealed class TagAttrAttribute : Attribute { }

    public sealed record DoubleCmdBad : ICommand<int>, ICommand<string>;
    public sealed record DoubleQueryBad : IQuery<int>, IQuery<string>;

    public sealed record ParamAttrCmd(
        [property: TagAttr][ValidateNotNull] string DistinctAttr,
        [ValidateNotNull][property: ValidateNotNull] string SameAttr) : ICommand<int>;
    public sealed class ParamAttrCmdH : ICommandHandler<ParamAttrCmd, int> { public ValueTask<int> Handle(ParamAttrCmd c, CancellationToken ct) => new(1); }

    public class DepthBaseNotif : INotification { }
    [PublishStrategy(PublishStrategy.Parallel)]
    public class DepthDerivedNotif : DepthBaseNotif, IDisposable { public void Dispose() { } }
    public sealed class FakeNotifImpl : FakeMed.INotification { }

    public sealed class MultiNotifH : INotificationHandler<DepthBaseNotif>, INotificationHandler<DepthDerivedNotif>
    {
        public ValueTask Handle(DepthBaseNotif n, CancellationToken ct) => ValueTask.CompletedTask;
        public ValueTask Handle(DepthDerivedNotif n, CancellationToken ct) => ValueTask.CompletedTask;
    }

    public sealed record SimpleCmd : ICommand<int>;
    public interface IDispOnlyHandler : ICommandHandler<SimpleCmd, int>, IDisposable { }
    public sealed class CleanSimpleH : ICommandHandler<SimpleCmd, int> { public ValueTask<int> Handle(SimpleCmd c, CancellationToken ct) => new(0); }

    public static class Wire
    {
        private static IDispOnlyHandler MakeIface() => null!;
        public static void Reg()
        {
            IDispOnlyHandler localIface = MakeIface();
            StaticMediator.RegisterCommandHandler(localIface);
            StaticMediator.RegisterCommandHandler(new CleanSimpleH());
        }
    }
}";
        var compilation = RoslynTestHelper.CreateCompilation(source, "FinalMarginComp");
        RoslynTestHelper.RunMediatorGenerator(compilation, out var outputComp, out var genDiags);

        // Multi-contract ICommand<int>+ICommand<string> and IQuery<int>+IQuery<string>, and NO false ELM004 on MultiNotifH!
        genDiags.Should().ContainSingle(d => d.Id == "ELM004" && d.GetMessage().Contains("DoubleCmdBad"));
        genDiags.Should().ContainSingle(d => d.Id == "ELM004" && d.GetMessage().Contains("DoubleQueryBad"));
        genDiags.Should().NotContain(d => d.Id == "ELM004" && d.GetMessage().Contains("MultiNotifH"));
        genDiags.Where(d => d.Id == "ELM004").Should().OnlyContain(d => d.GetMessage().Contains("TResponse"));

        string generated = outputComp.SyntaxTrees
            .First(t => t.FilePath.EndsWith("GeneratedMediator.g.cs", StringComparison.Ordinal))
            .ToString();

        // Query & Notification collision safe names used across DispatcherGenerator
        generated.Should().Contain("Dispatch_Col_One_DupQry<");
        generated.Should().Contain("Dispatch_Col_One_DupQry_2<");
        generated.Should().Contain("DispatchNotification_Col_One_DupNotif(");
        generated.Should().Contain("DispatchNotification_Col_One_DupNotif_2(");
        generated.Should().Contain("Col_One_DupNotif_2NotificationNext");

        // Param vs Property attribute deduplication (both distinct and identical)
        generated.Should().Contain("if (req.DistinctAttr == null)");
        System.Text.RegularExpressions.Regex.Count(generated, @"if \(req\.SameAttr == null\)").Should().Be(1);

        // Depth sorting of NotificationHandlers (DepthDerivedNotif before DepthBaseNotif) & FakeNotif ignored
        generated.Should().NotContain("FakeNotifImpl");
        var model = MediatorModelBuilder.Build(compilation, new System.Collections.Generic.List<INamedTypeSymbol>
        {
            compilation.GetTypeByMetadataName("MarginApp.DepthBaseNotif")!,
            compilation.GetTypeByMetadataName("MarginApp.DepthDerivedNotif")!,
            compilation.GetTypeByMetadataName("MarginApp.MultiNotifH")!
        }, default);
        model.Should().NotBeNull();
        model!.NotificationHandlers[0].RequestType.Should().EndWith("DepthDerivedNotif");
        model.NotificationHandlers[1].RequestType.Should().EndWith("DepthBaseNotif");
        model.Notifications.Single(n => n.NotificationType.EndsWith("DepthDerivedNotif", StringComparison.Ordinal))
            .PublishStrategy.Should().Be("Parallel");

        // StaticMediatorCaptiveDependencyAnalyzer: local interface variable must NOT falsely trigger ELM012
        var captiveDiags = await RoslynTestHelper.RunAnalyzerAsync(compilation, new StaticMediatorCaptiveDependencyAnalyzer());
        captiveDiags.Should().NotContain(d => d.Id == "AD0001");
        captiveDiags.Where(d => d.Id == "ELM012").Should().BeEmpty();
    }
}
