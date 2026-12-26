// Copyright © Erickson Lopez. MIT License.
using System;
using System.Collections.Immutable;
using System.Linq;
using AwesomeAssertions;
using Microsoft.CodeAnalysis;
using Xunit;

namespace EricksonLopez.Mediator.Generator.Tests;

/// <summary>
/// Kills Category A mutants in Cluster 9 (8 mutants in DependencyInjectionGenerator.cs:75-102).
/// Verifies deterministic ResultFactory emission, CreateFailure body, and gating on IResultFactory contract.
/// </summary>
public class ResultFactoryGeneratorKillTests
{
    private static (string DispatcherCode, string DiCode, ImmutableArray<Diagnostic> Diagnostics) RunGenerator(string source)
    {
        var compilation = RoslynTestHelper.CreateCompilation(source, "ResultFactoryKillComp");
        RoslynTestHelper.RunMediatorGenerator(compilation, out var outputCompilation, out var diagnostics);
        var dispTree = outputCompilation.SyntaxTrees.FirstOrDefault(t => t.FilePath.EndsWith("GeneratedMediator.g.cs"));
        var diTree = outputCompilation.SyntaxTrees.FirstOrDefault(t => t.FilePath.EndsWith("GeneratedMediatorExtensions.g.cs"));
        return (dispTree?.ToString() ?? string.Empty, diTree?.ToString() ?? string.Empty, diagnostics);
    }

    [Fact]
    public void KillProof_Cluster9_ResultFactoryGeneration_DeterministicNamingAndCreateFailure()
    {
        var source = @"
using EricksonLopez.Mediator;
using EricksonLopez.Result;

namespace TestApp
{
    public class CmdA : ICommand<Result<int>> { }
    public class CmdAHandler : ICommandHandler<CmdA, Result<int>>
    {
        public ValueTask<Result<int>> Handle(CmdA cmd, CancellationToken ct) => new(Result<int>.Success(1));
    }
    public class CmdB : ICommand<Result<string>> { }
    public class CmdBHandler : ICommandHandler<CmdB, Result<string>>
    {
        public ValueTask<Result<string>> Handle(CmdB cmd, CancellationToken ct) => new(Result<string>.Success(""ok""));
    }
}";
        var (_, di, diags) = RunGenerator(source);
        diags.Where(d => d.Severity == DiagnosticSeverity.Error).Should().BeEmpty();

        var normalizedDi = di.Replace("\r\n", "\n");

        // Kills Cluster 9: Result factory generation and CreateFailure body
        // Note: REM-10 enforces deterministic naming: ResultFactory_{safeName}
        normalizedDi.Should().Contain("ResultFactory_EricksonLopez_Result_Result_int_>();");
        normalizedDi.Should().Contain("ResultFactory_EricksonLopez_Result_Result_string_>();");
        normalizedDi.Should().Contain("CreateFailure(global::EricksonLopez.Result.Error error)");
        normalizedDi.Should().Contain("return global::EricksonLopez.Result.Result<int>.Failure(error);");
        normalizedDi.Should().Contain("return global::EricksonLopez.Result.Result<string>.Failure(error);");
        normalizedDi.Should().Contain("services.TryAddSingleton<global::EricksonLopez.Mediator.Result.IResultFactory<global::EricksonLopez.Result.Result<int>>, ResultFactory_EricksonLopez_Result_Result_int_>();");
        normalizedDi.Should().Contain("services.TryAddSingleton<global::EricksonLopez.Mediator.Result.IResultFactory<global::EricksonLopez.Result.Result<string>>, ResultFactory_EricksonLopez_Result_Result_string_>();");
    }

    [Fact]
    public void KillProof_ValidationFailureFactory_GeneratedAndCachedIncrementally()
    {
        var source = @"
using EricksonLopez.Mediator;
using EricksonLopez.Result;
using EricksonLopez.Validation;

namespace TestApp
{
    public class CmdA : ICommand<Result<int>> { }
    public class CmdAHandler : ICommandHandler<CmdA, Result<int>>
    {
        public ValueTask<Result<int>> Handle(CmdA cmd, CancellationToken ct) => new(Result<int>.Success(1));
    }
}";
        var validationRef = MetadataReference.CreateFromFile(typeof(EricksonLopez.Validation.IValidationFailureFactory<>).Assembly.Location);
        var compilation = RoslynTestHelper.CreateCompilation(source, "ValidationFactoryKillComp", new[] { validationRef });

        var generator = new MediatorSourceGenerator();
        Microsoft.CodeAnalysis.CSharp.CSharpGeneratorDriver driver = Microsoft.CodeAnalysis.CSharp.CSharpGeneratorDriver.Create(
            generators: new[] { generator.AsSourceGenerator() },
            driverOptions: new GeneratorDriverOptions(
                disabledOutputs: IncrementalGeneratorOutputKind.None,
                trackIncrementalGeneratorSteps: true));

        driver = (Microsoft.CodeAnalysis.CSharp.CSharpGeneratorDriver)driver.RunGeneratorsAndUpdateCompilation(
            compilation,
            out var outputCompilation,
            out var diags);

        diags.Where(d => d.Severity == DiagnosticSeverity.Error).Should().BeEmpty();

        var diTree = outputCompilation.SyntaxTrees.First(t => t.FilePath.EndsWith("GeneratedMediatorExtensions.g.cs"));
        var normalizedDi = diTree.ToString().Replace("\r\n", "\n");
        normalizedDi.Should().Contain("ValidationFailureFactory_EricksonLopez_Result_Result_int_>();");
        normalizedDi.Should().Contain("CreateFailure(global::EricksonLopez.Validation.ValidationResult validationResult)");
        normalizedDi.Should().Contain("services.TryAddSingleton<global::EricksonLopez.Validation.IValidationFailureFactory<global::EricksonLopez.Result.Result<int>>, ValidationFailureFactory_EricksonLopez_Result_Result_int_>();");

        // Second pass with comment edit must hit IncrementalStepRunReason.Cached
        var firstTree = compilation.SyntaxTrees.First();
        var updatedTree = Microsoft.CodeAnalysis.CSharp.CSharpSyntaxTree.ParseText(firstTree.ToString() + "\n// comment\n");
        var updatedCompilation = compilation.ReplaceSyntaxTree(firstTree, updatedTree);

        driver = (Microsoft.CodeAnalysis.CSharp.CSharpGeneratorDriver)driver.RunGenerators(updatedCompilation);
        var run2 = driver.GetRunResult();
        var genResult = Assert.Single(run2.Results);
        Assert.True(genResult.TrackedOutputSteps.TryGetValue("SourceOutput", out var steps));
        var outputs = steps.SelectMany(s => s.Outputs).ToList();
        outputs.Should().NotBeEmpty();
        outputs.Should().OnlyContain(o => o.Reason == IncrementalStepRunReason.Cached || o.Reason == IncrementalStepRunReason.Unchanged);
    }

    [Fact]
    public void KillProof_ResultFactory_ExcludedWhenContractMissing()
    {
        var source = @"
using System;
using System.Threading;
using System.Threading.Tasks;
using EricksonLopez.Mediator;

namespace TestApp
{
    public class PlainCmd : ICommand<int> { }
    public class PlainHandler : ICommandHandler<PlainCmd, int>
    {
        public ValueTask<int> Handle(PlainCmd cmd, CancellationToken ct) => new(1);
    }
}";
        var (_, di, diags) = RunGenerator(source);
        diags.Where(d => d.Severity == DiagnosticSeverity.Error).Should().BeEmpty();

        di.Should().NotContain("ResultFactory");
        di.Should().NotContain("IResultFactory");
    }
}
