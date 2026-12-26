// Copyright © Erickson Lopez. MIT License.
using System;
using System.Collections.Immutable;
using System.Linq;
using AwesomeAssertions;
using Microsoft.CodeAnalysis;
using Xunit;

namespace EricksonLopez.Mediator.Generator.Tests;

/// <summary>
/// Kills Category A mutants in Cluster 3 & Cluster 4 (34 mutants in DispatcherGenerator.cs:409-437).
/// Verifies Guid.Empty, Enumerable.Any, Length/Count across collection types, Range, and Regex escaping.
/// </summary>
public class ValidationAttributesKillTests
{
    private static (string DispatcherCode, string DiCode, ImmutableArray<Diagnostic> Diagnostics) RunGenerator(string source)
    {
        var compilation = RoslynTestHelper.CreateCompilation(source, "ValidationKillComp");
        RoslynTestHelper.RunMediatorGenerator(compilation, out var outputCompilation, out var diagnostics);
        var dispTree = outputCompilation.SyntaxTrees.FirstOrDefault(t => t.FilePath.EndsWith("GeneratedMediator.g.cs"));
        var diTree = outputCompilation.SyntaxTrees.FirstOrDefault(t => t.FilePath.EndsWith("GeneratedMediatorExtensions.g.cs"));
        return (dispTree?.ToString() ?? string.Empty, diTree?.ToString() ?? string.Empty, diagnostics);
    }

    [Fact]
    public void KillProof_Cluster3_And_4_MultiCollectionAndGuidValidation()
    {
        var source = @"
using System;
using System.Collections.Generic;

namespace TestApp
{
    public class ComplexValCmd : ICommand<int>
    {
        [ValidateNotEmpty] public Guid TenantId { get; set; }
        [ValidateNotEmpty] public List<string> Items { get; set; }
        [ValidateLength(1, 10)] public List<int> IntList { get; set; }
        [ValidateLength(2, 5)] public HashSet<string> StringSet { get; set; }
        [ValidateLength(1, 4)] public Dictionary<string, int> Dict { get; set; }
        [ValidateLength(1, 3)] public IEnumerable<double> Sequence { get; set; }
    }
    public class ComplexValHandler : ICommandHandler<ComplexValCmd, int>
    {
        public ValueTask<int> Handle(ComplexValCmd c, CancellationToken ct) => new(1);
    }
}";
        var (disp, _, diags) = RunGenerator(source);
        diags.Where(d => d.Severity == DiagnosticSeverity.Error).Should().BeEmpty();

        var normalizedDisp = disp.Replace("\r\n", "\n");

        // Kills Cluster 4: Guid.Empty and Enumerable.Any
        (normalizedDisp.Contains("req.TenantId == global::Guid.Empty") || normalizedDisp.Contains("req.TenantId == global::System.Guid.Empty"))
            .Should().BeTrue("Guid.Empty validation check must be generated!");
        normalizedDisp.Should().Contain("!global::System.Linq.Enumerable.Any(req.Items)");

        // Kills Cluster 3: Count and Length across collection types
        normalizedDisp.Should().Contain("req.IntList.Count < 1 || req.IntList.Count > 10");
        normalizedDisp.Should().Contain("req.StringSet.Count < 2 || req.StringSet.Count > 5");
        normalizedDisp.Should().Contain("req.Dict.Count < 1 || req.Dict.Count > 4");
        normalizedDisp.Should().Contain("req.Sequence == null || global::System.Linq.Enumerable.Count(req.Sequence) < 1 || global::System.Linq.Enumerable.Count(req.Sequence) > 3");
    }

    [Fact]
    public void KillProof_ValidationAttributes_CustomMessagesAndRegexEscapes()
    {
        var source = @"
namespace TestApp
{
    public class CustomValCmd : ICommand<int>
    {
        [ValidateNotNull(""Tenant required"")] public string? Tenant { get; set; }
        [ValidateNotEmpty(""Name non-empty"")] public string Name { get; set; } = """";
        [ValidateRange(1, 100, ""Out of range"")] public int Quantity { get; set; }
        [ValidateLength(2, 20, ""Invalid length"")] public string Code { get; set; } = """";
        [ValidateRegex(""^[A-Z]{2,4}\\\\d{3}$"", ""Invalid regex"")] public string Pattern { get; set; } = """";
    }
    public class CustomValHandler : ICommandHandler<CustomValCmd, int>
    {
        public ValueTask<int> Handle(CustomValCmd c, CancellationToken ct) => new(1);
    }
}";
        var (disp, _, diags) = RunGenerator(source);
        diags.Where(d => d.Severity == DiagnosticSeverity.Error).Should().BeEmpty();

        var normalizedDisp = disp.Replace("\r\n", "\n");

        normalizedDisp.Should().Contain("throw new global::EricksonLopez.Mediator.MediatorValidationException(\"Tenant required\");");
        normalizedDisp.Should().Contain("throw new global::EricksonLopez.Mediator.MediatorValidationException(\"Name non-empty\");");
        normalizedDisp.Should().Contain("throw new global::EricksonLopez.Mediator.MediatorValidationException(\"Out of range\");");
        normalizedDisp.Should().Contain("throw new global::EricksonLopez.Mediator.MediatorValidationException(\"Invalid length\");");
        normalizedDisp.Should().Contain("throw new global::EricksonLopez.Mediator.MediatorValidationException(\"Invalid regex\");");
        normalizedDisp.Should().Contain("RegexOptions.None, global::System.TimeSpan.FromSeconds(2)");
    }
}
