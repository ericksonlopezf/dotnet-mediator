// Copyright © Erickson Lopez. MIT License.
using System;
using System.Collections.Immutable;
using System.Linq;
using AwesomeAssertions;
using Microsoft.CodeAnalysis;
using Xunit;

namespace EricksonLopez.Mediator.Generator.Tests;

/// <summary>
/// Kills Category A mutants in Cluster 7 (16 mutants in DispatcherGenerator.cs:311-327).
/// Verifies PublishStrategy.Parallel Task.WhenAll aggregation, child scope isolation (REM-05),
/// and NotificationHandlerAggregateException unwrapping.
/// </summary>
public class ParallelNotificationKillTests
{
    private static (string DispatcherCode, string DiCode, ImmutableArray<Diagnostic> Diagnostics) RunGenerator(string source)
    {
        var compilation = RoslynTestHelper.CreateCompilation(source, "ParallelNotifComp");
        RoslynTestHelper.RunMediatorGenerator(compilation, out var outputCompilation, out var diagnostics);
        var dispTree = outputCompilation.SyntaxTrees.FirstOrDefault(t => t.FilePath.EndsWith("GeneratedMediator.g.cs"));
        var diTree = outputCompilation.SyntaxTrees.FirstOrDefault(t => t.FilePath.EndsWith("GeneratedMediatorExtensions.g.cs"));
        return (dispTree?.ToString() ?? string.Empty, diTree?.ToString() ?? string.Empty, diagnostics);
    }

    [Fact]
    public void KillProof_Cluster7_ParallelNotificationAggregation()
    {
        var source = @"
namespace TestApp
{
    [PublishStrategy(PublishStrategy.Parallel)]
    public class ParallelEvent : INotification { }
    public class H1 : INotificationHandler<ParallelEvent> { public ValueTask Handle(ParallelEvent n, CancellationToken ct) => default; }
    public class H2 : INotificationHandler<ParallelEvent> { public ValueTask Handle(ParallelEvent n, CancellationToken ct) => default; }
}";
        var (disp, _, diags) = RunGenerator(source);
        diags.Where(d => d.Severity == DiagnosticSeverity.Error).Should().BeEmpty();

        var normalizedDisp = disp.Replace("\r\n", "\n");

        // Kills Cluster 7: Parallel notification aggregation and exception unwrapping
        normalizedDisp.Should().Contain("var allTasks = Task.WhenAll(tasks);");
        normalizedDisp.Should().Contain("await allTasks.ConfigureAwait(false);");
        normalizedDisp.Should().Contain("if (allTasks.Exception is { InnerExceptions.Count: > 0 } agg)");
        normalizedDisp.Should().Contain("throw new global::EricksonLopez.Mediator.NotificationHandlerAggregateException(agg.InnerExceptions);");

        // REM-05: Child service scope isolation per parallel handler
        normalizedDisp.Should().Contain("var scopeFactory = _sp.GetRequiredService<global::Microsoft.Extensions.DependencyInjection.IServiceScopeFactory>();");
        normalizedDisp.Should().Contain("await using var childScope = scopeFactory.CreateAsyncScope();");
    }

    [Fact]
    public void KillProof_ParallelNotification_ZeroHandlers_ReturnsCleanly()
    {
        var notif = new NotificationDefinition(
            "TestApp.EmptyParallelEvent",
            EquatableArray<string>.Empty,
            "Parallel",
            EquatableArray<HandlerDefinition>.Empty,
            "EmptyParallelEvent");

        var model = new MediatorModel(
            EquatableArray<HandlerDefinition>.Empty,
            EquatableArray<HandlerDefinition>.Empty,
            EquatableArray<HandlerDefinition>.Empty,
            new EquatableArray<NotificationDefinition>(new[] { notif }),
            EquatableArray<HandlerDefinition>.Empty,
            EquatableArray<BehaviorDefinition>.Empty,
            EquatableArray<string>.Empty,
            false);

        var code = DispatcherGenerator.Generate(model);
        code.Should().Contain("return;");
    }

    [Fact]
    public void KillProof_SequentialAggregateExceptions_CollectsAndThrows()
    {
        var source = @"
namespace TestApp
{
    [PublishStrategy(PublishStrategy.SequentialAggregateExceptions)]
    public class SeqAggEvent : INotification { }
    public class H1 : INotificationHandler<SeqAggEvent> { public ValueTask Handle(SeqAggEvent n, CancellationToken ct) => default; }
    public class H2 : INotificationHandler<SeqAggEvent> { public ValueTask Handle(SeqAggEvent n, CancellationToken ct) => default; }
}";
        var (disp, _, diags) = RunGenerator(source);
        diags.Where(d => d.Severity == DiagnosticSeverity.Error).Should().BeEmpty();

        var normalizedDisp = disp.Replace("\r\n", "\n");
        normalizedDisp.Should().Contain("List<Exception> exceptions = null;");
        normalizedDisp.Should().Contain("exceptions ??= new List<Exception>();");
        normalizedDisp.Should().Contain("if (exceptions is not null) throw new global::EricksonLopez.Mediator.NotificationHandlerAggregateException(exceptions);");
    }
}
