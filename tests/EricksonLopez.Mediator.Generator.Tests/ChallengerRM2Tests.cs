// Copyright © Erickson Lopez. MIT License.
using System;
using System.Collections.Generic;
using System.Collections.Immutable;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Threading.Tasks;
using EricksonLopez.Mediator.Generator.Analyzers;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Xunit;

namespace EricksonLopez.Mediator.Generator.Tests;

/// <summary>
/// Adversarial challenger empirical tests for Milestone RM2:
/// - REM-09: Roslyn Incremental Generator Caching & Memory Leaks (RS1038)
/// - ELM012: Captive Dependencies in StaticMediator
/// - ELM013: Message Contract Immutability
/// </summary>
public class ChallengerRM2Tests
{
    private static Compilation CreateCompilation(string source, string assemblyName = "ChallengerComp") =>
        RoslynTestHelper.CreateCompilation(source, assemblyName);

    // PART 1: REM-09 Roslyn Incremental Generator Caching Verification

    [Fact]
    public void IncrementalCaching_EditingWhitespaceOrComments_ProducesCachedOutputs()
    {
        // ARRANGE: A valid compilation with a command, handler, and query
        const string initialSource = @"
namespace DemoApp;

public record PingCommand(int Value) : ICommand<int>;

public class PingCommandHandler : ICommandHandler<PingCommand, int>
{
    public ValueTask<int> Handle(PingCommand cmd, System.Threading.CancellationToken ct) => new(cmd.Value * 2);
}
";
        var compilation = CreateCompilation(initialSource, "CacheTestComp");

        var generator = new MediatorSourceGenerator();
        GeneratorDriver driver = CSharpGeneratorDriver.Create(
            generators: new[] { generator.AsSourceGenerator() },
            driverOptions: new GeneratorDriverOptions(
                disabledOutputs: IncrementalGeneratorOutputKind.None,
                trackIncrementalGeneratorSteps: true
            )
        );

        // ACT 1: Initial run
        driver = driver.RunGenerators(compilation);
        var runResult1 = driver.GetRunResult();

        Assert.Equal(2, runResult1.GeneratedTrees.Length); // GeneratedMediator.g.cs and GeneratedMediatorExtensions.g.cs
        Assert.Empty(runResult1.Diagnostics);

        // ACT 2: Modify whitespace and add comments to the existing syntax tree
        var originalTree = compilation.SyntaxTrees.First();
        var modifiedSourceWithComment = originalTree.ToString() + "\n// This is an arbitrary comment added by a developer in the IDE\n   \n";
        var updatedTree = CSharpSyntaxTree.ParseText(modifiedSourceWithComment);
        var updatedCompilation = compilation.ReplaceSyntaxTree(originalTree, updatedTree);

        driver = driver.RunGenerators(updatedCompilation);
        var runResult2 = driver.GetRunResult();

        // ASSERT: Outputs must be Cached!
        var genResult = Assert.Single(runResult2.Results);
        Assert.NotEmpty(genResult.TrackedOutputSteps);

        // TrackedOutputSteps contains "SourceOutput"
        Assert.True(genResult.TrackedOutputSteps.TryGetValue("SourceOutput", out var sourceOutputSteps),
            "SourceOutput step must be present in TrackedOutputSteps");

        var allOutputs = sourceOutputSteps.SelectMany(s => s.Outputs).ToList();
        Assert.NotEmpty(allOutputs);

        foreach (var (value, reason) in allOutputs)
        {
            Assert.True(
                reason == IncrementalStepRunReason.Cached || reason == IncrementalStepRunReason.Unchanged,
                $"Expected output step reason to be Cached or Unchanged on comment/whitespace edit, but was '{reason}'.");
        }
    }

    [Fact]
    public void IncrementalCaching_AddingUnrelatedNonMediatorFile_ProducesCachedOutputs()
    {
        // ARRANGE: A valid compilation with a command and handler
        const string initialSource = @"
namespace DemoApp;

public record PingCommand(int Value) : ICommand<int>;

public class PingCommandHandler : ICommandHandler<PingCommand, int>
{
    public ValueTask<int> Handle(PingCommand cmd, System.Threading.CancellationToken ct) => new(cmd.Value * 2);
}
";
        var compilation = CreateCompilation(initialSource, "CacheTestComp2");

        var generator = new MediatorSourceGenerator();
        GeneratorDriver driver = CSharpGeneratorDriver.Create(
            generators: new[] { generator.AsSourceGenerator() },
            driverOptions: new GeneratorDriverOptions(
                disabledOutputs: IncrementalGeneratorOutputKind.None,
                trackIncrementalGeneratorSteps: true
            )
        );

        // Run 1
        driver = driver.RunGenerators(compilation);

        // Add completely unrelated non-mediator file
        const string unrelatedFile = @"
namespace DemoApp.Utilities;

public static class MathHelper
{
    public static int Add(int a, int b) => a + b;
    public static int Square(int x) => x * x;
}
";
        var unrelatedTree = CSharpSyntaxTree.ParseText(unrelatedFile);
        var updatedCompilation = compilation.AddSyntaxTrees(unrelatedTree);

        // Run 2
        driver = driver.RunGenerators(updatedCompilation);
        var runResult2 = driver.GetRunResult();

        var genResult = Assert.Single(runResult2.Results);
        Assert.True(genResult.TrackedOutputSteps.TryGetValue("SourceOutput", out var sourceOutputSteps));

        var allOutputs = sourceOutputSteps.SelectMany(s => s.Outputs).ToList();
        Assert.NotEmpty(allOutputs);

        foreach (var (value, reason) in allOutputs)
        {
            Assert.True(
                reason == IncrementalStepRunReason.Cached || reason == IncrementalStepRunReason.Unchanged,
                $"Adding unrelated code must keep mediator generation Cached or Unchanged, but was '{reason}'.");
        }
    }

    [Fact]
    public void IncrementalCaching_ModifyingMediatorHandler_ReexecutesGeneration()
    {
        // ARRANGE: A valid compilation with a command and handler
        const string initialSource = @"
namespace DemoApp;

public record PingCommand(int Value) : ICommand<int>;

public class PingCommandHandler : ICommandHandler<PingCommand, int>
{
    public ValueTask<int> Handle(PingCommand cmd, System.Threading.CancellationToken ct) => new(cmd.Value * 2);
}
";
        var compilation = CreateCompilation(initialSource, "CacheTestComp3");

        var generator = new MediatorSourceGenerator();
        GeneratorDriver driver = CSharpGeneratorDriver.Create(
            generators: new[] { generator.AsSourceGenerator() },
            driverOptions: new GeneratorDriverOptions(
                disabledOutputs: IncrementalGeneratorOutputKind.None,
                trackIncrementalGeneratorSteps: true
            )
        );

        // Run 1
        driver = driver.RunGenerators(compilation);

        // ACT: Add a NEW command and handler (modifying mediator model)
        const string additionalHandler = @"
using System;
using System.Threading;
using System.Threading.Tasks;
using EricksonLopez.Mediator;

namespace DemoApp;

public record PongQuery(string Msg) : IQuery<string>;

public class PongQueryHandler : IQueryHandler<PongQuery, string>
{
    public ValueTask<string> Handle(PongQuery q, System.Threading.CancellationToken ct) => new(""pong:"" + q.Msg);
}
";
        var updatedCompilation = compilation.AddSyntaxTrees(CSharpSyntaxTree.ParseText(additionalHandler));

        // Run 2
        driver = driver.RunGenerators(updatedCompilation);
        var runResult2 = driver.GetRunResult();

        var genResult = Assert.Single(runResult2.Results);
        Assert.True(genResult.TrackedOutputSteps.TryGetValue("SourceOutput", out var sourceOutputSteps));

        var reasons = sourceOutputSteps.SelectMany(s => s.Outputs).Select(o => o.Reason).ToList();

        // Must NOT be Cached: model changed, so outputs are modified or new
        Assert.Contains(reasons, r => r == IncrementalStepRunReason.Modified || r == IncrementalStepRunReason.New);
    }

    // PART 2: Symbol-Free Model Inspection & RS1038 Violation Check

    [Fact]
    public void IntermediateModels_DoNotRetain_Compilation_Or_ISymbol_References()
    {
        var asm = typeof(MediatorModel).Assembly;
        var modelTypes = new[]
        {
            asm.GetType("EricksonLopez.Mediator.Generator.MediatorGeneratorResult")!,
            asm.GetType("EricksonLopez.Mediator.Generator.MediatorModel")!,
            asm.GetType("EricksonLopez.Mediator.Generator.HandlerDefinition")!,
            asm.GetType("EricksonLopez.Mediator.Generator.BehaviorDefinition")!,
            asm.GetType("EricksonLopez.Mediator.Generator.NotificationDefinition")!,
            asm.GetType("EricksonLopez.Mediator.Generator.PropertyValidation")!,
            asm.GetType("EricksonLopez.Mediator.Generator.DiagnosticInfo")!
        };

        var disallowedTypes = new[]
        {
            typeof(Compilation),
            typeof(ISymbol),
            typeof(INamedTypeSymbol),
            typeof(IMethodSymbol),
            typeof(IPropertySymbol),
            typeof(IFieldSymbol),
            typeof(ITypeSymbol),
            typeof(SyntaxNode),
            typeof(SyntaxTree)
        };

        foreach (var type in modelTypes)
        {
            Assert.NotNull(type);

            // Inspect all fields (including compiler-generated backing fields for records)
            var fields = type.GetFields(BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Instance);
            foreach (var field in fields)
            {
                var fieldType = field.FieldType;

                // Check direct type
                foreach (var disallowed in disallowedTypes)
                {
                    Assert.False(
                        disallowed.IsAssignableFrom(fieldType),
                        $"Model type '{type.Name}' has field '{field.Name}' of type '{fieldType.FullName}' which is assignable to '{disallowed.FullName}'! (RS1038 violation)");
                }

                // Check generic type arguments (e.g. EquatableArray<T>, List<T>)
                if (fieldType.IsGenericType)
                {
                    foreach (var arg in fieldType.GetGenericArguments())
                    {
                        foreach (var disallowed in disallowedTypes)
                        {
                            Assert.False(
                                disallowed.IsAssignableFrom(arg),
                                $"Model type '{type.Name}' has field '{field.Name}' with generic argument '{arg.FullName}' which is assignable to '{disallowed.FullName}'! (RS1038 violation)");
                        }
                    }
                }
            }
        }
    }

    [Fact]
    public void DirectoryBuildProps_DoesNotSuppress_RS1038()
    {
        var dir = new DirectoryInfo(Directory.GetCurrentDirectory());
        string? propsPath = null;
        while (dir != null)
        {
            var candidate = Path.Combine(dir.FullName, "Directory.Build.props");
            if (File.Exists(candidate))
            {
                propsPath = candidate;
                break;
            }
            dir = dir.Parent;
        }

        Assert.NotNull(propsPath);
        var content = File.ReadAllText(propsPath);

        // Find NoWarn element
        var noWarnLines = content.Split('\n').Where(l => l.Contains("<NoWarn>")).ToList();
        foreach (var line in noWarnLines)
        {
            Assert.DoesNotContain("RS1038", line);
        }
    }

    // PART 3: ELM012 Captive Dependency Analyzer Stress Tests

    [Fact]
    public async Task ELM012_HandlerWithIDisposableInheritedFromBase_EmitsELM012()
    {
        const string source = @"
namespace TestApp;

public abstract class BaseDisposableHandler : System.IDisposable
{
    public void Dispose() {}
}

public record MyCommand : ICommand<int>;

public class DerivedCommandHandler : BaseDisposableHandler, ICommandHandler<MyCommand, int>
{
    public ValueTask<int> Handle(MyCommand cmd, System.Threading.CancellationToken ct) => new(1);
}

public static class App
{
    public static void Run()
    {
        StaticMediator.RegisterCommandHandler(new DerivedCommandHandler());
    }
}
";
        var compilation = CreateCompilation(source);
        var diags = await RoslynTestHelper.RunAnalyzerAsync(compilation, new StaticMediatorCaptiveDependencyAnalyzer());

        var d = Assert.Single(diags);
        Assert.Equal("ELM012", d.Id);
        Assert.Contains("DerivedCommandHandler", d.GetMessage());
        Assert.Contains("implements IDisposable or IAsyncDisposable", d.GetMessage());
    }

    [Fact]
    public async Task ELM012_HandlerWithIAsyncDisposable_EmitsELM012()
    {
        const string source = @"
namespace TestApp;

public record MyCommand : ICommand<int>;

public class AsyncDisposableHandler : ICommandHandler<MyCommand, int>, System.IAsyncDisposable
{
    public ValueTask<int> Handle(MyCommand cmd, System.Threading.CancellationToken ct) => new(1);
    public ValueTask DisposeAsync() => default;
}

public static class App
{
    public static void Run()
    {
        StaticMediator.RegisterCommandHandler(new AsyncDisposableHandler());
    }
}
";
        var compilation = CreateCompilation(source);
        var diags = await RoslynTestHelper.RunAnalyzerAsync(compilation, new StaticMediatorCaptiveDependencyAnalyzer());

        var d = Assert.Single(diags);
        Assert.Equal("ELM012", d.Id);
        Assert.Contains("AsyncDisposableHandler", d.GetMessage());
    }

    [Fact]
    public async Task ELM012_HandlerWithCustomDbContextProperty_EmitsELM012()
    {
        const string source = @"
namespace TestApp;

public class AppDbContext : System.IDisposable
{
    public void Dispose() {}
}

public record MyQuery : IQuery<string>;

public class DbHoldingQueryHandler : IQueryHandler<MyQuery, string>
{
    public AppDbContext Database { get; set; } = new AppDbContext();
    public ValueTask<string> Handle(MyQuery q, System.Threading.CancellationToken ct) => new(""ok"");
}

public static class App
{
    public static void Run()
    {
        StaticMediator.RegisterQueryHandler(new DbHoldingQueryHandler());
    }
}
";
        var compilation = CreateCompilation(source);
        var diags = await RoslynTestHelper.RunAnalyzerAsync(compilation, new StaticMediatorCaptiveDependencyAnalyzer());

        var d = Assert.Single(diags);
        Assert.Equal("ELM012", d.Id);
        Assert.Contains("DbHoldingQueryHandler", d.GetMessage());
        Assert.Contains("DbContext", d.GetMessage());
    }

    [Fact]
    public async Task ELM012_HandlerRegisteredViaLocalVariable_EmitsELM012()
    {
        const string source = @"
namespace TestApp;

public class MyDbContext : System.IDisposable
{
    public void Dispose() {}
}

public record MyCommand : ICommand<int>;

public class OrderHandler : ICommandHandler<MyCommand, int>
{
    public OrderHandler(MyDbContext db) {}
    public ValueTask<int> Handle(MyCommand cmd, System.Threading.CancellationToken ct) => new(1);
}

public static class App
{
    public static void Run()
    {
        var db = new MyDbContext();
        var handler = new OrderHandler(db);
        StaticMediator.RegisterCommandHandler(handler);
    }
}
";
        var compilation = CreateCompilation(source);
        var diags = await RoslynTestHelper.RunAnalyzerAsync(compilation, new StaticMediatorCaptiveDependencyAnalyzer());

        var d = Assert.Single(diags);
        Assert.Equal("ELM012", d.Id);
        Assert.Contains("OrderHandler", d.GetMessage());
    }

    // PART 4: ELM013 Immutability Analyzer Stress Tests

    [Fact]
    public async Task ELM013_InternalOrProtectedSetter_EmitsELM013()
    {
        const string source = @"
namespace TestApp;

public class SemiMutableCommand : ICommand<int>
{
    internal int InternalValue { get; set; }
    protected int ProtectedValue { get; set; }
}
";
        var compilation = CreateCompilation(source);
        var diags = await RoslynTestHelper.RunAnalyzerAsync(compilation, new ImmutabilityAnalyzer());

        Assert.Equal(2, diags.Length);
        Assert.All(diags, d =>
        {
            Assert.Equal("ELM013", d.Id);
            Assert.Contains("mutable setter", d.GetMessage());
        });
    }

    [Fact]
    public async Task ELM013_PrivateSetter_DoesNotEmitELM013()
    {
        const string source = @"
namespace TestApp;

public class EncapsulatedCommand : ICommand<int>
{
    public EncapsulatedCommand(int val) => Value = val;
    public int Value { get; private set; }
}
";
        var compilation = CreateCompilation(source);
        var diags = await RoslynTestHelper.RunAnalyzerAsync(compilation, new ImmutabilityAnalyzer());

        Assert.Empty(diags);
    }

    [Fact]
    public async Task ELM013_IStreamRequest_WithMutableProperty_EmitsELM013()
    {
        const string source = @"
namespace TestApp;

public class MutableStreamRequest : IStreamRequest<string>
{
    public string StreamId { get; set; } = string.Empty;
}
";
        var compilation = CreateCompilation(source);
        var diags = await RoslynTestHelper.RunAnalyzerAsync(compilation, new ImmutabilityAnalyzer());

        var d = Assert.Single(diags);
        Assert.Equal("ELM013", d.Id);
        Assert.Contains("StreamId", d.GetMessage());
        Assert.Contains("mutable setter", d.GetMessage());
    }

    [Fact]
    public async Task ELM013_NonReadonlyStructWithFields_EmitsELM013()
    {
        const string source = @"
namespace TestApp;

public struct FieldStructCommand : ICommand<int>
{
    public int Count;
}
";
        var compilation = CreateCompilation(source);
        var diags = await RoslynTestHelper.RunAnalyzerAsync(compilation, new ImmutabilityAnalyzer());

        // Should report both non-readonly struct and mutable field Count
        Assert.True(diags.Length >= 2);
        Assert.Contains(diags, d => d.GetMessage().Contains("struct is not marked 'readonly'"));
        Assert.Contains(diags, d => d.GetMessage().Contains("field 'Count' is not marked readonly"));
    }

    [Fact]
    public void IncrementalCaching_EditingHandlerMethodBodyStatements_ProducesCachedOutputs()
    {
        // ARRANGE: A valid compilation with a command and handler
        const string initialSource = @"
namespace DemoApp;

public record ComputeCommand(int X) : ICommand<int>;

public class ComputeCommandHandler : ICommandHandler<ComputeCommand, int>
{
    public ValueTask<int> Handle(ComputeCommand cmd, System.Threading.CancellationToken ct)
    {
        int a = 1;
        return new(cmd.X + a);
    }
}
";
        var compilation = CreateCompilation(initialSource, "MethodBodyCacheComp");

        var generator = new MediatorSourceGenerator();
        GeneratorDriver driver = CSharpGeneratorDriver.Create(
            generators: new[] { generator.AsSourceGenerator() },
            driverOptions: new GeneratorDriverOptions(
                disabledOutputs: IncrementalGeneratorOutputKind.None,
                trackIncrementalGeneratorSteps: true
            )
        );

        // Run 1
        driver = driver.RunGenerators(compilation);

        // ACT: Change method body implementation statements (e.g., int a = 999; int b = 42;)
        const string modifiedSource = @"
namespace DemoApp;

public record ComputeCommand(int X) : ICommand<int>;

public class ComputeCommandHandler : ICommandHandler<ComputeCommand, int>
{
    public ValueTask<int> Handle(ComputeCommand cmd, System.Threading.CancellationToken ct)
    {
        int a = 999;
        int b = 42;
        return new(cmd.X * a + b);
    }
}
";
        var originalTree = compilation.SyntaxTrees.First();
        var updatedTree = CSharpSyntaxTree.ParseText("using System;\nusing System.Threading;\nusing System.Threading.Tasks;\nusing EricksonLopez.Mediator;\n" + modifiedSource);
        var updatedCompilation = compilation.ReplaceSyntaxTree(originalTree, updatedTree);

        // Run 2
        driver = driver.RunGenerators(updatedCompilation);
        var runResult2 = driver.GetRunResult();

        // ASSERT: SourceOutput MUST be Cached because the semantic signature of the handler is unchanged!
        var genResult = Assert.Single(runResult2.Results);
        Assert.True(genResult.TrackedOutputSteps.TryGetValue("SourceOutput", out var sourceOutputSteps));

        var allOutputs = sourceOutputSteps.SelectMany(s => s.Outputs).ToList();
        Assert.NotEmpty(allOutputs);

        foreach (var (value, reason) in allOutputs)
        {
            Assert.True(
                reason == IncrementalStepRunReason.Cached || reason == IncrementalStepRunReason.Unchanged,
                $"Editing method body statements must remain Cached or Unchanged, but was '{reason}'.");
        }
    }

    [Fact]
    public async Task ELM012_CustomNonStaticMediatorClass_DoesNotEmitELM012()
    {
        const string source = @"
namespace TestApp;

public class MyDbContext : System.IDisposable
{
    public void Dispose() {}
}

public class CustomDispatcher
{
    public static void RegisterCommandHandler(object handler) {}
}

public class DisposableHandler : System.IDisposable
{
    public void Dispose() {}
}

public static class App
{
    public static void Run()
    {
        CustomDispatcher.RegisterCommandHandler(new DisposableHandler());
    }
}
";
        var compilation = CreateCompilation(source);
        var diags = await RoslynTestHelper.RunAnalyzerAsync(compilation, new StaticMediatorCaptiveDependencyAnalyzer());

        // CustomDispatcher is NOT StaticMediator, so no ELM012
        Assert.Empty(diags);
    }

    [Fact]
    public async Task ELM013_PositionalRecordAndReadonlyRecordStruct_DoNotEmitELM013()
    {
        const string source = @"
namespace TestApp;

public record PositionalCommand(string Id, decimal Amount) : ICommand<int>;
public readonly record struct ReadonlyStructCommand(int Code) : ICommand<int>;
";
        var compilation = CreateCompilation(source);
        var diags = await RoslynTestHelper.RunAnalyzerAsync(compilation, new ImmutabilityAnalyzer());

        Assert.Empty(diags);
    }
}
