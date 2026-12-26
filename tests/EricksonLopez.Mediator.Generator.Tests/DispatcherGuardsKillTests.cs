// Copyright © Erickson Lopez. MIT License.
using System;
using System.Collections.Immutable;
using System.Linq;
using AwesomeAssertions;
using Microsoft.CodeAnalysis;
using Xunit;

namespace EricksonLopez.Mediator.Generator.Tests;

/// <summary>
/// Kills Category A mutants in Cluster 1 & Cluster 2 (22 mutants in DispatcherGenerator.cs:63-167).
/// Verifies null guards, cancellation checks, and default failure messages across all dispatch endpoints.
/// </summary>
public class DispatcherGuardsKillTests
{
    private static (string DispatcherCode, string DiCode, ImmutableArray<Diagnostic> Diagnostics) RunGenerator(string source)
    {
        var compilation = RoslynTestHelper.CreateCompilation(source, "DispatcherGuardsComp");
        RoslynTestHelper.RunMediatorGenerator(compilation, out var outputCompilation, out var diagnostics);
        var dispTree = outputCompilation.SyntaxTrees.FirstOrDefault(t => t.FilePath.EndsWith("GeneratedMediator.g.cs"));
        var diTree = outputCompilation.SyntaxTrees.FirstOrDefault(t => t.FilePath.EndsWith("GeneratedMediatorExtensions.g.cs"));
        return (dispTree?.ToString() ?? string.Empty, diTree?.ToString() ?? string.Empty, diagnostics);
    }

    [Fact]
    public void KillProof_Cluster1_And_2_DispatcherGuardsAndCancellation()
    {
        var source = @"
namespace TestApp
{
    public class SampleCmd : ICommand<int> { }
    public class SampleCmdHandler : ICommandHandler<SampleCmd, int>
    {
        public ValueTask<int> Handle(SampleCmd c, CancellationToken ct) => new(1);
    }
    public class SampleQry : IQuery<string> { }
    public class SampleQryHandler : IQueryHandler<SampleQry, string>
    {
        public ValueTask<string> Handle(SampleQry q, CancellationToken ct) => new(""ok"");
    }
    public class SampleEvt : INotification { }
    public class SampleEvtHandler : INotificationHandler<SampleEvt>
    {
        public ValueTask Handle(SampleEvt e, CancellationToken ct) => default;
    }
    public class SampleStream : IStreamRequest<int> { }
    public class SampleStreamHandler : IStreamRequestHandler<SampleStream, int>
    {
        public async IAsyncEnumerable<int> Handle(SampleStream s, [System.Runtime.CompilerServices.EnumeratorCancellation] CancellationToken ct)
        {
            yield return 1;
        }
    }
}";
        var (disp, di, diags) = RunGenerator(source);
        diags.Where(d => d.Severity == DiagnosticSeverity.Error).Should().BeEmpty();

        var normalizedDisp = disp.Replace("\r\n", "\n");

        // Kills Cluster 1: Parameter null guards (interface and generic static monomorphized)
        normalizedDisp.Should().Contain("ArgumentNullException.ThrowIfNull(command);");
        normalizedDisp.Should().Contain("if (default(TCommand) is null && command is null) throw new ArgumentNullException(nameof(command));");
        normalizedDisp.Should().Contain("ArgumentNullException.ThrowIfNull(query);");
        normalizedDisp.Should().Contain("if (default(TQuery) is null && query is null) throw new ArgumentNullException(nameof(query));");
        normalizedDisp.Should().Contain("ArgumentNullException.ThrowIfNull(notification);");
        normalizedDisp.Should().Contain("ArgumentNullException.ThrowIfNull(request);");

        // Kills Cluster 2: Cancellation checks across all entry points
        int cancelChecks = normalizedDisp.Split("cancellationToken.ThrowIfCancellationRequested();").Length - 1;
        cancelChecks.Should().BeGreaterThanOrEqualTo(6, "All dispatch methods must enforce cancellation check!");

        // Missing handler exceptions
        normalizedDisp.Should().Contain("throw new InvalidOperationException($\"ELM001: No command handler found for {command.GetType()}\");");
        normalizedDisp.Should().Contain("throw new InvalidOperationException($\"ELM001: No query handler found for {query.GetType()}\");");
        normalizedDisp.Should().Contain("throw new InvalidOperationException($\"ELM009: No stream handler found for {request.GetType()}\");");
    }

    [Fact]
    public void KillProof_StaticMediatorDelegates_AreEmittedProperly()
    {
        var source = @"
namespace TestApp
{
    public class DummyCmd : ICommand<int> { }
    public class DummyCmdHandler : ICommandHandler<DummyCmd, int>
    {
        public ValueTask<int> Handle(DummyCmd c, CancellationToken ct) => new(42);
    }
}";
        var (disp, _, diags) = RunGenerator(source);
        diags.Where(d => d.Severity == DiagnosticSeverity.Error).Should().BeEmpty();

        var normalizedDisp = disp.Replace("\r\n", "\n");
        normalizedDisp.Should().Contain("StaticMediator.SendCommand<TCommand, TResponse>(command, cancellationToken);");
        normalizedDisp.Should().Contain("StaticMediator.SendQuery<TQuery, TResponse>(query, cancellationToken);");
        normalizedDisp.Should().Contain("StaticMediator.Publish(notification, cancellationToken);");
    }
}
