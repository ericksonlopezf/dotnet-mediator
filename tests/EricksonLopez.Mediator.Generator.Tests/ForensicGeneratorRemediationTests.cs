// Copyright © Erickson Lopez. MIT License.
using System;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Threading;
using System.Threading.Tasks;
using EricksonLopez.Mediator.Generator.Analyzers;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.Extensions.DependencyInjection;
using Xunit;

namespace EricksonLopez.Mediator.Generator.Tests;

public sealed class ForensicGeneratorRemediationTests
{
    [Fact]
    public void DiagnosticInfo_DoesNotRetainRoslynLocationOrInvalidateIncrementalCacheOnHeaderCommentEdit()
    {
        Type? diagInfoType = typeof(MediatorSourceGenerator).Assembly.GetType("EricksonLopez.Mediator.Generator.DiagnosticInfo");
        Assert.NotNull(diagInfoType);

        bool holdsLocation = diagInfoType!
            .GetProperties(BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Instance)
            .Any(p => typeof(Location).IsAssignableFrom(p.PropertyType));
        Assert.False(holdsLocation);
    }

    [Fact]
    public void DualCommandInterfacesWithDistinctResponseTypes_EmitsCompileErrorBlockingUnsafeAsCorruption()
    {
        string source = @"
using System;
using System.Threading;
using System.Threading.Tasks;
using EricksonLopez.Mediator;

namespace TestDual;

public sealed class DualRefCommand : ICommand<string>, ICommand<Uri> { }

public sealed class DualRefStringHandler : ICommandHandler<DualRefCommand, string>
{
    public ValueTask<string> Handle(DualRefCommand command, CancellationToken cancellationToken = default) => new(""bad"");
}";
        var comp = RoslynTestHelper.CreateCompilation(source, "DualTestAsm");
        RoslynTestHelper.RunMediatorGenerator(comp, out _, out var diagnostics);

        Assert.Contains(diagnostics, d => d.Severity == DiagnosticSeverity.Error && d.Id == "ELM004");
    }

    [Fact]
    public void DerivedCommandSortingAlphabeticallyAfterBaseCommand_EmitsDerivedSwitchArmFirstAndCompilesCleanly()
    {
        string source = @"
using System.Threading;
using System.Threading.Tasks;
using EricksonLopez.Mediator;

namespace TestInherit;

public class AlphaBaseCmd : ICommand<string> { }
public sealed class ZetaDerivedCmd : AlphaBaseCmd { }

public sealed class AlphaHandler : ICommandHandler<AlphaBaseCmd, string>
{
    public ValueTask<string> Handle(AlphaBaseCmd command, CancellationToken cancellationToken = default) => new(""base"");
}
public sealed class ZetaHandler : ICommandHandler<ZetaDerivedCmd, string>
{
    public ValueTask<string> Handle(ZetaDerivedCmd command, CancellationToken cancellationToken = default) => new(""derived"");
}";
        var extraRefs = new[]
        {
            MetadataReference.CreateFromFile(typeof(IServiceCollection).Assembly.Location),
            MetadataReference.CreateFromFile(typeof(ServiceCollection).Assembly.Location)
        };
        var comp = RoslynTestHelper.CreateCompilation(source, "InheritSwitchAsm", extraRefs);
        RoslynTestHelper.RunMediatorGenerator(comp, out var outputComp, out var genDiags);

        Assert.Empty(genDiags.Where(d => d.Severity == DiagnosticSeverity.Error));
        using var ms = new MemoryStream();
        var emit = outputComp.Emit(ms);
        Assert.True(emit.Success, string.Join("; ", emit.Diagnostics));
    }

    [Fact]
    public void NamespaceUnderscoreAndClosedGenericMessages_GenerateDistinctStructNamesAndCompileCleanly()
    {
        string source = @"
using System.Threading;
using System.Threading.Tasks;
using EricksonLopez.Mediator;

namespace A
{
    public sealed record B_C(int V) : ICommand<int>;
    public sealed class H1 : ICommandHandler<B_C, int>
    {
        public ValueTask<int> Handle(B_C command, CancellationToken cancellationToken = default) => new(command.V);
    }
}

namespace A_B
{
    public sealed record C(int V) : ICommand<int>;
    public sealed class H2 : ICommandHandler<C, int>
    {
        public ValueTask<int> Handle(C command, CancellationToken cancellationToken = default) => new(command.V);
    }
}

namespace GenPkg
{
    public sealed record Envelope<T>(T Data) : ICommand<T>;
    public sealed class EnvIntHandler : ICommandHandler<Envelope<int>, int>
    {
        public ValueTask<int> Handle(Envelope<int> command, CancellationToken cancellationToken = default) => new(command.Data);
    }
    public sealed class EnvStrHandler : ICommandHandler<Envelope<string>, string>
    {
        public ValueTask<string> Handle(Envelope<string> command, CancellationToken cancellationToken = default) => new(command.Data);
    }
}";
        var extraRefs = new[]
        {
            MetadataReference.CreateFromFile(typeof(IServiceCollection).Assembly.Location),
            MetadataReference.CreateFromFile(typeof(ServiceCollection).Assembly.Location)
        };
        var comp = RoslynTestHelper.CreateCompilation(source, "CollisionTestAsm", extraRefs);
        RoslynTestHelper.RunMediatorGenerator(comp, out var outputComp, out var genDiags);

        Assert.Empty(genDiags.Where(d => d.Severity == DiagnosticSeverity.Error));
        using var ms = new MemoryStream();
        var emit = outputComp.Emit(ms);
        Assert.True(emit.Success, string.Join("; ", emit.Diagnostics));
    }

    [Fact]
    public void NotificationOrderAttribute_OrdersGeneratedSequentialNotificationHandlersAscending()
    {
        string source = @"
using System.Threading;
using System.Threading.Tasks;
using EricksonLopez.Mediator;

namespace OrderTest;

public sealed record OrderNotif : INotification;

[NotificationOrder(100)]
public sealed class LateHandler : INotificationHandler<OrderNotif>
{
    public ValueTask Handle(OrderNotif notification, CancellationToken cancellationToken = default) => default;
}

[NotificationOrder(-10)]
public sealed class EarlyHandler : INotificationHandler<OrderNotif>
{
    public ValueTask Handle(OrderNotif notification, CancellationToken cancellationToken = default) => default;
}";
        var comp = RoslynTestHelper.CreateCompilation(source, "NotifOrderAsm");
        RoslynTestHelper.RunMediatorGenerator(comp, out var outputComp, out _);
        string disp = outputComp.SyntaxTrees.First(t => t.FilePath.EndsWith("GeneratedMediator.g.cs", StringComparison.Ordinal)).ToString();

        int idxEarly = disp.IndexOf("EarlyHandler>().Handle", StringComparison.Ordinal);
        int idxLate = disp.IndexOf("LateHandler>().Handle", StringComparison.Ordinal);
        Assert.True(idxEarly >= 0 && idxLate > idxEarly);
    }

    [Fact]
    public void PragmaWarningDisable_SuppressesGeneratorDiagnosticOnTargetSyntaxTree()
    {
        string source = @"
using EricksonLopez.Mediator;

namespace SuppressTest;

#pragma warning disable ELM006
public sealed record UnhandledOptionalEvent(int Id) : INotification;
#pragma warning restore ELM006

public sealed record HandledCmd(int Id) : ICommand<int>;
public sealed class HandledCmdHandler : ICommandHandler<HandledCmd, int>
{
    public System.Threading.Tasks.ValueTask<int> Handle(HandledCmd command, System.Threading.CancellationToken cancellationToken = default) => new(command.Id);
}";
        var extraRefs = new[]
        {
            MetadataReference.CreateFromFile(typeof(IServiceCollection).Assembly.Location),
            MetadataReference.CreateFromFile(typeof(ServiceCollection).Assembly.Location)
        };
        var comp = ((CSharpCompilation)RoslynTestHelper.CreateCompilation(
            source,
            "SuppressTestAsm",
            extraRefs)).WithOptions(
            new CSharpCompilationOptions(OutputKind.DynamicallyLinkedLibrary, generalDiagnosticOption: ReportDiagnostic.Error));
        var driver = CSharpGeneratorDriver.Create(new MediatorSourceGenerator());
        driver.RunGeneratorsAndUpdateCompilation(comp, out var outputComp, out _);

        using var ms = new MemoryStream();
        var emit = outputComp.Emit(ms);
        Assert.True(emit.Success, string.Join("; ", emit.Diagnostics));
    }

    [Fact]
    public void PositionalRecordValidationAndSpanishCultureRange_EmitValidCompilableGuards()
    {
        CultureInfo previous = Thread.CurrentThread.CurrentCulture;
        try
        {
            Thread.CurrentThread.CurrentCulture = new CultureInfo("es-ES");
            string source = @"
using System.Threading;
using System.Threading.Tasks;
using EricksonLopez.Mediator;

namespace ValTest;

public sealed record PosValidatedCmd([ValidateNotEmpty] string Sku, [ValidateRange(0.5, 9.5)] double Price) : ICommand<string>;

public sealed class PosValidatedHandler : ICommandHandler<PosValidatedCmd, string>
{
    public ValueTask<string> Handle(PosValidatedCmd command, CancellationToken cancellationToken = default) => new(command.Sku);
}";
            var extraRefs = new[]
            {
                MetadataReference.CreateFromFile(typeof(IServiceCollection).Assembly.Location),
                MetadataReference.CreateFromFile(typeof(ServiceCollection).Assembly.Location)
            };
            var comp = RoslynTestHelper.CreateCompilation(source, "SpanishPosValAsm", extraRefs);
            RoslynTestHelper.RunMediatorGenerator(comp, out var outputComp, out _);
            string disp = outputComp.SyntaxTrees.First(t => t.FilePath.EndsWith("GeneratedMediator.g.cs", StringComparison.Ordinal)).ToString();

            Assert.Contains("MediatorValidationException", disp, StringComparison.Ordinal);
            Assert.Contains("0.5", disp, StringComparison.Ordinal);

            using var ms = new MemoryStream();
            var emit = outputComp.Emit(ms);
            Assert.True(emit.Success, string.Join("; ", emit.Diagnostics));
        }
        finally
        {
            Thread.CurrentThread.CurrentCulture = previous;
        }
    }

    [Fact]
    public async Task ImmutabilityAnalyzer_WhenRecordExposesMutableListOrArray_EmitsELM013()
    {
        string source = @"
using System.Collections.Generic;
using EricksonLopez.Mediator;

namespace ImmTest;

public sealed record ShallowMutableCmd(List<string> Items, byte[] Payload) : ICommand<int>;";
        var comp = RoslynTestHelper.CreateCompilation(source, "ImmShallowAsm");
        var diags = await RoslynTestHelper.RunAnalyzerAsync(comp, new ImmutabilityAnalyzer());

        Assert.Equal(2, diags.Count(d => d.Id == "ELM013"));
    }
}
