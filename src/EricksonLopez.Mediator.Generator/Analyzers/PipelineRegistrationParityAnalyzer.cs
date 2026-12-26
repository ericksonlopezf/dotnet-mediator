// Copyright © Erickson Lopez. MIT License.
using System;
using System.Collections.Generic;
using System.Collections.Immutable;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.CSharp.Syntax;
using Microsoft.CodeAnalysis.Diagnostics;

namespace EricksonLopez.Mediator.Generator.Analyzers;

/// <summary>
/// Roslyn diagnostic analyzer <c>ELM014</c> detecting open-generic <c>IPipelineBehavior&lt;,&gt;</c> registrations in
/// <c>IServiceCollection</c> that lack a corresponding <c>[assembly: UseGlobalBehavior(...)]</c> attribute when
/// compile-time global pipeline generation is active in the compilation.
/// </summary>
[DiagnosticAnalyzer(LanguageNames.CSharp)]
public sealed class PipelineRegistrationParityAnalyzer : DiagnosticAnalyzer
{
    /// <summary>Diagnostic ID emitted when a DI-registered open-generic behavior is omitted from <c>[UseGlobalBehavior]</c>.</summary>
    public const string DiagnosticId = "ELM014";

    /// <inheritdoc />
    public override ImmutableArray<DiagnosticDescriptor> SupportedDiagnostics =>
        ImmutableArray.Create(DiagnosticDescriptors.ELM014);

    /// <inheritdoc />
    public override void Initialize(AnalysisContext context)
    {
        context.ConfigureGeneratedCodeAnalysis(GeneratedCodeAnalysisFlags.None);
        context.EnableConcurrentExecution();

        context.RegisterCompilationStartAction(static compilationStart =>
        {
            INamedTypeSymbol? useGlobalAttr = compilationStart.Compilation.GetTypeByMetadataName("EricksonLopez.Mediator.UseGlobalBehaviorAttribute");
            INamedTypeSymbol? pipelineBehaviorInterface = compilationStart.Compilation.GetTypeByMetadataName("EricksonLopez.Mediator.IPipelineBehavior`2");
            if (useGlobalAttr is null || pipelineBehaviorInterface is null)
            {
                return;
            }

            var declaredGlobalBehaviors = new HashSet<INamedTypeSymbol>(SymbolEqualityComparer.Default);
            foreach (AttributeData attr in compilationStart.Compilation.Assembly.GetAttributes())
            {
                if (!SymbolEqualityComparer.Default.Equals(attr.AttributeClass, useGlobalAttr) ||
                    attr.ConstructorArguments.Length == 0 ||
                    attr.ConstructorArguments[0].Value is not INamedTypeSymbol behaviorType)
                {
                    continue;
                }

                declaredGlobalBehaviors.Add(behaviorType.ConstructedFrom);
            }

            if (declaredGlobalBehaviors.Count == 0)
            {
                return;
            }

            compilationStart.RegisterSyntaxNodeAction(
                nodeCtx => AnalyzeInvocation(nodeCtx, pipelineBehaviorInterface, declaredGlobalBehaviors),
                SyntaxKind.InvocationExpression);
        });
    }

    private static void AnalyzeInvocation(
        SyntaxNodeAnalysisContext context,
        INamedTypeSymbol pipelineBehaviorInterface,
        HashSet<INamedTypeSymbol> declaredGlobalBehaviors)
    {
        var invocation = (InvocationExpressionSyntax)context.Node;

        string? methodName = invocation.Expression switch
        {
            MemberAccessExpressionSyntax ma => ma.Name.Identifier.ValueText,
            IdentifierNameSyntax id => id.Identifier.ValueText,
            _ => null
        };

        if (methodName is "AddMediatorFluentValidation" or "AddMediatorCaching" or "AddMediatorCacheInvalidation" or "AddMediatorOpenTelemetry" or "AddMediatorRateLimiting")
        {
            string? expectedMetadataName = methodName switch
            {
                "AddMediatorFluentValidation" => "EricksonLopez.Mediator.FluentValidation.ValidationPipelineBehavior`2",
                "AddMediatorCaching" => "EricksonLopez.Mediator.Caching.CachingPipelineBehavior`2",
                "AddMediatorCacheInvalidation" => "EricksonLopez.Mediator.Caching.CacheInvalidationPipelineBehavior`2",
                "AddMediatorOpenTelemetry" => "EricksonLopez.Mediator.OpenTelemetry.OpenTelemetryBehavior`2",
                "AddMediatorRateLimiting" => "EricksonLopez.Mediator.RateLimiting.RateLimitingBehavior`2",
                _ => null
            };

            if (expectedMetadataName != null &&
                context.SemanticModel.Compilation.GetTypeByMetadataName(expectedMetadataName) is INamedTypeSymbol helperBehavior &&
                !declaredGlobalBehaviors.Contains(helperBehavior.ConstructedFrom))
            {
                context.ReportDiagnostic(Diagnostic.Create(
                    DiagnosticDescriptors.ELM014,
                    invocation.GetLocation(),
                    $"{helperBehavior.Name}<,>"));
            }

            return;
        }

        if (methodName == "TryAddEnumerable" &&
            invocation.ArgumentList.Arguments.Count == 1 &&
            invocation.ArgumentList.Arguments[0].Expression is InvocationExpressionSyntax descriptorCall &&
            descriptorCall.ArgumentList.Arguments.Count >= 2 &&
            descriptorCall.ArgumentList.Arguments[0].Expression is TypeOfExpressionSyntax enumServiceTypeOf &&
            descriptorCall.ArgumentList.Arguments[1].Expression is TypeOfExpressionSyntax enumImplTypeOf)
        {
            ReportIfMissingGlobalBehavior(context, pipelineBehaviorInterface, declaredGlobalBehaviors, enumServiceTypeOf, enumImplTypeOf);
            return;
        }

        if (invocation.ArgumentList.Arguments.Count < 2)
        {
            return;
        }

        if (methodName is not ("AddTransient" or "AddScoped" or "AddSingleton" or "TryAddTransient" or "TryAddScoped" or "TryAddSingleton"))
        {
            return;
        }

        if (invocation.ArgumentList.Arguments[0].Expression is not TypeOfExpressionSyntax serviceTypeOf ||
            invocation.ArgumentList.Arguments[1].Expression is not TypeOfExpressionSyntax implTypeOf)
        {
            return;
        }

        ReportIfMissingGlobalBehavior(context, pipelineBehaviorInterface, declaredGlobalBehaviors, serviceTypeOf, implTypeOf);
    }

    private static void ReportIfMissingGlobalBehavior(
        SyntaxNodeAnalysisContext context,
        INamedTypeSymbol pipelineBehaviorInterface,
        HashSet<INamedTypeSymbol> declaredGlobalBehaviors,
        TypeOfExpressionSyntax serviceTypeOf,
        TypeOfExpressionSyntax implTypeOf)
    {
        if (context.SemanticModel.GetTypeInfo(serviceTypeOf.Type, context.CancellationToken).Type is not INamedTypeSymbol serviceSymbol ||
            !SymbolEqualityComparer.Default.Equals(serviceSymbol.ConstructedFrom, pipelineBehaviorInterface))
        {
            return;
        }

        if (context.SemanticModel.GetTypeInfo(implTypeOf.Type, context.CancellationToken).Type is not INamedTypeSymbol implSymbol ||
            !implSymbol.IsGenericType)
        {
            return;
        }

        INamedTypeSymbol unboundDef = implSymbol.ConstructedFrom;
        if (!declaredGlobalBehaviors.Contains(unboundDef))
        {
            context.ReportDiagnostic(Diagnostic.Create(
                DiagnosticDescriptors.ELM014,
                implTypeOf.GetLocation(),
                $"{unboundDef.Name}<,>"));
        }
    }
}
