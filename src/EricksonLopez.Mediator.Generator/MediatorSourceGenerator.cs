// Copyright © Erickson Lopez. MIT License.
using System;
using System.Text;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.Text;

namespace EricksonLopez.Mediator.Generator;

/// <summary>
/// Generates compile-time dispatchers and dependency injection registrations for mediator handlers and behaviors
/// using symbol-free value records for incremental generator caching.
/// </summary>
[Generator]
public sealed class MediatorSourceGenerator : IIncrementalGenerator
{
    /// <inheritdoc/>
    public void Initialize(IncrementalGeneratorInitializationContext context)
    {
        // Step 1: Extract symbol-free, value-equatable model and diagnostics from compilation via Select.
        var resultProvider = context.CompilationProvider.Select(static (compilation, ct) =>
            MediatorModelBuilder.Build(compilation, ct));

        // Step 2: Register cached code generation output strictly from the symbol-free MediatorModel.
        var codeModelProvider = resultProvider.Select(static (result, _) => result.Model);
        context.RegisterSourceOutput(codeModelProvider,
            static (spc, model) => EmitGeneratedSources(model, spc));

        // Step 3: Project only non-empty diagnostics and bind locations against the current Compilation
        // so #pragma warning disable directives work without retaining old SyntaxTrees in cached models.
        var diagnosticsProvider = resultProvider
            .SelectMany(static (result, _) => result.Diagnostics)
            .Combine(context.CompilationProvider);

        context.RegisterSourceOutput(diagnosticsProvider,
            static (spc, pair) => spc.ReportDiagnostic(pair.Left.ToDiagnostic(pair.Right)));
    }

    private static void EmitGeneratedSources(MediatorModel? model, SourceProductionContext context)
    {
        if (model == null)
        {
            return;
        }

        var dispatcherSource = DispatcherGenerator.Generate(model);
        context.AddSource("GeneratedMediator.g.cs", SourceText.From(dispatcherSource, Encoding.UTF8));

        var diSource = DependencyInjectionGenerator.Generate(model);
        context.AddSource("GeneratedMediatorExtensions.g.cs", SourceText.From(diSource, Encoding.UTF8));
    }
}
