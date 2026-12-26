// Copyright © Erickson Lopez. MIT License.
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Text.RegularExpressions;
using System.Threading;
using System.Threading.Tasks;
using EricksonLopez.Mediator;
using EricksonLopez.Result;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.Extensions.DependencyInjection;
using Xunit;

namespace EricksonLopez.Mediator.Generator.Tests;

/// <summary>
/// Adversarial challenger test suite verifying REM-01 (nested struct identifier collisions)
/// and REM-10 (deterministic generation, StringComparer.Ordinal sorting, and ResultFactory stability).
/// </summary>
public class AdversarialRem01Rem10Tests
{
    private static Compilation CreateCompilation(string source, string assemblyName = "AdversarialComp", IEnumerable<MetadataReference>? extraReferences = null)
    {
        var refs = new List<MetadataReference>
        {
            MetadataReference.CreateFromFile(typeof(IServiceCollection).Assembly.Location),
            MetadataReference.CreateFromFile(typeof(ServiceProvider).Assembly.Location)
        };
        if (extraReferences != null)
        {
            refs.AddRange(extraReferences);
        }
        return RoslynTestHelper.CreateCompilation(source, assemblyName, refs);
    }

    #region REM-01: Nested Struct Identifier Collisions

    [Fact]
    public async Task Rem01_NestedCommandsWithIdenticalLeafNames_EmitCollisionFreeStructs_AndExecuteCleanly()
    {
        // ARRANGE: ModuleA.Command and ModuleB.Command in same namespace ShopApp.Features
        string source = @"
namespace ShopApp.Features
{
    public static class ModuleA
    {
        public sealed record Command(int Value) : ICommand<int>;

        public sealed class Handler : ICommandHandler<Command, int>
        {
            public ValueTask<int> Handle(Command command, CancellationToken ct) => new(command.Value * 10);
        }
    }

    public static class ModuleB
    {
        public sealed record Command(int Value) : ICommand<int>;

        public sealed class Handler : ICommandHandler<Command, int>
        {
            public ValueTask<int> Handle(Command command, CancellationToken ct) => new(command.Value * 20);
        }
    }
}
";

        var compilation = CreateCompilation(source, "Rem01FeatureSliceCollisionAssembly");

        // ACT
        RoslynTestHelper.RunMediatorGenerator(compilation, out var outputCompilation, out var generatorDiagnostics);

        // ASSERT: Generator diagnostics must be empty
        Assert.Empty(generatorDiagnostics.Where(d => d.Severity == DiagnosticSeverity.Error));

        var mediatorTree = outputCompilation.SyntaxTrees.FirstOrDefault(t => t.FilePath.Contains("GeneratedMediator.g.cs"));
        Assert.NotNull(mediatorTree);
        var mediatorSource = mediatorTree.ToString();

        // Distinct struct names must be emitted incorporating enclosing type names (ModuleA and ModuleB)
        Assert.Contains("struct ShopApp_Features_ModuleA_CommandHandlerNext", mediatorSource);
        Assert.Contains("struct ShopApp_Features_ModuleB_CommandHandlerNext", mediatorSource);

        // Must NOT emit ambiguous un-nested struct
        Assert.DoesNotContain("struct ShopApp_Features_CommandHandlerNext", mediatorSource);

        // Monomorphized dispatch helper methods must also be distinct
        Assert.Contains("Dispatch_ShopApp_Features_ModuleA_Command", mediatorSource);
        Assert.Contains("Dispatch_ShopApp_Features_ModuleB_Command", mediatorSource);

        // Compilation emit must succeed with 0 errors (NO CS0101 duplicate struct or CS0111 duplicate member)
        using var peStream = new MemoryStream();
        var emitResult = outputCompilation.Emit(peStream);
        Assert.True(emitResult.Success, "Compilation emit failed with diagnostics: " +
            string.Join("\n", emitResult.Diagnostics.Where(d => d.Severity == DiagnosticSeverity.Error)));

        // End-to-end execution: Load assembly into collectible ALC, build DI, and invoke both commands
        peStream.Seek(0, SeekOrigin.Begin);
        var assembly = RoslynTestHelper.LoadCollectibleAssembly(peStream.ToArray(), out var alc);
        try
        {
            var services = new ServiceCollection();
            var extType = assembly.GetType("Microsoft.Extensions.DependencyInjection.GeneratedMediatorExtensions")!;
            extType.GetMethod("AddEricksonLopezMediator")!.Invoke(null, new object[] { services, ServiceLifetime.Scoped });
            using var provider = services.BuildServiceProvider();
            var mediator = provider.GetRequiredService<IMediator>();

            var cmdAType = assembly.GetType("ShopApp.Features.ModuleA+Command")!;
            var cmdBType = assembly.GetType("ShopApp.Features.ModuleB+Command")!;

            var cmdA = (ICommand<int>)Activator.CreateInstance(cmdAType, 5)!;
            var cmdB = (ICommand<int>)Activator.CreateInstance(cmdBType, 5)!;

            var resultA = await mediator.Send(cmdA);
            var resultB = await mediator.Send(cmdB);

            Assert.Equal(50, resultA);
            Assert.Equal(100, resultB);
        }
        finally
        {
            alc.Unload();
        }
    }

    [Fact]
    public void Rem01_MultiLevelNesting_TraversesAncestorsInTopToBottomOrder()
    {
        // ARRANGE: 3 levels of nesting: Outer.Middle1.Inner.Command vs Outer.Middle2.Inner.Command
        string source = @"
namespace DeepApp
{
    public static class Outer
    {
        public static class Middle1
        {
            public static class Inner
            {
                public sealed record Command(int V) : ICommand<int>;
                public sealed class Handler : ICommandHandler<Command, int>
                {
                    public ValueTask<int> Handle(Command c, CancellationToken ct) => new(c.V + 1);
                }
            }
        }

        public static class Middle2
        {
            public static class Inner
            {
                public sealed record Command(int V) : ICommand<int>;
                public sealed class Handler : ICommandHandler<Command, int>
                {
                    public ValueTask<int> Handle(Command c, CancellationToken ct) => new(c.V + 2);
                }
            }
        }
    }
}
";

        var compilation = CreateCompilation(source, "Rem01MultiLevelNestingAssembly");

        // ACT
        RoslynTestHelper.RunMediatorGenerator(compilation, out var outputCompilation, out var generatorDiagnostics);
        Assert.Empty(generatorDiagnostics.Where(d => d.Severity == DiagnosticSeverity.Error));

        var mediatorTree = outputCompilation.SyntaxTrees.FirstOrDefault(t => t.FilePath.Contains("GeneratedMediator.g.cs"));
        Assert.NotNull(mediatorTree);
        var mediatorSource = mediatorTree.ToString();

        // Stack traversal must push outer ancestors and pop them so top-to-bottom order is preserved
        Assert.Contains("DeepApp_Outer_Middle1_Inner_Command", mediatorSource);
        Assert.Contains("DeepApp_Outer_Middle2_Inner_Command", mediatorSource);

        using var peStream = new MemoryStream();
        var emitResult = outputCompilation.Emit(peStream);
        Assert.True(emitResult.Success, "Compilation emit failed: " +
            string.Join("\n", emitResult.Diagnostics.Where(d => d.Severity == DiagnosticSeverity.Error)));
    }

    [Fact]
    public void Rem01_NestedQueriesAndNotifications_EmitUniqueStructsWithoutCollision()
    {
        // ARRANGE: Nested queries and nested notifications with identical leaf names
        string source = @"
namespace SliceApp
{
    public static class SliceX
    {
        public sealed record GetQuery(string Id) : IQuery<string>;
        public sealed class QueryHandler : IQueryHandler<GetQuery, string>
        {
            public ValueTask<string> Handle(GetQuery q, CancellationToken ct) => new(q.Id + ""_X"");
        }

        public sealed record ChangedNotification(string Id) : INotification;
        public sealed class NotifHandler : INotificationHandler<ChangedNotification>
        {
            public ValueTask Handle(ChangedNotification n, CancellationToken ct) => default;
        }
    }

    public static class SliceY
    {
        public sealed record GetQuery(string Id) : IQuery<string>;
        public sealed class QueryHandler : IQueryHandler<GetQuery, string>
        {
            public ValueTask<string> Handle(GetQuery q, CancellationToken ct) => new(q.Id + ""_Y"");
        }

        public sealed record ChangedNotification(string Id) : INotification;
        public sealed class NotifHandler : INotificationHandler<ChangedNotification>
        {
            public ValueTask Handle(ChangedNotification n, CancellationToken ct) => default;
        }
    }
}
";

        var compilation = CreateCompilation(source, "Rem01QueriesAndNotificationsAssembly");

        // ACT
        RoslynTestHelper.RunMediatorGenerator(compilation, out var outputCompilation, out var generatorDiagnostics);
        Assert.Empty(generatorDiagnostics.Where(d => d.Severity == DiagnosticSeverity.Error));

        var mediatorTree = outputCompilation.SyntaxTrees.FirstOrDefault(t => t.FilePath.Contains("GeneratedMediator.g.cs"));
        Assert.NotNull(mediatorTree);
        var mediatorSource = mediatorTree.ToString();

        // Verify query structs
        Assert.Contains("SliceApp_SliceX_GetQuery", mediatorSource);
        Assert.Contains("SliceApp_SliceY_GetQuery", mediatorSource);

        // Verify notification structs
        Assert.Contains("SliceApp_SliceX_ChangedNotification", mediatorSource);
        Assert.Contains("SliceApp_SliceY_ChangedNotification", mediatorSource);

        using var peStream = new MemoryStream();
        var emitResult = outputCompilation.Emit(peStream);
        Assert.True(emitResult.Success, "Compilation emit failed: " +
            string.Join("\n", emitResult.Diagnostics.Where(d => d.Severity == DiagnosticSeverity.Error)));
    }

    [Fact]
    public void Rem01_GlobalNamespaceNestedCommands_EmitCleanStructNamesWithoutPrefixUnderscore()
    {
        // ARRANGE: Nested types in global namespace (no namespace keyword)
        string source = @"
public static class GlobalSliceA
{
    public sealed record GlobalCmd(int Id) : ICommand<int>;
    public sealed class GlobalHandler : ICommandHandler<GlobalCmd, int>
    {
        public ValueTask<int> Handle(GlobalCmd cmd, CancellationToken ct) => new(cmd.Id);
    }
}

public static class GlobalSliceB
{
    public sealed record GlobalCmd(int Id) : ICommand<int>;
    public sealed class GlobalHandler : ICommandHandler<GlobalCmd, int>
    {
        public ValueTask<int> Handle(GlobalCmd cmd, CancellationToken ct) => new(cmd.Id * 2);
    }
}
";

        var compilation = CreateCompilation(source, "Rem01GlobalNamespaceAssembly");

        // ACT
        RoslynTestHelper.RunMediatorGenerator(compilation, out var outputCompilation, out var generatorDiagnostics);
        Assert.Empty(generatorDiagnostics.Where(d => d.Severity == DiagnosticSeverity.Error));

        var mediatorTree = outputCompilation.SyntaxTrees.FirstOrDefault(t => t.FilePath.Contains("GeneratedMediator.g.cs"));
        Assert.NotNull(mediatorTree);
        var mediatorSource = mediatorTree.ToString();

        // Safe struct name should start with the outer class name, not leading underscore
        Assert.Contains("struct GlobalSliceA_GlobalCmdHandlerNext", mediatorSource);
        Assert.Contains("struct GlobalSliceB_GlobalCmdHandlerNext", mediatorSource);

        using var peStream = new MemoryStream();
        var emitResult = outputCompilation.Emit(peStream);
        Assert.True(emitResult.Success, "Compilation emit failed: " +
            string.Join("\n", emitResult.Diagnostics.Where(d => d.Severity == DiagnosticSeverity.Error)));
    }

    #endregion

    #region REM-10: Determinism, StringComparer.Ordinal Sorting, & ResultFactory Stability

    [Fact]
    public void Rem10_StringComparerOrdinal_SortingOrder_IsStrictlyPreservedInRegistrations()
    {
        // ARRANGE: Declare commands with characters whose Ordinal sort differs from culture-invariant or case-insensitive:
        // ASCII values:
        // 'A' = 65, 'B' = 66, 'Z' = 90, '_' = 95, 'a' = 97
        // Ordinal order: 'A', 'B', 'Z', '_', 'a'
        string source = @"
namespace OrdinalSortTest
{
    public record Cmd_Z() : ICommand<int>;
    public class Handler_Z : ICommandHandler<Cmd_Z, int> { public ValueTask<int> Handle(Cmd_Z c, CancellationToken ct) => new(1); }

    public record Cmd_a() : ICommand<int>;
    public class Handler_a : ICommandHandler<Cmd_a, int> { public ValueTask<int> Handle(Cmd_a c, CancellationToken ct) => new(2); }

    public record Cmd_B() : ICommand<int>;
    public class Handler_B : ICommandHandler<Cmd_B, int> { public ValueTask<int> Handle(Cmd_B c, CancellationToken ct) => new(3); }

    public record Cmd__Underscore() : ICommand<int>;
    public class Handler__Underscore : ICommandHandler<Cmd__Underscore, int> { public ValueTask<int> Handle(Cmd__Underscore c, CancellationToken ct) => new(4); }

    public record Cmd_A() : ICommand<int>;
    public class Handler_A : ICommandHandler<Cmd_A, int> { public ValueTask<int> Handle(Cmd_A c, CancellationToken ct) => new(5); }
}
";

        var compilation = CreateCompilation(source, "Rem10OrdinalSortAssembly");

        // ACT
        RoslynTestHelper.RunMediatorGenerator(compilation, out var outputCompilation, out _);
        var diTree = outputCompilation.SyntaxTrees.FirstOrDefault(t => t.FilePath.Contains("GeneratedMediatorExtensions.g.cs"));
        Assert.NotNull(diTree);
        var diSource = diTree.ToString();

        // Extract handler registration lines
        var matches = Regex.Matches(diSource, @"services\.TryAdd(?:Transient|Scoped|Singleton)<global::OrdinalSortTest\.(Handler_[^>]+)>\(\);")
            .Cast<Match>()
            .Select(m => m.Groups[1].Value)
            .ToList();

        Assert.Equal(5, matches.Count);

        // Under StringComparer.Ordinal:
        // "global::OrdinalSortTest.Handler_A" (A = 65)
        // "global::OrdinalSortTest.Handler_B" (B = 66)
        // "global::OrdinalSortTest.Handler_Z" (Z = 90)
        // "global::OrdinalSortTest.Handler__Underscore" (_ = 95)
        // "global::OrdinalSortTest.Handler_a" (a = 97)
        var expectedOrdinalOrder = new[]
        {
            "Handler_A",
            "Handler_B",
            "Handler_Z",
            "Handler__Underscore",
            "Handler_a"
        };

        Assert.Equal(expectedOrdinalOrder, matches);
    }

    [Fact]
    public void Rem10_ReverseDeclarationOrder_ProducesByteIdenticalGeneratedCode()
    {
        // ARRANGE: Same commands declared in reverse order across two compilations
        string orderA = @"
namespace OrderCheck
{
    public record Cmd1() : ICommand<int>;
    public class H1 : ICommandHandler<Cmd1, int> { public ValueTask<int> Handle(Cmd1 c, CancellationToken ct) => new(1); }

    public record Cmd2() : ICommand<int>;
    public class H2 : ICommandHandler<Cmd2, int> { public ValueTask<int> Handle(Cmd2 c, CancellationToken ct) => new(2); }

    public record Cmd3() : ICommand<int>;
    public class H3 : ICommandHandler<Cmd3, int> { public ValueTask<int> Handle(Cmd3 c, CancellationToken ct) => new(3); }
}
";

        string orderB = @"
namespace OrderCheck
{
    public record Cmd3() : ICommand<int>;
    public class H3 : ICommandHandler<Cmd3, int> { public ValueTask<int> Handle(Cmd3 c, CancellationToken ct) => new(3); }

    public record Cmd1() : ICommand<int>;
    public class H1 : ICommandHandler<Cmd1, int> { public ValueTask<int> Handle(Cmd1 c, CancellationToken ct) => new(1); }

    public record Cmd2() : ICommand<int>;
    public class H2 : ICommandHandler<Cmd2, int> { public ValueTask<int> Handle(Cmd2 c, CancellationToken ct) => new(2); }
}
";

        // ACT
        var compA = CreateCompilation(orderA, "CompOrderA");
        RoslynTestHelper.RunMediatorGenerator(compA, out var outputA, out _);
        var diSourceA = outputA.SyntaxTrees.First(t => t.FilePath.Contains("GeneratedMediatorExtensions.g.cs")).ToString();
        var mediatorSourceA = outputA.SyntaxTrees.First(t => t.FilePath.Contains("GeneratedMediator.g.cs")).ToString();

        var compB = CreateCompilation(orderB, "CompOrderB");
        RoslynTestHelper.RunMediatorGenerator(compB, out var outputB, out _);
        var diSourceB = outputB.SyntaxTrees.First(t => t.FilePath.Contains("GeneratedMediatorExtensions.g.cs")).ToString();
        var mediatorSourceB = outputB.SyntaxTrees.First(t => t.FilePath.Contains("GeneratedMediator.g.cs")).ToString();

        // ASSERT: Byte-for-byte identical output regardless of declaration order in syntax trees
        Assert.Equal(diSourceA, diSourceB);
        Assert.Equal(mediatorSourceA, mediatorSourceB);
    }

    [Fact]
    public void Rem10_ResultFactory_NamesDerivedFromType_NeverUseSequentialIndex()
    {
        // ARRANGE: Multiple Result response types in different declaration orders
        string source1 = @"
namespace ResultApp
{
    public record ModelAlpha(string Val);
    public record ModelBeta(string Val);
    public record ModelGamma(string Val);

    public record CmdA() : ICommand<Result<ModelAlpha>>;
    public class HandlerA : ICommandHandler<CmdA, Result<ModelAlpha>>
    {
        public ValueTask<Result<ModelAlpha>> Handle(CmdA c, CancellationToken ct) => new(Result<ModelAlpha>.Success(new ModelAlpha(""a"")));
    }

    public record CmdB() : ICommand<Result<ModelBeta>>;
    public class HandlerB : ICommandHandler<CmdB, Result<ModelBeta>>
    {
        public ValueTask<Result<ModelBeta>> Handle(CmdB c, CancellationToken ct) => new(Result<ModelBeta>.Success(new ModelBeta(""b"")));
    }

    public record CmdC() : ICommand<Result<ModelGamma>>;
    public class HandlerC : ICommandHandler<CmdC, Result<ModelGamma>>
    {
        public ValueTask<Result<ModelGamma>> Handle(CmdC c, CancellationToken ct) => new(Result<ModelGamma>.Success(new ModelGamma(""c"")));
    }
}
";

        string source2 = @"
namespace ResultApp
{
    public record ModelAlpha(string Val);
    public record ModelBeta(string Val);
    public record ModelGamma(string Val);

    public record CmdC() : ICommand<Result<ModelGamma>>;
    public class HandlerC : ICommandHandler<CmdC, Result<ModelGamma>>
    {
        public ValueTask<Result<ModelGamma>> Handle(CmdC c, CancellationToken ct) => new(Result<ModelGamma>.Success(new ModelGamma(""c"")));
    }

    public record CmdA() : ICommand<Result<ModelAlpha>>;
    public class HandlerA : ICommandHandler<CmdA, Result<ModelAlpha>>
    {
        public ValueTask<Result<ModelAlpha>> Handle(CmdA c, CancellationToken ct) => new(Result<ModelAlpha>.Success(new ModelAlpha(""a"")));
    }

    public record CmdB() : ICommand<Result<ModelBeta>>;
    public class HandlerB : ICommandHandler<CmdB, Result<ModelBeta>>
    {
        public ValueTask<Result<ModelBeta>> Handle(CmdB c, CancellationToken ct) => new(Result<ModelBeta>.Success(new ModelBeta(""b"")));
    }
}
";

        // ACT
        var comp1 = CreateCompilation(source1, "CompResult1");
        RoslynTestHelper.RunMediatorGenerator(comp1, out var output1, out _);
        var di1 = output1.SyntaxTrees.First(t => t.FilePath.Contains("GeneratedMediatorExtensions.g.cs")).ToString();

        var comp2 = CreateCompilation(source2, "CompResult2");
        RoslynTestHelper.RunMediatorGenerator(comp2, out var output2, out _);
        var di2 = output2.SyntaxTrees.First(t => t.FilePath.Contains("GeneratedMediatorExtensions.g.cs")).ToString();

        // ASSERT: Sequential indexers ResultFactory0 / ResultFactory1 / ResultFactory2 MUST NOT exist
        Assert.DoesNotContain("ResultFactory0", di1);
        Assert.DoesNotContain("ResultFactory1", di1);
        Assert.DoesNotContain("ResultFactory2", di1);
        Assert.DoesNotContain("ResultFactory0", di2);
        Assert.DoesNotContain("ResultFactory1", di2);
        Assert.DoesNotContain("ResultFactory2", di2);

        // Factory class names must be derived from type name
        Assert.Contains("class ResultFactory_EricksonLopez_Result_Result_global__ResultApp_ModelAlpha_ :", di1);
        Assert.Contains("class ResultFactory_EricksonLopez_Result_Result_global__ResultApp_ModelBeta_ :", di1);
        Assert.Contains("class ResultFactory_EricksonLopez_Result_Result_global__ResultApp_ModelGamma_ :", di1);

        // Both compilations must emit the exact same DI output
        Assert.Equal(di1, di2);
    }

    [Fact]
    public void Rem10_CompilationWithoutIResultFactorySymbol_DoesNotEmitResultFactoryClasses()
    {
        // ARRANGE: Create a compilation that references EricksonLopez.Mediator and EricksonLopez.Result,
        // but deliberately OMITS EricksonLopez.Mediator.Result.dll (where IResultFactory<T> is defined).
        string source = @"
using System;
using System.Threading;
using System.Threading.Tasks;
using EricksonLopez.Mediator;
using EricksonLopez.Result;

namespace NoResultFactoryApp
{
    public record PingCommand() : ICommand<Result<string>>;

    public class PingHandler : ICommandHandler<PingCommand, Result<string>>
    {
        public ValueTask<Result<string>> Handle(PingCommand cmd, CancellationToken ct) => new(Result<string>.Success(""pong""));
    }
}
";
        // Build reference list manually, excluding EricksonLopez.Mediator.Result
        var standardRefs = AppDomain.CurrentDomain.GetAssemblies()
            .Where(a => !a.IsDynamic && !string.IsNullOrWhiteSpace(a.Location) &&
                        !a.GetName().Name!.Contains("EricksonLopez.Mediator.Result"))
            .Select(a => (MetadataReference)MetadataReference.CreateFromFile(a.Location))
            .ToList();

        standardRefs.Add(MetadataReference.CreateFromFile(typeof(IMediator).Assembly.Location));
        standardRefs.Add(MetadataReference.CreateFromFile(typeof(EricksonLopez.Result.Result<>).Assembly.Location));
        standardRefs.Add(MetadataReference.CreateFromFile(typeof(IServiceProvider).Assembly.Location));

        var compilation = CSharpCompilation.Create(
            "CompilationWithoutIResultFactory",
            new[] { CSharpSyntaxTree.ParseText(source) },
            standardRefs,
            new CSharpCompilationOptions(OutputKind.DynamicallyLinkedLibrary));

        // Verify compilation indeed does NOT have IResultFactory
        var symbol = compilation.GetTypeByMetadataName("EricksonLopez.Mediator.Result.IResultFactory`1");
        Assert.Null(symbol);

        // ACT: Run the source generator
        RoslynTestHelper.RunMediatorGenerator(compilation, out var outputCompilation, out var generatorDiagnostics);
        Assert.Empty(generatorDiagnostics.Where(d => d.Severity == DiagnosticSeverity.Error));

        var diTree = outputCompilation.SyntaxTrees.FirstOrDefault(t => t.FilePath.Contains("GeneratedMediatorExtensions.g.cs"));
        Assert.NotNull(diTree);
        var diSource = diTree.ToString();

        // ASSERT: ResultFactory classes and DI registrations MUST NOT be emitted when IResultFactory<T> is absent
        Assert.DoesNotContain("IResultFactory", diSource);
        Assert.DoesNotContain("ResultFactory_", diSource);

        // Handlers must still be properly registered
        Assert.Contains("services.TryAddTransient<global::NoResultFactoryApp.PingHandler>();", diSource);

        // Output compilation must emit cleanly without missing type errors
        using var peStream = new MemoryStream();
        var emitResult = outputCompilation.Emit(peStream);
        Assert.True(emitResult.Success, "Compilation emit failed: " +
            string.Join("\n", emitResult.Diagnostics.Where(d => d.Severity == DiagnosticSeverity.Error)));
    }

    #endregion
}
