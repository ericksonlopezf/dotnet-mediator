// Copyright © Erickson Lopez. MIT License.
using System;
using System.Linq;
using System.Threading.Tasks;
using EricksonLopez.Mediator.Generator.Analyzers;
using Microsoft.CodeAnalysis;
using Xunit;

namespace EricksonLopez.Mediator.Generator.Tests;

public class DiagnosticTests_ELM012_ELM013
{
    private static Compilation CreateCompilation(string source) =>
        RoslynTestHelper.CreateCompilation(source, "AnalyzerTestsComp");

    // ELM012: StaticMediator Captive Dependency & Lifetime Tests (REM-04)

    [Fact]
    public async Task StaticMediator_RegisterCommandHandler_WithDbContext_EmitsELM012()
    {
        string source = @"
using EricksonLopez.Mediator;

namespace TestApp
{
    public class SimulatedDbContext : System.IDisposable
    {
        public void Dispose() {}
    }

    public record SaveOrderCommand(string OrderId) : ICommand<int>;

    public class SaveOrderCommandHandler : ICommandHandler<SaveOrderCommand, int>
    {
        private readonly SimulatedDbContext _db;
        public SaveOrderCommandHandler(SimulatedDbContext db) => _db = db;
        public System.Threading.Tasks.ValueTask<int> Handle(SaveOrderCommand cmd, System.Threading.CancellationToken ct) => new(1);
    }

    public static class App
    {
        public static void Init()
        {
            var db = new SimulatedDbContext();
            StaticMediator.RegisterCommandHandler(new SaveOrderCommandHandler(db));
        }
    }
}";
        var compilation = CreateCompilation(source);
        var analyzer = new StaticMediatorCaptiveDependencyAnalyzer();
        var diags = await RoslynTestHelper.RunAnalyzerAsync(compilation, analyzer);

        RoslynTestHelper.AssertDiagnostic(
            diags,
            "ELM012",
            DiagnosticSeverity.Warning,
            "Captive Scoped Dependency or Disposable Handler in StaticMediator",
            "injects DbContext dependency 'db'");
    }

    [Fact]
    public async Task StaticMediator_RegisterCommandHandler_WithIDisposableHandler_EmitsELM012()
    {
        string source = @"
using EricksonLopez.Mediator;

namespace TestApp
{
    public record MyCommand : ICommand<int>;

    public class DisposableCommandHandler : ICommandHandler<MyCommand, int>, System.IDisposable
    {
        public System.Threading.Tasks.ValueTask<int> Handle(MyCommand cmd, System.Threading.CancellationToken ct) => new(1);
        public void Dispose() {}
    }

    public static class App
    {
        public static void Init()
        {
            StaticMediator.RegisterCommandHandler(new DisposableCommandHandler());
        }
    }
}";
        var compilation = CreateCompilation(source);
        var analyzer = new StaticMediatorCaptiveDependencyAnalyzer();
        var diags = await RoslynTestHelper.RunAnalyzerAsync(compilation, analyzer);

        RoslynTestHelper.AssertDiagnostic(
            diags,
            "ELM012",
            DiagnosticSeverity.Warning,
            "Captive Scoped Dependency or Disposable Handler in StaticMediator",
            "implements IDisposable or IAsyncDisposable");
    }

    [Fact]
    public async Task StaticMediator_RegisterQueryHandler_WithScopedLifetime_EmitsELM012()
    {
        string source = @"
using EricksonLopez.Mediator;

namespace TestApp
{
    public record MyQuery : IQuery<int>;

    [ServiceLifetime(HandlerLifetime.Scoped)]
    public class ScopedQueryHandler : IQueryHandler<MyQuery, int>
    {
        public System.Threading.Tasks.ValueTask<int> Handle(MyQuery qry, System.Threading.CancellationToken ct) => new(1);
    }

    public static class App
    {
        public static void Init()
        {
            StaticMediator.RegisterQueryHandler(new ScopedQueryHandler());
        }
    }
}";
        var compilation = CreateCompilation(source);
        var analyzer = new StaticMediatorCaptiveDependencyAnalyzer();
        var diags = await RoslynTestHelper.RunAnalyzerAsync(compilation, analyzer);

        RoslynTestHelper.AssertDiagnostic(
            diags,
            "ELM012",
            DiagnosticSeverity.Warning,
            "Captive Scoped Dependency or Disposable Handler in StaticMediator",
            "is declared with Scoped lifetime");
    }

    [Fact]
    public async Task StaticMediator_RegisterNotificationHandler_WithDisposableDependency_EmitsELM012()
    {
        string source = @"
using EricksonLopez.Mediator;

namespace TestApp
{
    public record MyEvent : INotification;

    public class MyResource : System.IDisposable
    {
        public void Dispose() {}
    }

    public class MyNotifHandler : INotificationHandler<MyEvent>
    {
        public MyNotifHandler(MyResource res) {}
        public System.Threading.Tasks.ValueTask Handle(MyEvent n, System.Threading.CancellationToken ct) => default;
    }

    public static class App
    {
        public static void Init()
        {
            StaticMediator.RegisterNotificationHandler(new MyNotifHandler(new MyResource()));
        }
    }
}";
        var compilation = CreateCompilation(source);
        var analyzer = new StaticMediatorCaptiveDependencyAnalyzer();
        var diags = await RoslynTestHelper.RunAnalyzerAsync(compilation, analyzer);

        RoslynTestHelper.AssertDiagnostic(
            diags,
            "ELM012",
            DiagnosticSeverity.Warning,
            "Captive Scoped Dependency or Disposable Handler in StaticMediator",
            "injects disposable dependency 'res'");
    }

    [Fact]
    public async Task StaticMediator_RegisterCommandHandler_StatelessPure_EmitsNoDiagnostic()
    {
        string source = @"
using EricksonLopez.Mediator;

namespace TestApp
{
    public record MyCommand : ICommand<int>;

    public class PureCommandHandler : ICommandHandler<MyCommand, int>
    {
        public System.Threading.Tasks.ValueTask<int> Handle(MyCommand cmd, System.Threading.CancellationToken ct) => new(42);
    }

    public static class App
    {
        public static void Init()
        {
            StaticMediator.RegisterCommandHandler(new PureCommandHandler());
        }
    }
}";
        var compilation = CreateCompilation(source);
        var analyzer = new StaticMediatorCaptiveDependencyAnalyzer();
        var diags = await RoslynTestHelper.RunAnalyzerAsync(compilation, analyzer);

        Assert.Empty(diags);
    }

    // ELM013: Immutability Analyzer Tests (REM-14)

    [Fact]
    public async Task MutableCommand_WithPublicSetters_EmitsELM013()
    {
        string source = @"
using EricksonLopez.Mediator;

namespace TestApp
{
    public class MutableTransferCommand : ICommand<bool>
    {
        public string DestinationAccount { get; set; } = ""LegitimateAccount"";
        public decimal Amount { get; set; } = 1000m;
    }
}";
        var compilation = CreateCompilation(source);
        var analyzer = new ImmutabilityAnalyzer();
        var diags = await RoslynTestHelper.RunAnalyzerAsync(compilation, analyzer);

        Assert.Equal(2, diags.Length);
        Assert.All(diags, d =>
        {
            Assert.Equal("ELM013", d.Id);
            Assert.Equal("Design", d.Descriptor.Category);
            Assert.Equal(DiagnosticSeverity.Warning, d.Severity);
            Assert.Equal("Message Contract Must Be Immutable", d.Descriptor.Title.ToString());
        });
        Assert.Contains(diags, d => d.GetMessage().Contains("DestinationAccount") && d.GetMessage().Contains("mutable setter"));
        Assert.Contains(diags, d => d.GetMessage().Contains("Amount") && d.GetMessage().Contains("mutable setter"));
    }

    [Fact]
    public async Task MutableQuery_WithPublicSetter_EmitsELM013()
    {
        string source = @"
using EricksonLopez.Mediator;

namespace TestApp
{
    public class MutableGetOrderQuery : IQuery<int>
    {
        public int OrderId { get; set; }
    }
}";
        var compilation = CreateCompilation(source);
        var analyzer = new ImmutabilityAnalyzer();
        var diags = await RoslynTestHelper.RunAnalyzerAsync(compilation, analyzer);

        var d = Assert.Single(diags);
        Assert.Equal("ELM013", d.Id);
        Assert.Contains("OrderId", d.GetMessage());
    }

    [Fact]
    public async Task MutableNotification_WithPublicSetter_EmitsELM013()
    {
        string source = @"
using EricksonLopez.Mediator;

namespace TestApp
{
    public class MutableOrderPlacedNotification : INotification
    {
        public string OrderId { get; set; }
    }
}";
        var compilation = CreateCompilation(source);
        var analyzer = new ImmutabilityAnalyzer();
        var diags = await RoslynTestHelper.RunAnalyzerAsync(compilation, analyzer);

        var d = Assert.Single(diags);
        Assert.Equal("ELM013", d.Id);
        Assert.Contains("OrderId", d.GetMessage());
    }

    [Fact]
    public async Task NonReadonlyStructCommand_EmitsELM013()
    {
        string source = @"
using EricksonLopez.Mediator;

namespace TestApp
{
    public struct MutableStructCommand : ICommand<int>
    {
        public int Value { get; init; }
    }
}";
        var compilation = CreateCompilation(source);
        var analyzer = new ImmutabilityAnalyzer();
        var diags = await RoslynTestHelper.RunAnalyzerAsync(compilation, analyzer);

        var d = Assert.Single(diags);
        Assert.Equal("ELM013", d.Id);
        Assert.Contains("struct is not marked 'readonly'", d.GetMessage());
    }

    [Fact]
    public async Task MutableFieldOnCommand_EmitsELM013()
    {
        string source = @"
using EricksonLopez.Mediator;

namespace TestApp
{
    public class FieldCommand : ICommand<int>
    {
        public int Counter;
    }
}";
        var compilation = CreateCompilation(source);
        var analyzer = new ImmutabilityAnalyzer();
        var diags = await RoslynTestHelper.RunAnalyzerAsync(compilation, analyzer);

        var d = Assert.Single(diags);
        Assert.Equal("ELM013", d.Id);
        Assert.Contains("field 'Counter' is not marked readonly", d.GetMessage());
    }

    [Fact]
    public async Task ImmutablePositionalRecord_EmitsNoDiagnostic()
    {
        string source = @"
using EricksonLopez.Mediator;

namespace TestApp
{
    public sealed record SaveOrderCommand(string OrderId, decimal Amount) : ICommand<int>;
}";
        var compilation = CreateCompilation(source);
        var analyzer = new ImmutabilityAnalyzer();
        var diags = await RoslynTestHelper.RunAnalyzerAsync(compilation, analyzer);

        Assert.Empty(diags);
    }

    [Fact]
    public async Task ImmutableReadonlyRecordStruct_EmitsNoDiagnostic()
    {
        string source = @"
using EricksonLopez.Mediator;

namespace TestApp
{
    public readonly record struct PingCommand(int Step) : ICommand<int>;
}";
        var compilation = CreateCompilation(source);
        var analyzer = new ImmutabilityAnalyzer();
        var diags = await RoslynTestHelper.RunAnalyzerAsync(compilation, analyzer);

        Assert.Empty(diags);
    }

    [Fact]
    public async Task ImmutableClassWithInitProperties_EmitsNoDiagnostic()
    {
        string source = @"
using EricksonLopez.Mediator;

namespace TestApp
{
    public class ImmutableTransferCommand : ICommand<bool>
    {
        public string DestinationAccount { get; init; } = ""Legitimate"";
        public decimal Amount { get; init; } = 1000m;
    }
}";
        var compilation = CreateCompilation(source);
        var analyzer = new ImmutabilityAnalyzer();
        var diags = await RoslynTestHelper.RunAnalyzerAsync(compilation, analyzer);

        Assert.Empty(diags);
    }

    [Fact]
    public async Task NonMediatorClass_WithMutableProperties_EmitsNoDiagnostic()
    {
        string source = @"
namespace TestApp
{
    public class Customer
    {
        public string Name { get; set; }
        public int Age { get; set; }
    }
}";
        var compilation = CreateCompilation(source);
        var analyzer = new ImmutabilityAnalyzer();
        var diags = await RoslynTestHelper.RunAnalyzerAsync(compilation, analyzer);

        Assert.Empty(diags);
    }
}
