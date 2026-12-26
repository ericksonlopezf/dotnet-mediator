// Copyright © Erickson Lopez. MIT License.
using System;
using System.Collections.Immutable;
using System.Linq;
using AwesomeAssertions;
using Microsoft.CodeAnalysis;
using Xunit;

namespace EricksonLopez.Mediator.Generator.Tests;

/// <summary>
/// Kills Category A mutants in Cluster 10 (4 mutants in MediatorModelBuilder.cs:444-451).
/// Verifies constrained open-generic behaviors (where TRequest : IMarker) inclusion/exclusion.
/// </summary>
public class ConstrainedBehaviorKillTests
{
    private static (string DispatcherCode, string DiCode, ImmutableArray<Diagnostic> Diagnostics) RunGenerator(string source)
    {
        var compilation = RoslynTestHelper.CreateCompilation(source, "ConstrainedBehaviorKillComp");
        RoslynTestHelper.RunMediatorGenerator(compilation, out var outputCompilation, out var diagnostics);
        var dispTree = outputCompilation.SyntaxTrees.FirstOrDefault(t => t.FilePath.EndsWith("GeneratedMediator.g.cs"));
        var diTree = outputCompilation.SyntaxTrees.FirstOrDefault(t => t.FilePath.EndsWith("GeneratedMediatorExtensions.g.cs"));
        return (dispTree?.ToString() ?? string.Empty, diTree?.ToString() ?? string.Empty, diagnostics);
    }

    [Fact]
    public void KillProof_Cluster10_ConstrainedOpenGenericBehaviors()
    {
        var source = @"
[assembly: UseGlobalBehavior(typeof(TestApp.AuditBehavior<,>))]
namespace TestApp
{
    public interface IAuditable { }
    public class AuditedCmd : ICommand<int>, IAuditable { }
    public class NormalCmd : ICommand<int> { }
    public class AuditedHandler : ICommandHandler<AuditedCmd, int> { public ValueTask<int> Handle(AuditedCmd c, CancellationToken ct) => new(1); }
    public class NormalHandler : ICommandHandler<NormalCmd, int> { public ValueTask<int> Handle(NormalCmd c, CancellationToken ct) => new(2); }
    public class AuditBehavior<TReq, TRes> : IPipelineBehavior<TReq, TRes> where TReq : IAuditable
    {
        public ValueTask<TRes> Handle<TNext>(TReq req, TNext next, CancellationToken ct) where TNext : struct, INext<TRes> => next.InvokeAsync();
    }
}";
        var (disp, _, diags) = RunGenerator(source);
        diags.Where(d => d.Severity == DiagnosticSeverity.Error).Should().BeEmpty();

        var normalizedDisp = disp.Replace("\r\n", "\n");

        // Kills Cluster 10: Constrained open generic behavior matching
        normalizedDisp.Should().Contain("global::TestApp.AuditBehavior<global::TestApp.AuditedCmd, int>",
            "AuditedCmd must include constrained AuditBehavior");
        normalizedDisp.Should().NotContain("global::TestApp.AuditBehavior<global::TestApp.NormalCmd, int>",
            "NormalCmd must strictly exclude constrained AuditBehavior");
    }
}
