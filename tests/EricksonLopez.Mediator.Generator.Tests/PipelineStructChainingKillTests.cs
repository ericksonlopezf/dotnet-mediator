// Copyright © Erickson Lopez. MIT License.
using System;
using System.Collections.Immutable;
using System.Linq;
using AwesomeAssertions;
using Microsoft.CodeAnalysis;
using Xunit;

namespace EricksonLopez.Mediator.Generator.Tests;

/// <summary>
/// Kills Category A mutants in Cluster 5 & Cluster 6 (29 mutants in DispatcherGenerator.cs:245-260, 350-389).
/// Verifies struct generation, fields, ctor assignments, and Mutant 521 (if (i > 0) struct chaining).
/// </summary>
public class PipelineStructChainingKillTests
{
    private static (string DispatcherCode, string DiCode, ImmutableArray<Diagnostic> Diagnostics) RunGenerator(string source)
    {
        var compilation = RoslynTestHelper.CreateCompilation(source, "PipelineChainingComp");
        RoslynTestHelper.RunMediatorGenerator(compilation, out var outputCompilation, out var diagnostics);
        var dispTree = outputCompilation.SyntaxTrees.FirstOrDefault(t => t.FilePath.EndsWith("GeneratedMediator.g.cs"));
        var diTree = outputCompilation.SyntaxTrees.FirstOrDefault(t => t.FilePath.EndsWith("GeneratedMediatorExtensions.g.cs"));
        return (dispTree?.ToString() ?? string.Empty, diTree?.ToString() ?? string.Empty, diagnostics);
    }

    [Fact]
    public void KillProof_Cluster5_And_6_PipelineChainingAndMutant521()
    {
        var source = @"
[assembly: UseGlobalBehavior(typeof(TestApp.BehaviorOne<,>), 1)]
[assembly: UseGlobalBehavior(typeof(TestApp.BehaviorTwo<,>), 2)]

namespace TestApp
{
    public class OrderCmd : ICommand<int> { }
    public class OrderCmdHandler : ICommandHandler<OrderCmd, int>
    {
        public ValueTask<int> Handle(OrderCmd c, CancellationToken ct) => new(42);
    }
    public class BehaviorOne<TReq, TRes> : IPipelineBehavior<TReq, TRes>
    {
        public ValueTask<TRes> Handle<TNext>(TReq req, TNext next, CancellationToken ct) where TNext : struct, INext<TRes> => next.InvokeAsync();
    }
    public class BehaviorTwo<TReq, TRes> : IPipelineBehavior<TReq, TRes>
    {
        public ValueTask<TRes> Handle<TNext>(TReq req, TNext next, CancellationToken ct) where TNext : struct, INext<TRes> => next.InvokeAsync();
    }
}";
        var (disp, _, diags) = RunGenerator(source);
        diags.Where(d => d.Severity == DiagnosticSeverity.Error).Should().BeEmpty();

        var normalizedDisp = disp.Replace("\r\n", "\n");

        // Kills Mutant 521: if (i > 0) -> i < 0
        normalizedDisp.Should().Contain("var next1 = new TestApp_OrderCmdBehavior1Next(b1, handlerNext, req, cancellationToken);");
        normalizedDisp.Should().Contain("var result = b0.Handle(req, next1, cancellationToken);");

        // Kills Cluster 5: Struct fields and constructor assignments
        normalizedDisp.Should().Contain("internal readonly struct TestApp_OrderCmdBehavior1Next : INext<int>");
        normalizedDisp.Should().Contain("private readonly global::TestApp.BehaviorTwo<global::TestApp.OrderCmd, int> _behavior;");
        normalizedDisp.Should().Contain("private readonly TestApp_OrderCmdHandlerNext _next;");
        normalizedDisp.Should().Contain("_behavior = behavior;");
        normalizedDisp.Should().Contain("_next = next;");
        normalizedDisp.Should().Contain("_request = request;");
        normalizedDisp.Should().Contain("_ct = ct;");
    }

    [Fact]
    public void KillProof_NotificationPipeline_StructChainingAndDelegation()
    {
        var source = @"
[assembly: UseGlobalBehavior(typeof(TestApp.NotifBehaviorOne<>), 1)]
[assembly: UseGlobalBehavior(typeof(TestApp.NotifBehaviorTwo<>), 2)]

namespace TestApp
{
    public class UserCreatedEvt : INotification { }
    public class UserCreatedHandler : INotificationHandler<UserCreatedEvt>
    {
        public ValueTask Handle(UserCreatedEvt e, CancellationToken ct) => default;
    }
    public class NotifBehaviorOne<TNotif> : INotificationBehavior<TNotif> where TNotif : INotification
    {
        public ValueTask Handle<TNext>(TNotif n, TNext next, CancellationToken ct) where TNext : struct, INext => next.InvokeAsync();
    }
    public class NotifBehaviorTwo<TNotif> : INotificationBehavior<TNotif> where TNotif : INotification
    {
        public ValueTask Handle<TNext>(TNotif n, TNext next, CancellationToken ct) where TNext : struct, INext => next.InvokeAsync();
    }
}";
        var (disp, _, diags) = RunGenerator(source);
        diags.Where(d => d.Severity == DiagnosticSeverity.Error).Should().BeEmpty();

        var normalizedDisp = disp.Replace("\r\n", "\n");

        normalizedDisp.Should().Contain("internal readonly struct TestApp_UserCreatedEvtBehavior1Next : INext");
        normalizedDisp.Should().Contain("private readonly global::TestApp.NotifBehaviorTwo<global::TestApp.UserCreatedEvt> _behavior;");
        normalizedDisp.Should().Contain("private readonly TestApp_UserCreatedEvtNotificationNext _next;");
        normalizedDisp.Should().Contain("var next1 = new TestApp_UserCreatedEvtBehavior1Next(b1, handlerNext, n, cancellationToken);");
        normalizedDisp.Should().Contain("await b0.Handle(n, next1, cancellationToken).ConfigureAwait(false);");
    }
}
