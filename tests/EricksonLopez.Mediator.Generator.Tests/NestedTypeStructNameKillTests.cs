// Copyright © Erickson Lopez. MIT License.
using System;
using System.Collections.Immutable;
using System.IO;
using System.Linq;
using AwesomeAssertions;
using Microsoft.CodeAnalysis;
using Xunit;

namespace EricksonLopez.Mediator.Generator.Tests;

/// <summary>
/// Kills Category A mutants in Cluster 8 (3 mutants in DispatcherGenerator.cs:488-507 and MediatorModelBuilder.cs:296-316).
/// Verifies GetSafeStructName containing type traversal, stack popping, and CS0101/CS0111 collision elimination.
/// </summary>
public class NestedTypeStructNameKillTests
{
    private static (string DispatcherCode, string DiCode, ImmutableArray<Diagnostic> Diagnostics, Compilation OutputCompilation) RunGenerator(string source)
    {
        var extraRefs = new[]
        {
            MetadataReference.CreateFromFile(typeof(Microsoft.Extensions.DependencyInjection.IServiceCollection).Assembly.Location),
            MetadataReference.CreateFromFile(typeof(Microsoft.Extensions.DependencyInjection.ServiceCollection).Assembly.Location)
        };
        var compilation = RoslynTestHelper.CreateCompilation(source, "NestedTypeKillComp", extraRefs);
        RoslynTestHelper.RunMediatorGenerator(compilation, out var outputCompilation, out var diagnostics);
        var dispTree = outputCompilation.SyntaxTrees.FirstOrDefault(t => t.FilePath.EndsWith("GeneratedMediator.g.cs"));
        var diTree = outputCompilation.SyntaxTrees.FirstOrDefault(t => t.FilePath.EndsWith("GeneratedMediatorExtensions.g.cs"));
        return (dispTree?.ToString() ?? string.Empty, diTree?.ToString() ?? string.Empty, diagnostics, outputCompilation);
    }

    [Fact]
    public void KillProof_Cluster8_NestedTypeStructName_StackTraversal_GeneratesUniqueNames()
    {
        var source = @"
namespace ShopApp.Features
{
    public static class CreateOrder
    {
        public sealed record Command(int Id) : ICommand<int>;
        public sealed class Handler : ICommandHandler<Command, int>
        {
            public ValueTask<int> Handle(Command c, CancellationToken ct) => new(c.Id);
        }
    }

    public static class CancelOrder
    {
        public sealed record Command(int Id) : ICommand<int>;
        public sealed class Handler : ICommandHandler<Command, int>
        {
            public ValueTask<int> Handle(Command c, CancellationToken ct) => new(-c.Id);
        }
    }
}";
        var (disp, _, diags, outputComp) = RunGenerator(source);
        diags.Where(d => d.Severity == DiagnosticSeverity.Error).Should().BeEmpty();

        var normalizedDisp = disp.Replace("\r\n", "\n");

        // Emits unique safe struct names traversing containing types
        normalizedDisp.Should().Contain("struct ShopApp_Features_CreateOrder_CommandHandlerNext");
        normalizedDisp.Should().Contain("struct ShopApp_Features_CancelOrder_CommandHandlerNext");

        // Monomorphized dispatch helpers must be unique
        normalizedDisp.Should().Contain("Dispatch_ShopApp_Features_CreateOrder_Command");
        normalizedDisp.Should().Contain("Dispatch_ShopApp_Features_CancelOrder_Command");

        // Must NOT emit colliding un-nested struct
        normalizedDisp.Should().NotContain("struct ShopApp_Features_CommandHandlerNext");

        // Compilation emit succeeds with zero errors (no CS0101 or CS0111)
        using var peStream = new MemoryStream();
        var emitResult = outputComp.Emit(peStream);
        emitResult.Success.Should().BeTrue("Compilation must emit cleanly without duplicate struct or method errors");
    }

    [Fact]
    public void KillProof_MultiLevelNesting_TraversesAllOuterAncestors()
    {
        var source = @"
namespace DeepApp.Domain
{
    public static class Level1
    {
        public static class Level2
        {
            public sealed record DeepCommand() : ICommand<string>;
            public sealed class DeepHandler : ICommandHandler<DeepCommand, string>
            {
                public ValueTask<string> Handle(DeepCommand c, CancellationToken ct) => new(""deep"");
            }
        }
    }
}";
        var (disp, _, diags, _) = RunGenerator(source);
        diags.Where(d => d.Severity == DiagnosticSeverity.Error).Should().BeEmpty();

        disp.Should().Contain("DeepApp_Domain_Level1_Level2_DeepCommand");
    }
}
