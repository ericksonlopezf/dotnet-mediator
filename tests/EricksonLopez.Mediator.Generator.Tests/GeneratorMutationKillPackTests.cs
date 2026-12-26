// Copyright © Erickson Lopez. MIT License.
using System;
using System.Collections.Generic;
using System.Collections.Immutable;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Runtime.Loader;
using System.Threading;
using System.Threading.Tasks;
using AwesomeAssertions;
using EricksonLopez.Mediator.Generator.Analyzers;
using EricksonLopez.Result;
using EricksonLopez.Validation;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.Text;
using Microsoft.Extensions.DependencyInjection;
using Xunit;

namespace EricksonLopez.Mediator.Generator.Tests;

public class GeneratorMutationKillPackTests
{
    [Fact]
    public void DependencyInjectionGenerator_AlphabeticalOrderingExactBodiesAndContractGating_MatchesSpec()
    {
        var modelWithContracts = new MediatorModel(
            CommandHandlers: new EquatableArray<HandlerDefinition>(new[]
            {
                new HandlerDefinition("global::App.ZCmdH", "global::App.ZCmd", "global::EricksonLopez.Result.Result<global::App.ZRes>", EquatableArray<string>.Empty, "Scoped"),
                new HandlerDefinition("global::App.ACmdH", "global::App.ACmd", "global::EricksonLopez.Result.Result<global::App.ARes>", EquatableArray<string>.Empty, "Transient")
            }),
            QueryHandlers: new EquatableArray<HandlerDefinition>(new[]
            {
                new HandlerDefinition("global::App.ZQryH", "global::App.ZQry", "int", EquatableArray<string>.Empty, "Scoped"),
                new HandlerDefinition("global::App.AQryH", "global::App.AQry", "int", EquatableArray<string>.Empty, "Transient")
            }),
            NotificationHandlers: new EquatableArray<HandlerDefinition>(new[]
            {
                new HandlerDefinition("global::App.ZNotifH", "global::App.ZNotif", "void", EquatableArray<string>.Empty, "Singleton"),
                new HandlerDefinition("global::App.ANotifH", "global::App.ANotif", "void", EquatableArray<string>.Empty, "Transient")
            }),
            Notifications: EquatableArray<NotificationDefinition>.Empty,
            StreamHandlers: new EquatableArray<HandlerDefinition>(new[]
            {
                new HandlerDefinition("global::App.ZStrH", "global::App.ZStr", "int", EquatableArray<string>.Empty, "Transient"),
                new HandlerDefinition("global::App.AStrH", "global::App.AStr", "int", EquatableArray<string>.Empty, "Scoped")
            }),
            AllBehaviors: new EquatableArray<BehaviorDefinition>(new[]
            {
                new BehaviorDefinition("global::App.ZBeh", "Transient"),
                new BehaviorDefinition("global::App.ABeh", "Scoped")
            }),
            ResultResponseTypes: new EquatableArray<string>(new[]
            {
                "global::EricksonLopez.Result.Result<global::App.ZRes>",
                "global::EricksonLopez.Result.Result<global::App.ARes>"
            }),
            HasResultFactoryContract: true,
            HasValidationFailureFactoryContract: true);

        string di = DependencyInjectionGenerator.Generate(modelWithContracts);

        // Verify strict alphabetical ordering across all service categories
        di.IndexOf("TryAddTransient<global::App.ACmdH>()", StringComparison.Ordinal)
            .Should().BeLessThan(di.IndexOf("TryAddScoped<global::App.ZCmdH>()", StringComparison.Ordinal));
        di.IndexOf("TryAddTransient<global::App.AQryH>()", StringComparison.Ordinal)
            .Should().BeLessThan(di.IndexOf("TryAddScoped<global::App.ZQryH>()", StringComparison.Ordinal));
        di.IndexOf("TryAddTransient<global::App.ANotifH>()", StringComparison.Ordinal)
            .Should().BeLessThan(di.IndexOf("TryAddSingleton<global::App.ZNotifH>()", StringComparison.Ordinal));
        di.IndexOf("TryAddScoped<global::App.AStrH>()", StringComparison.Ordinal)
            .Should().BeLessThan(di.IndexOf("TryAddTransient<global::App.ZStrH>()", StringComparison.Ordinal));
        di.IndexOf("TryAddScoped<global::App.ABeh>()", StringComparison.Ordinal)
            .Should().BeLessThan(di.IndexOf("TryAddTransient<global::App.ZBeh>()", StringComparison.Ordinal));

        string aResultReg = "TryAddSingleton<global::EricksonLopez.Mediator.Result.IResultFactory<global::EricksonLopez.Result.Result<global::App.ARes>>, ResultFactory_EricksonLopez_Result_Result_global__App_ARes_>()";
        string zResultReg = "TryAddSingleton<global::EricksonLopez.Mediator.Result.IResultFactory<global::EricksonLopez.Result.Result<global::App.ZRes>>, ResultFactory_EricksonLopez_Result_Result_global__App_ZRes_>()";
        di.Should().Contain(aResultReg);
        di.Should().Contain(zResultReg);
        di.IndexOf(aResultReg, StringComparison.Ordinal).Should().BeLessThan(di.IndexOf(zResultReg, StringComparison.Ordinal));

        string aValReg = "TryAddSingleton<global::EricksonLopez.Validation.IValidationFailureFactory<global::EricksonLopez.Result.Result<global::App.ARes>>, ValidationFailureFactory_EricksonLopez_Result_Result_global__App_ARes_>()";
        string zValReg = "TryAddSingleton<global::EricksonLopez.Validation.IValidationFailureFactory<global::EricksonLopez.Result.Result<global::App.ZRes>>, ValidationFailureFactory_EricksonLopez_Result_Result_global__App_ZRes_>()";
        di.Should().Contain(aValReg);
        di.Should().Contain(zValReg);
        di.IndexOf(aValReg, StringComparison.Ordinal).Should().BeLessThan(di.IndexOf(zValReg, StringComparison.Ordinal));

        // Verify exact generated factory lines (kills DependencyInjectionGenerator L101..L160)
        di.Should().Contain("internal sealed class ResultFactory_EricksonLopez_Result_Result_global__App_ARes_ : global::EricksonLopez.Mediator.Result.IResultFactory<global::EricksonLopez.Result.Result<global::App.ARes>>");
        di.Should().Contain("public global::EricksonLopez.Result.Result<global::App.ARes> CreateFailure(global::EricksonLopez.Result.Error error)");
        di.Should().Contain("return global::EricksonLopez.Result.Result<global::App.ARes>.Failure(error);");

        di.Should().Contain("[global::System.Diagnostics.CodeAnalysis.ExcludeFromCodeCoverage]");
        di.Should().Contain("internal sealed class ValidationFailureFactory_EricksonLopez_Result_Result_global__App_ARes_ : global::EricksonLopez.Validation.IValidationFailureFactory<global::EricksonLopez.Result.Result<global::App.ARes>>");
        di.Should().Contain("public global::EricksonLopez.Result.Result<global::App.ARes> CreateFailure(global::EricksonLopez.Validation.ValidationResult validationResult)");
        di.Should().Contain("var failures = validationResult.Failures;");
        di.Should().Contain("var innerErrors = new global::EricksonLopez.Result.Error[failures.Count];");
        di.Should().Contain("var errorCode = failure.ErrorCode is { Length: > 0 } code && !string.IsNullOrWhiteSpace(code)");
        di.Should().Contain("? \"Validation.Model\"");
        di.Should().Contain(": $\"Validation.{failure.PropertyName}\";");
        di.Should().Contain("var builder = global::EricksonLopez.Result.Error.Create(errorCode, failure.ErrorMessage)");
        di.Should().Contain(".WithType(global::EricksonLopez.Result.ErrorType.Validation)");
        di.Should().Contain(".WithSeverity(global::EricksonLopez.Result.ErrorSeverity.Error)");
        di.Should().Contain(".WithMetadata(\"propertyName\", failure.PropertyName);");
        di.Should().Contain("innerErrors[i] = builder.Build();");
        di.Should().Contain("\"Validation.Failed\",");
        di.Should().Contain("$\"{failures.Count} validation error(s) occurred.\")");
        di.Should().Contain(".WithSeverity(global::EricksonLopez.Result.ErrorSeverity.Warning)");
        di.Should().Contain(".WithInnerErrors(innerErrors)");
        di.Should().Contain(".Build();");
        di.Should().Contain("return global::EricksonLopez.Result.Result<global::App.ARes>.Failure(error);");

        // Verify exact class ordering in generated factories
        di.IndexOf("internal sealed class ResultFactory_EricksonLopez_Result_Result_global__App_ARes_", StringComparison.Ordinal)
            .Should().BeLessThan(di.IndexOf("internal sealed class ResultFactory_EricksonLopez_Result_Result_global__App_ZRes_", StringComparison.Ordinal));
        di.IndexOf("internal sealed class ValidationFailureFactory_EricksonLopez_Result_Result_global__App_ARes_", StringComparison.Ordinal)
            .Should().BeLessThan(di.IndexOf("internal sealed class ValidationFailureFactory_EricksonLopez_Result_Result_global__App_ZRes_", StringComparison.Ordinal));

        // Verify non-global:: prefix & punctuation sanitization
        var nonGlobalModel = modelWithContracts with
        {
            ResultResponseTypes = new EquatableArray<string>(new[] { "App.Outer+Inner:Alias<int[], string>" })
        };
        string nonGlobalDi = DependencyInjectionGenerator.Generate(nonGlobalModel);
        nonGlobalDi.Should().Contain("ResultFactory_App_Outer_Inner_Alias_int___string_");

        // Verify gating when contracts present but ResultResponseTypes is empty, and when ValidationFailureFactoryContract is false
        var emptyResultsModel = modelWithContracts with { ResultResponseTypes = EquatableArray<string>.Empty };
        string emptyResultsDi = DependencyInjectionGenerator.Generate(emptyResultsModel);
        emptyResultsDi.Should().NotContain("IResultFactory");
        emptyResultsDi.Should().NotContain("IValidationFailureFactory");
        emptyResultsDi.Should().NotContain("ResultFactory_");
        emptyResultsDi.Should().NotContain("ValidationFailureFactory_");

        var noValidationFactoryModel = modelWithContracts with { HasValidationFailureFactoryContract = false };
        string noValidationFactoryDi = DependencyInjectionGenerator.Generate(noValidationFactoryModel);
        noValidationFactoryDi.Should().Contain("IResultFactory");
        noValidationFactoryDi.Should().NotContain("IValidationFailureFactory");
        noValidationFactoryDi.Should().NotContain("ValidationFailureFactory_");
    }

    [Fact]
    public void DispatcherGenerator_ExactHeadersSwitchBoundariesEscapesAndRuntimeMergeLines_MatchesSpec()
    {
        // Exactly 500 commands & 500 queries must NOT emit TryDispatch*Chunk_0 (kills >= MaxSwitchChunkSize)
        var cmds500 = Enumerable.Range(0, 500)
            .Select(i => new HandlerDefinition($"global::Test.CH{i}", $"global::Test.C{i}", "int", EquatableArray<string>.Empty, "Transient", RequestSafeName: $"C{i}"))
            .ToArray();
        var qrys500 = Enumerable.Range(0, 500)
            .Select(i => new HandlerDefinition($"global::Test.QH{i}", $"global::Test.Q{i}", "int", EquatableArray<string>.Empty, "Transient", RequestSafeName: $"Q{i}"))
            .ToArray();

        var model500 = new MediatorModel(
            new EquatableArray<HandlerDefinition>(cmds500),
            new EquatableArray<HandlerDefinition>(qrys500),
            EquatableArray<HandlerDefinition>.Empty,
            EquatableArray<NotificationDefinition>.Empty,
            EquatableArray<HandlerDefinition>.Empty,
            EquatableArray<BehaviorDefinition>.Empty,
            EquatableArray<string>.Empty);

        string code500 = DispatcherGenerator.Generate(model500);
        code500.Should().NotContain("TryDispatchCommandChunk_0");
        code500.Should().NotContain("TryDispatchQueryChunk_0");

        // Exactly 501 commands & 501 queries MUST emit Chunk_0 (500) and Chunk_1 (1)
        var cmds501 = cmds500.Append(new HandlerDefinition("global::Test.CH500", "global::Test.C500", "int", EquatableArray<string>.Empty, "Transient", RequestSafeName: "C500")).ToArray();
        var qrys501 = qrys500.Append(new HandlerDefinition("global::Test.QH500", "global::Test.Q500", "int", EquatableArray<string>.Empty, "Transient", RequestSafeName: "Q500")).ToArray();
        var model501 = model500 with
        {
            CommandHandlers = new EquatableArray<HandlerDefinition>(cmds501),
            QueryHandlers = new EquatableArray<HandlerDefinition>(qrys501)
        };
        string code501 = DispatcherGenerator.Generate(model501);
        code501.Should().Contain("TryDispatchCommandChunk_0");
        code501.Should().Contain("TryDispatchCommandChunk_1");
        code501.Should().NotContain("TryDispatchCommandChunk_2");
        code501.Should().Contain("TryDispatchQueryChunk_0");
        code501.Should().Contain("TryDispatchQueryChunk_1");
        code501.Should().NotContain("TryDispatchQueryChunk_2");

        // Escapes (\r, \n, \t), headers, static dispatch lines, runtime merge lines, empty Parallel notification
        var escapeVal = new EquatableArray<PropertyValidation>(new[]
        {
            new PropertyValidation("Code", "string", "Regex", "Bad\r\n\t\"val\"\\", 0, 0, 0, 0, "^[a-z]+$")
        });
        var behCmd = new HandlerDefinition("global::Test.BH", "global::Test.BC", "int", new EquatableArray<string>(new[] { "global::Test.B1" }), "Transient", escapeVal, "BC");
        var behQry = new HandlerDefinition("global::Test.BQH", "global::Test.BQ", "int", EquatableArray<string>.Empty, "Transient", RequestSafeName: "BQ");
        var emptyParallelNotif = new NotificationDefinition("global::Test.EmptyP", EquatableArray<string>.Empty, "Parallel", EquatableArray<HandlerDefinition>.Empty, "EmptyP");
        var fullModel = new MediatorModel(
            new EquatableArray<HandlerDefinition>(new[] { behCmd }),
            new EquatableArray<HandlerDefinition>(new[] { behQry }),
            EquatableArray<HandlerDefinition>.Empty,
            new EquatableArray<NotificationDefinition>(new[] { emptyParallelNotif }),
            new EquatableArray<HandlerDefinition>(new[] { new HandlerDefinition("global::Test.SH", "global::Test.SR", "int", EquatableArray<string>.Empty, "Transient", RequestSafeName: "SR") }),
            EquatableArray<BehaviorDefinition>.Empty,
            EquatableArray<string>.Empty);

        string gen = DispatcherGenerator.Generate(fullModel);
        gen.Should().Contain("#nullable enable");
        gen.Should().Contain("#pragma warning disable 1591");
        gen.Should().Contain("[global::System.CodeDom.Compiler.GeneratedCode(\"EricksonLopez.Mediator.Generator\", \"2.0.0\")]");
        gen.Should().Contain("[global::System.Runtime.CompilerServices.CompilerGenerated]");
        gen.Should().Contain("ref var typedCmd = ref global::System.Runtime.CompilerServices.Unsafe.As<TCommand, global::Test.BC>(ref command);");
        gen.Should().Contain("if (typeof(TQuery) == typeof(global::Test.BQ))");
        gen.Should().Contain("ref var typedQuery = ref global::System.Runtime.CompilerServices.Unsafe.As<TQuery, global::Test.BQ>(ref query);");
        gen.Should().Contain("return Dispatch_BQ<TResponse>(typedQuery, cancellationToken);");
        gen.Should().Contain("await handler.Handle(notification, cancellationToken).ConfigureAwait(false);");
        gen.Should().Contain("var handler = _serviceProvider.GetRequiredService<global::Test.SH>();");
        gen.Should().Contain("return Unsafe.As<IAsyncEnumerable<int>, IAsyncEnumerable<TResponse>>(ref result);");
        gen.Should().Contain("Bad\\r\\n\\t\\\"val\\\"\\\\");
        gen.Should().Contain("s_attributedTypes_BC");
        gen.Should().NotContain("s_attributedTypes_BQ");
        gen.Should().Contain("if (!global::System.Runtime.CompilerServices.RuntimeFeature.IsDynamicCodeSupported");
        gen.Should().Contain("return aotServices is IPipelineBehavior<TRequest, TResponse>[] aotArray ? aotArray : global::System.Linq.Enumerable.ToArray(aotServices);");
        gen.Should().Contain("return global::System.Array.Empty<IPipelineBehavior<TRequest, TResponse>>();");
        gen.Should().Contain("if (allAttributedPresent)");
        gen.Should().Contain("if (insertIndex >= 0)");
        gen.Should().Contain("merged.Insert(insertIndex, resolved);");
        gen.Should().Contain("else\r\n                {\r\n                    merged.Add(resolved);".Replace("\r\n", Environment.NewLine))
            .And.Contain("merged.Add(resolved);");
        gen.Should().Contain("return;\r\n        }".Replace("\r\n", Environment.NewLine));
    }

    [Fact]
    public void DiagnosticInfo_PragmaSuppressionAndSourceLocationReconstitution_WorksWithMediatorGenerator()
    {
        string unsuppressedSource = @"
namespace TestApp
{
    public class OpenGenHandler<T> : EricksonLopez.Mediator.ICommandHandler<TestApp.MyCmd, int>
    {
        public System.Threading.Tasks.ValueTask<int> Handle(TestApp.MyCmd r, System.Threading.CancellationToken ct) => new(1);
    }
    public record MyCmd : EricksonLopez.Mediator.ICommand<int>;
    public class MyCmdHandler : EricksonLopez.Mediator.ICommandHandler<MyCmd, int>
    {
        public System.Threading.Tasks.ValueTask<int> Handle(MyCmd r, System.Threading.CancellationToken ct) => new(1);
    }
}";
        var unsuppressedComp = RoslynTestHelper.CreateCompilation(unsuppressedSource, "DiagLocUnsuppressed");
        RoslynTestHelper.RunMediatorGenerator(unsuppressedComp, out _, out var diags);
        var elm005 = diags.Single(d => d.Id == "ELM005");
        elm005.Location.IsInSource.Should().BeTrue();
        elm005.Location.SourceTree.Should().NotBeNull();
        elm005.Location.GetLineSpan().Path.Should().NotBeNull();

        string suppressedSource = @"
#pragma warning disable ELM005
" + unsuppressedSource;
        var suppressedComp = RoslynTestHelper.CreateCompilation(suppressedSource, "DiagLocSuppressed");
        RoslynTestHelper.RunMediatorGenerator(suppressedComp, out _, out var suppressedDiags);
        suppressedDiags.Where(d => d.Id == "ELM005" && !d.IsSuppressed).Should().BeEmpty();
    }

    [Fact]
    public void EquatableArray_NullArrayEmptyToArrayAndNullElementHashCode_WorkSafely()
    {
        var fromNull = new EquatableArray<string>(null!);
        fromNull.Count.Should().Be(0);
        fromNull.ToArray().Should().BeEmpty();
        fromNull.Equals(default(EquatableArray<string>)).Should().BeTrue();
        fromNull.GetHashCode().Should().Be(0);

        EquatableArray<string> emptyProp = EquatableArray<string>.Empty;
        emptyProp.ToArray().Should().BeEmpty();

        var withNullItem = new EquatableArray<string?>(new[] { "a", null, "b" });
        var sameWithNullItem = new EquatableArray<string?>(new[] { "a", null, "b" });
        withNullItem.Equals(sameWithNullItem).Should().BeTrue();
        withNullItem.GetHashCode().Should().Be(sameWithNullItem.GetHashCode());
        withNullItem.Equals((object)sameWithNullItem).Should().BeTrue();
        withNullItem.Equals((object)"not-an-array").Should().BeFalse();
    }

    [Fact]
    public void MediatorModelBuilder_DepthSortingContractGatingExplicitBuildAndCollections_BehavesDeterministically()
    {
        string source = @"
using System;
using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;
using EricksonLopez.Mediator;
using EricksonLopez.Result;

namespace TestApp
{
    public class BaseMsg { }
    public record DerivedCmd : ICommand<Result<int>>;
    public record BaseQuery : IQuery<int>;
    public record AlphaQuery : BaseQuery;
    public record BetaQuery : IQuery<int>;
    public record BaseNotif : INotification;
    public record DerivedNotif : BaseNotif;
    public record BaseStream : IStreamRequest<int>;
    public record DerivedStream : BaseStream;

    public class CustomQueueType { }
    public class CustomListType { }
    public class CustomSetType { }
    public class CustomCollectionType { }
    public class CustomDictionaryType { }
    public class CustomGenericCount<T> { public int Count => 0; }
    public sealed class ValidatedBagCmd : ICommand<int>
    {
        [ValidateNotEmpty] public Guid Id { get; init; }
        [ValidateNotEmpty] public Guid? OptionalId { get; init; }
        [ValidateLength(1, 5)] public CustomQueueType Q { get; init; } = new();
        [ValidateLength(1, 5)] public CustomListType L { get; init; } = new();
        [ValidateLength(1, 5)] public CustomSetType S { get; init; } = new();
        [ValidateLength(1, 5)] public CustomCollectionType C { get; init; } = new();
        [ValidateLength(1, 5)] public CustomDictionaryType D { get; init; } = new();
        [ValidateLength(1, 5)] public IReadOnlyCollection<int> Ro { get; init; } = Array.Empty<int>();
        [ValidateLength(1, 5)] public CustomGenericCount<string> Gc { get; init; } = new();
    }

    public sealed class BadMultiContract : ICommand<int>, IQuery<int> { }
    public sealed class BadDoubleStream : IStreamRequest<int>, IStreamRequest<string> { }

    public sealed class DerivedCmdHandler : ICommandHandler<DerivedCmd, Result<int>> { public ValueTask<Result<int>> Handle(DerivedCmd c, CancellationToken ct) => new(Result<int>.Success(1)); }
    public sealed class BaseQueryHandler : IQueryHandler<BaseQuery, int> { public ValueTask<int> Handle(BaseQuery q, CancellationToken ct) => new(0); }
    public sealed class AlphaQueryHandler : IQueryHandler<AlphaQuery, int> { public ValueTask<int> Handle(AlphaQuery q, CancellationToken ct) => new(1); }
    public sealed class BetaQueryHandler : IQueryHandler<BetaQuery, int> { public ValueTask<int> Handle(BetaQuery q, CancellationToken ct) => new(2); }
    public sealed class BaseNotifHandler : INotificationHandler<BaseNotif> { public ValueTask Handle(BaseNotif n, CancellationToken ct) => ValueTask.CompletedTask; }
    public sealed class DerivedNotifHandler : INotificationHandler<DerivedNotif> { public ValueTask Handle(DerivedNotif n, CancellationToken ct) => ValueTask.CompletedTask; }
    public sealed class BaseStreamHandler : IStreamRequestHandler<BaseStream, int> { public async IAsyncEnumerable<int> Handle(BaseStream r, CancellationToken ct) { yield return 1; await Task.CompletedTask; } }
    public sealed class DerivedStreamHandler : IStreamRequestHandler<DerivedStream, int> { public async IAsyncEnumerable<int> Handle(DerivedStream r, CancellationToken ct) { yield return 2; await Task.CompletedTask; } }
    public sealed class ValidatedBagHandler : ICommandHandler<ValidatedBagCmd, int> { public ValueTask<int> Handle(ValidatedBagCmd c, CancellationToken ct) => new(0); }
}";

        // 1. Missing EricksonLopez.Validation reference -> HasValidationFailureFactoryContract == false
        var noValidationRefs = new[]
        {
            MetadataReference.CreateFromFile(typeof(object).Assembly.Location),
            MetadataReference.CreateFromFile(typeof(ValueTask<>).Assembly.Location),
            MetadataReference.CreateFromFile(typeof(IMediator).Assembly.Location),
            MetadataReference.CreateFromFile(typeof(Result<>).Assembly.Location),
            MetadataReference.CreateFromFile(typeof(EricksonLopez.Mediator.Result.IResultFactory<>).Assembly.Location),
            MetadataReference.CreateFromFile(Assembly.Load("System.Runtime").Location),
            MetadataReference.CreateFromFile(Assembly.Load("System.Collections").Location)
        };
        var compWithoutValidation = CSharpCompilation.Create(
            "NoValidationComp",
            new[] { CSharpSyntaxTree.ParseText(source) },
            noValidationRefs,
            new CSharpCompilationOptions(OutputKind.DynamicallyLinkedLibrary));

        var validSourceTypes = new List<INamedTypeSymbol>();
        void Collect(INamespaceOrTypeSymbol container)
        {
            foreach (var t in container.GetTypeMembers())
            {
                if (!t.Name.StartsWith("Bad", StringComparison.Ordinal))
                {
                    validSourceTypes.Add(t);
                }
                Collect(t);
            }
            if (container is INamespaceSymbol ns)
            {
                foreach (var childNs in ns.GetNamespaceMembers()) Collect(childNs);
            }
        }
        Collect(compWithoutValidation.Assembly.GlobalNamespace);

        var modelNoVal = MediatorModelBuilder.Build(compWithoutValidation, validSourceTypes, default);
        modelNoVal.Should().NotBeNull();
        modelNoVal!.HasResultFactoryContract.Should().BeTrue();
        modelNoVal.HasValidationFailureFactoryContract.Should().BeFalse();

        // Verify depth + alphabetical sorting
        modelNoVal.QueryHandlers[0].RequestType.Should().EndWith("AlphaQuery");
        modelNoVal.QueryHandlers[1].RequestType.Should().EndWith("BaseQuery");
        modelNoVal.QueryHandlers[2].RequestType.Should().EndWith("BetaQuery");
        modelNoVal.Notifications[0].NotificationType.Should().EndWith("DerivedNotif");
        modelNoVal.Notifications[1].NotificationType.Should().EndWith("BaseNotif");
        modelNoVal.StreamHandlers[0].RequestType.Should().EndWith("DerivedStream");
        modelNoVal.StreamHandlers[1].RequestType.Should().EndWith("BaseStream");

        // Verify Validation codegen for Guid / Guid? and HasCount types
        string gen = DispatcherGenerator.Generate(modelNoVal);
        gen.Should().Contain("req.Id == global::Guid.Empty");
        gen.Should().Contain("req.OptionalId == global::Guid.Empty");
        gen.Should().Contain("req.Q.Count");
        gen.Should().Contain("req.L.Count");
        gen.Should().Contain("req.S.Count");
        gen.Should().Contain("req.C.Count");
        gen.Should().Contain("req.D.Count");
        gen.Should().Contain("req.Ro.Count");
        gen.Should().Contain("req.Gc.Count");

        // Multi-contract diagnostic assertions via MediatorSourceGenerator
        RoslynTestHelper.RunMediatorGenerator(compWithoutValidation, out _, out var genDiags);
        genDiags.Should().Contain(d => d.Id == "ELM004");

        // 2. With EricksonLopez.Validation reference -> HasValidationFailureFactoryContract == true
        var compWithValidation = compWithoutValidation.AddReferences(
            MetadataReference.CreateFromFile(typeof(IValidationFailureFactory<>).Assembly.Location));
        RoslynTestHelper.RunMediatorGenerator(compWithValidation, out var outWithVal, out _);
        string diWithVal = outWithVal.SyntaxTrees.First(t => t.FilePath.EndsWith("GeneratedMediatorExtensions.g.cs", StringComparison.Ordinal)).ToString();
        diWithVal.Should().Contain("IValidationFailureFactory");

        // 3. Explicit types subset via public Build(Compilation, List<INamedTypeSymbol>, SourceProductionContext)
        var alphaSym = compWithValidation.GetTypeByMetadataName("TestApp.AlphaQuery")!;
        var alphaHandlerSym = compWithValidation.GetTypeByMetadataName("TestApp.AlphaQueryHandler")!;
        var explicitModel = MediatorModelBuilder.Build(compWithValidation, new List<INamedTypeSymbol> { alphaSym, alphaHandlerSym }, default);
        explicitModel.Should().NotBeNull();
        explicitModel!.HasValidationFailureFactoryContract.Should().BeTrue();
        explicitModel.QueryHandlers.Should().ContainSingle(h => h.RequestType.EndsWith("AlphaQuery", StringComparison.Ordinal));
    }

    [Fact]
    public async Task ImmutabilityAndParityAnalyzers_NonMediatorNamespaceCustomCollectionsAndInvalidArgCounts_IgnoredCleanly()
    {
        string source = @"
using System;
using System.Collections.Generic;

[assembly: EricksonLopez.Mediator.UseGlobalBehavior(typeof(OtherApp.ValidBeh<,>), 1)]

namespace OtherApp
{
    public interface ICommand<T> { }
    public class List<T> { }
    public class ForeignCommand : ICommand<int>
    {
        public int MutableProp { get; set; }
    }

    public class MediatorAutoPropCmd : EricksonLopez.Mediator.ICommand<int>
    {
        public int ImmutableInitProp { get; init; }
        public List<int> CustomNonSystemList { get; init; } = new();
    }

    public class ValidBeh<TReq, TRes> : EricksonLopez.Mediator.IPipelineBehavior<TReq, TRes> where TReq : notnull
    {
        public System.Threading.Tasks.ValueTask<TRes> Handle<TNext>(TReq r, TNext n, System.Threading.CancellationToken ct)
            where TNext : struct, EricksonLopez.Mediator.INext<TRes> => n.Invoke(r, ct);
    }

    public static class InvalidCalls
    {
        public static void TryAddEnumerable() { }
        public static void TryAddEnumerable(object a, object b) { }
        public static void AddTransient(Type a) { }
        public static void Run()
        {
            TryAddEnumerable();
            TryAddEnumerable(new object(), new object());
            AddTransient(typeof(ValidBeh<,>));
        }
    }
}";
        var compilation = RoslynTestHelper.CreateCompilation(source, "ForeignNsComp");
        var immDiags = await RoslynTestHelper.RunAnalyzerAsync(compilation, new ImmutabilityAnalyzer());
        immDiags.Where(d => d.Id == "ELM013").Should().BeEmpty();

        var parityDiags = await RoslynTestHelper.RunAnalyzerAsync(compilation, new PipelineRegistrationParityAnalyzer());
        parityDiags.Where(d => d.Id == "ELM014").Should().BeEmpty();
    }
}
