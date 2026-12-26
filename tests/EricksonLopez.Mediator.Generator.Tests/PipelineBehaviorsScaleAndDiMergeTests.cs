// Copyright © Erickson Lopez. MIT License.
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Runtime.Loader;
using System.Text;
using System.Threading;
using System.Threading.Tasks;
using AwesomeAssertions;
using EricksonLopez.Mediator;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.Extensions.DependencyInjection;
using Xunit;

namespace EricksonLopez.Mediator.Generator.Tests;

/// <summary>
/// Regression and adversarial test suite for FND-029:
/// Verifies that GeneratedMediator executes 100% of registered IPipelineBehavior&lt;TRequest, TResponse&gt;
/// instances in exact registration order without arbitrary b0..b9 limits or silent dropping of DI-only
/// or constrained open-generic behaviors when combined with [UseGlobalBehavior] / [UseBehavior].
/// </summary>
public sealed class PipelineBehaviorsScaleAndDiMergeTests
{
    private static Compilation CreateExecutableCompilation(string source, string assemblyName)
    {
        var extraRefs = new[]
        {
            MetadataReference.CreateFromFile(typeof(IServiceCollection).Assembly.Location),
            MetadataReference.CreateFromFile(typeof(ServiceProvider).Assembly.Location)
        };
        return RoslynTestHelper.CreateCompilation(source, assemblyName, extraRefs);
    }

    private static Assembly EmitGeneratedAssembly(string source, string assemblyName, out AssemblyLoadContext alc)
    {
        var compilation = CreateExecutableCompilation(source, assemblyName);
        var driver = CSharpGeneratorDriver.Create(new MediatorSourceGenerator());
        driver.RunGeneratorsAndUpdateCompilation(compilation, out var outputCompilation, out var diagnostics);

        diagnostics.Where(d => d.Severity == DiagnosticSeverity.Error).Should().BeEmpty();

        using var ms = new MemoryStream();
        var emitResult = outputCompilation.Emit(ms);
        emitResult.Success.Should().BeTrue(
            "Generated mediator compilation must succeed without errors: " +
            string.Join("\n", emitResult.Diagnostics));

        ms.Seek(0, SeekOrigin.Begin);
        return RoslynTestHelper.LoadCollectibleAssembly(ms.ToArray(), out alc);
    }

    [Fact]
    public async Task Send_With16DiRegisteredOpenGenericBehaviors_AndNoAttributes_ExecutesAll16InExactRegistrationOrder()
    {
        var sb = new StringBuilder();
        sb.AppendLine("using System.Collections.Generic;");
        sb.AppendLine("namespace ScaleDiOnlyApp");
        sb.AppendLine("{");
        sb.AppendLine("    public sealed class ExecutionLog { public List<string> Entries { get; } = new(); }");
        sb.AppendLine("    public sealed class ScaleCommand : ICommand<string> { public string Payload { get; init; } = \"ok\"; }");
        sb.AppendLine("    public sealed class ScaleCommandHandler : ICommandHandler<ScaleCommand, string>");
        sb.AppendLine("    {");
        sb.AppendLine("        private readonly ExecutionLog _log;");
        sb.AppendLine("        public ScaleCommandHandler(ExecutionLog log) => _log = log;");
        sb.AppendLine("        public ValueTask<string> Handle(ScaleCommand command, CancellationToken ct)");
        sb.AppendLine("        {");
        sb.AppendLine("            _log.Entries.Add(\"handler\");");
        sb.AppendLine("            return new ValueTask<string>(command.Payload);");
        sb.AppendLine("        }");
        sb.AppendLine("    }");

        for (int i = 0; i < 16; i++)
        {
            sb.AppendLine($"    public sealed class DiStage{i:D2}Behavior<TReq, TRes> : IPipelineBehavior<TReq, TRes>");
            sb.AppendLine("    {");
            sb.AppendLine("        private readonly ExecutionLog _log;");
            sb.AppendLine($"        public DiStage{i:D2}Behavior(ExecutionLog log) => _log = log;");
            sb.AppendLine("        public async ValueTask<TRes> Handle<TNext>(TReq req, TNext next, CancellationToken ct) where TNext : struct, INext<TRes>");
            sb.AppendLine("        {");
            sb.AppendLine($"            _log.Entries.Add(\"enter:{i:D2}\");");
            sb.AppendLine("            var res = await next.InvokeAsync().ConfigureAwait(false);");
            sb.AppendLine($"            _log.Entries.Add(\"exit:{i:D2}\");");
            sb.AppendLine("            return res;");
            sb.AppendLine("        }");
            sb.AppendLine("    }");
        }
        sb.AppendLine("}");

        var assembly = EmitGeneratedAssembly(sb.ToString(), "ScaleDiOnlyComp", out var alc);
        try
        {
            var logType = assembly.GetType("ScaleDiOnlyApp.ExecutionLog")!;
            var logInstance = Activator.CreateInstance(logType)!;

            var services = new ServiceCollection();
            services.AddSingleton(logType, logInstance);

            var extType = assembly.GetType("Microsoft.Extensions.DependencyInjection.GeneratedMediatorExtensions")!;
            var addMediator = extType.GetMethod("AddEricksonLopezMediator")!;
            addMediator.Invoke(null, new object[] { services, ServiceLifetime.Scoped });

            for (int i = 0; i < 16; i++)
            {
                var openBehaviorType = assembly.GetType($"ScaleDiOnlyApp.DiStage{i:D2}Behavior`2")!;
                services.AddTransient(typeof(IPipelineBehavior<,>), openBehaviorType);
            }

            using var provider = services.BuildServiceProvider();
            using var scope = provider.CreateScope();
            var mediator = scope.ServiceProvider.GetRequiredService<IMediator>();

            var cmdType = assembly.GetType("ScaleDiOnlyApp.ScaleCommand")!;
            var cmd = (ICommand<string>)Activator.CreateInstance(cmdType)!;

            var response = await mediator.Send(cmd);
            response.Should().Be("ok");

            var entries = (List<string>)logType.GetProperty("Entries")!.GetValue(logInstance)!;
            var expected = new List<string>();
            for (int i = 0; i < 16; i++) expected.Add($"enter:{i:D2}");
            expected.Add("handler");
            for (int i = 15; i >= 0; i--) expected.Add($"exit:{i:D2}");

            entries.Should().Equal(expected);
        }
        finally
        {
            alc.Unload();
        }
    }

    [Fact]
    public async Task Send_With15HybridGlobalAttributesAndDiOnlyBehaviors_ExecutesEveryBehaviorOnceInExactDiOrder()
    {
        // Reproduces exact FND-029 topology:
        // 11 [UseGlobalBehavior] attributes PLUS 4 DI-only open-generic / constrained behaviors
        // (TenantAuthorization, OpenTelemetry, Resilience, Idempotency + constrained DomainAlertBehavior)
        // totaling 15 active pipeline behaviors on a constrained domain command.
        var sb = new StringBuilder();
        sb.AppendLine("using System.Collections.Generic;");

        // Declare 11 global attributes (intentionally omitting stages 03, 08, 11, 12 which are DI-only!)
        int[] attributedIndices = { 0, 1, 2, 4, 5, 6, 7, 9, 10, 13, 14 };
        for (int idx = 0; idx < attributedIndices.Length; idx++)
        {
            int stage = attributedIndices[idx];
            sb.AppendLine($"[assembly: EricksonLopez.Mediator.UseGlobalBehavior(typeof(HybridScaleApp.Stage{stage:D2}Behavior<,>), {idx})]");
        }

        sb.AppendLine("namespace HybridScaleApp");
        sb.AppendLine("{");
        sb.AppendLine("    public interface IDomainAlertCommand { }");
        sb.AppendLine("    public sealed class ExecutionLog { public List<string> Entries { get; } = new(); }");
        sb.AppendLine("    public sealed class ConstrainedOrderCommand : ICommand<int>, IDomainAlertCommand { public int Amount { get; init; } = 7; }");
        sb.AppendLine("    public sealed class ConstrainedOrderCommandHandler : ICommandHandler<ConstrainedOrderCommand, int>");
        sb.AppendLine("    {");
        sb.AppendLine("        private readonly ExecutionLog _log;");
        sb.AppendLine("        public ConstrainedOrderCommandHandler(ExecutionLog log) => _log = log;");
        sb.AppendLine("        public ValueTask<int> Handle(ConstrainedOrderCommand command, CancellationToken ct)");
        sb.AppendLine("        {");
        sb.AppendLine("            _log.Entries.Add(\"handler\");");
        sb.AppendLine("            return new ValueTask<int>(command.Amount * 10);");
        sb.AppendLine("        }");
        sb.AppendLine("    }");
        sb.AppendLine("    public sealed class PlainPingQuery : IQuery<int> { }");
        sb.AppendLine("    public sealed class PlainPingQueryHandler : IQueryHandler<PlainPingQuery, int>");
        sb.AppendLine("    {");
        sb.AppendLine("        private readonly ExecutionLog _log;");
        sb.AppendLine("        public PlainPingQueryHandler(ExecutionLog log) => _log = log;");
        sb.AppendLine("        public ValueTask<int> Handle(PlainPingQuery query, CancellationToken ct)");
        sb.AppendLine("        {");
        sb.AppendLine("            _log.Entries.Add(\"query-handler\");");
        sb.AppendLine("            return new ValueTask<int>(99);");
        sb.AppendLine("        }");
        sb.AppendLine("    }");

        for (int i = 0; i < 15; i++)
        {
            var constraint = i == 9 ? " where TReq : IDomainAlertCommand" : string.Empty;
            sb.AppendLine($"    public sealed class Stage{i:D2}Behavior<TReq, TRes> : IPipelineBehavior<TReq, TRes>{constraint}");
            sb.AppendLine("    {");
            sb.AppendLine("        private readonly ExecutionLog _log;");
            sb.AppendLine($"        public Stage{i:D2}Behavior(ExecutionLog log) => _log = log;");
            sb.AppendLine("        public async ValueTask<TRes> Handle<TNext>(TReq req, TNext next, CancellationToken ct) where TNext : struct, INext<TRes>");
            sb.AppendLine("        {");
            sb.AppendLine($"            _log.Entries.Add(\"enter:{i:D2}\");");
            sb.AppendLine("            var res = await next.InvokeAsync().ConfigureAwait(false);");
            sb.AppendLine($"            _log.Entries.Add(\"exit:{i:D2}\");");
            sb.AppendLine("            return res;");
            sb.AppendLine("        }");
            sb.AppendLine("    }");
        }
        sb.AppendLine("}");

        var assembly = EmitGeneratedAssembly(sb.ToString(), "HybridScaleComp", out var alc);
        try
        {
            var logType = assembly.GetType("HybridScaleApp.ExecutionLog")!;
            var logInstance = Activator.CreateInstance(logType)!;
            var entriesProp = logType.GetProperty("Entries")!;

            var services = new ServiceCollection();
            services.AddSingleton(logType, logInstance);

            var extType = assembly.GetType("Microsoft.Extensions.DependencyInjection.GeneratedMediatorExtensions")!;
            var addMediator = extType.GetMethod("AddEricksonLopezMediator")!;
            addMediator.Invoke(null, new object[] { services, ServiceLifetime.Scoped });

            // Register all 15 pipeline behaviors in DI in authoritative 00..14 order
            for (int i = 0; i < 15; i++)
            {
                var openBehaviorType = assembly.GetType($"HybridScaleApp.Stage{i:D2}Behavior`2")!;
                services.AddTransient(typeof(IPipelineBehavior<,>), openBehaviorType);
            }

            using var provider = services.BuildServiceProvider();
            using var scope = provider.CreateScope();
            var mediator = scope.ServiceProvider.GetRequiredService<IMediator>();

            // 1. ConstrainedOrderCommand implements IDomainAlertCommand -> ALL 15 behaviors (00..14) MUST execute once in exact order!
            var cmdType = assembly.GetType("HybridScaleApp.ConstrainedOrderCommand")!;
            var cmd = (ICommand<int>)Activator.CreateInstance(cmdType)!;
            var cmdResult = await mediator.Send(cmd);
            cmdResult.Should().Be(70);

            var cmdEntries = (List<string>)entriesProp.GetValue(logInstance)!;
            var expectedCmd = new List<string>();
            for (int i = 0; i < 15; i++) expectedCmd.Add($"enter:{i:D2}");
            expectedCmd.Add("handler");
            for (int i = 14; i >= 0; i--) expectedCmd.Add($"exit:{i:D2}");
            cmdEntries.Should().Equal(expectedCmd);

            // 2. PlainPingQuery does NOT implement IDomainAlertCommand -> 14 behaviors (all except constrained 09) execute once in exact order!
            cmdEntries.Clear();
            var qryType = assembly.GetType("HybridScaleApp.PlainPingQuery")!;
            var qry = (IQuery<int>)Activator.CreateInstance(qryType)!;
            var qryResult = await mediator.Send(qry);
            qryResult.Should().Be(99);

            var expectedQry = new List<string>();
            for (int i = 0; i < 15; i++)
            {
                if (i != 9) expectedQry.Add($"enter:{i:D2}");
            }
            expectedQry.Add("query-handler");
            for (int i = 14; i >= 0; i--)
            {
                if (i != 9) expectedQry.Add($"exit:{i:D2}");
            }
            cmdEntries.Should().Equal(expectedQry);
        }
        finally
        {
            alc.Unload();
        }
    }

    [Fact]
    public async Task Send_With15AttributedBehaviorsOnly_AndDependentGenericConstraints_ExecutesAll15InOrder()
    {
        // Verifies 15 [UseGlobalBehavior] attributes without DI IPipelineBehavior<,> registration,
        // including dependent generic constraint `where TReq : ICommand<TRes>` and multi-level base-class inheritance.
        var sb = new StringBuilder();
        sb.AppendLine("using System.Collections.Generic;");
        for (int i = 0; i < 15; i++)
        {
            sb.AppendLine($"[assembly: EricksonLopez.Mediator.UseGlobalBehavior(typeof(AttrScaleApp.AttrStage{i:D2}Behavior<,>), {i})]");
        }

        sb.AppendLine("namespace AttrScaleApp");
        sb.AppendLine("{");
        sb.AppendLine("    public sealed class ExecutionLog { public List<string> Entries { get; } = new(); }");
        sb.AppendLine("    public abstract class RootCommandBase { }");
        sb.AppendLine("    public abstract class IntermediateCommandBase : RootCommandBase { }");
        sb.AppendLine("    public sealed class DeepCommand : IntermediateCommandBase, ICommand<int> { }");
        sb.AppendLine("    public sealed class DeepCommandHandler : ICommandHandler<DeepCommand, int>");
        sb.AppendLine("    {");
        sb.AppendLine("        private readonly ExecutionLog _log;");
        sb.AppendLine("        public DeepCommandHandler(ExecutionLog log) => _log = log;");
        sb.AppendLine("        public ValueTask<int> Handle(DeepCommand command, CancellationToken ct)");
        sb.AppendLine("        {");
        sb.AppendLine("            _log.Entries.Add(\"handler\");");
        sb.AppendLine("            return new ValueTask<int>(123);");
        sb.AppendLine("        }");
        sb.AppendLine("    }");

        for (int i = 0; i < 15; i++)
        {
            string constraint = i switch
            {
                4 => " where TReq : RootCommandBase",
                8 => " where TReq : ICommand<TRes>",
                _ => string.Empty
            };
            sb.AppendLine($"    public sealed class AttrStage{i:D2}Behavior<TReq, TRes> : IPipelineBehavior<TReq, TRes>{constraint}");
            sb.AppendLine("    {");
            sb.AppendLine("        private readonly ExecutionLog _log;");
            sb.AppendLine($"        public AttrStage{i:D2}Behavior(ExecutionLog log) => _log = log;");
            sb.AppendLine("        public async ValueTask<TRes> Handle<TNext>(TReq req, TNext next, CancellationToken ct) where TNext : struct, INext<TRes>");
            sb.AppendLine("        {");
            sb.AppendLine($"            _log.Entries.Add(\"enter:{i:D2}\");");
            sb.AppendLine("            var res = await next.InvokeAsync().ConfigureAwait(false);");
            sb.AppendLine($"            _log.Entries.Add(\"exit:{i:D2}\");");
            sb.AppendLine("            return res;");
            sb.AppendLine("        }");
            sb.AppendLine("    }");
        }
        sb.AppendLine("}");

        var assembly = EmitGeneratedAssembly(sb.ToString(), "AttrScaleComp", out var alc);
        try
        {
            var logType = assembly.GetType("AttrScaleApp.ExecutionLog")!;
            var logInstance = Activator.CreateInstance(logType)!;

            var services = new ServiceCollection();
            services.AddSingleton(logType, logInstance);

            var extType = assembly.GetType("Microsoft.Extensions.DependencyInjection.GeneratedMediatorExtensions")!;
            var addMediator = extType.GetMethod("AddEricksonLopezMediator")!;
            addMediator.Invoke(null, new object[] { services, ServiceLifetime.Scoped });

            using var provider = services.BuildServiceProvider();
            using var scope = provider.CreateScope();
            var mediator = scope.ServiceProvider.GetRequiredService<IMediator>();

            var cmdType = assembly.GetType("AttrScaleApp.DeepCommand")!;
            var cmd = (ICommand<int>)Activator.CreateInstance(cmdType)!;
            var res = await mediator.Send(cmd);
            res.Should().Be(123);

            var entries = (List<string>)logType.GetProperty("Entries")!.GetValue(logInstance)!;
            var expected = new List<string>();
            for (int i = 0; i < 15; i++) expected.Add($"enter:{i:D2}");
            expected.Add("handler");
            for (int i = 14; i >= 0; i--) expected.Add($"exit:{i:D2}");
            entries.Should().Equal(expected);
        }
        finally
        {
            alc.Unload();
        }
    }
}
