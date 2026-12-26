// Copyright © Erickson Lopez. MIT License.
using System;
using System.Collections.Immutable;
using System.Linq;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.CSharp.Syntax;
using Microsoft.CodeAnalysis.Diagnostics;

namespace EricksonLopez.Mediator.Generator.Analyzers;

/// <summary>
/// Roslyn diagnostic analyzer ELM012: Detects captive scoped dependencies (*DbContext, Scoped lifetime)
/// and unmanaged disposable types (IDisposable, IAsyncDisposable) in handlers registered with StaticMediator.
/// </summary>
[DiagnosticAnalyzer(LanguageNames.CSharp)]
public sealed class StaticMediatorCaptiveDependencyAnalyzer : DiagnosticAnalyzer
{
    /// <summary>Defines the diagnostic identifier for captive scoped dependencies in StaticMediator.</summary>
    public const string DiagnosticId = "ELM012";

    /// <inheritdoc/>
    public override ImmutableArray<DiagnosticDescriptor> SupportedDiagnostics =>
        ImmutableArray.Create(DiagnosticDescriptors.ELM012);

    /// <inheritdoc/>
    public override void Initialize(AnalysisContext context)
    {
        context.ConfigureGeneratedCodeAnalysis(GeneratedCodeAnalysisFlags.None);
        context.EnableConcurrentExecution();
        context.RegisterSyntaxNodeAction(AnalyzeInvocation, SyntaxKind.InvocationExpression);
    }

    private static void AnalyzeInvocation(SyntaxNodeAnalysisContext context)
    {
        var invocation = (InvocationExpressionSyntax)context.Node;

        // Fast syntax pre-filter
        if (invocation.Expression is not MemberAccessExpressionSyntax memberAccess)
            return;

        var methodName = memberAccess.Name.Identifier.ValueText;
        if (methodName is not ("RegisterCommandHandler" or "RegisterQueryHandler" or "RegisterNotificationHandler"))
            return;

        // Semantic verification of StaticMediator target
        var symbol = context.SemanticModel.GetSymbolInfo(invocation, context.CancellationToken).Symbol as IMethodSymbol;
        if (symbol == null || symbol.ContainingType?.ToDisplayString() != "EricksonLopez.Mediator.StaticMediator")
            return;

        if (invocation.ArgumentList.Arguments.Count == 0)
            return;

        var argument = invocation.ArgumentList.Arguments[0];

        // Resolve the concrete handler type symbol
        var handlerType = ResolveHandlerType(argument.Expression, context);
        if (handlerType == null)
            return;

        // Check 1: Handler type directly implements IDisposable or IAsyncDisposable
        if (ImplementsDisposable(handlerType))
        {
            context.ReportDiagnostic(Diagnostic.Create(
                DiagnosticDescriptors.ELM012,
                argument.GetLocation(),
                handlerType.Name,
                "implements IDisposable or IAsyncDisposable"));
            return;
        }

        // Check 2: Handler decorated with Scoped lifetime
        if (HasScopedLifetime(handlerType))
        {
            context.ReportDiagnostic(Diagnostic.Create(
                DiagnosticDescriptors.ELM012,
                argument.GetLocation(),
                handlerType.Name,
                "is declared with Scoped lifetime"));
            return;
        }

        // Check 3: Handler constructors inject scoped / disposable / DbContext dependencies
        foreach (var ctor in handlerType.InstanceConstructors)
        {
            foreach (var param in ctor.Parameters)
            {
                if (param.Type is INamedTypeSymbol paramType)
                {
                    if (IsDbContext(paramType))
                    {
                        context.ReportDiagnostic(Diagnostic.Create(
                            DiagnosticDescriptors.ELM012,
                            argument.GetLocation(),
                            handlerType.Name,
                            $"injects DbContext dependency '{param.Name}' of type '{paramType.Name}'"));
                        return;
                    }

                    if (ImplementsDisposable(paramType))
                    {
                        context.ReportDiagnostic(Diagnostic.Create(
                            DiagnosticDescriptors.ELM012,
                            argument.GetLocation(),
                            handlerType.Name,
                            $"injects disposable dependency '{param.Name}' of type '{paramType.Name}'"));
                        return;
                    }

                    if (HasScopedLifetime(paramType))
                    {
                        context.ReportDiagnostic(Diagnostic.Create(
                            DiagnosticDescriptors.ELM012,
                            argument.GetLocation(),
                            handlerType.Name,
                            $"injects scoped dependency '{param.Name}' of type '{paramType.Name}'"));
                        return;
                    }
                }
            }
        }

        // Check 4: Handler fields or properties contain DbContext or IDisposable
        foreach (var member in handlerType.GetMembers())
        {
            ITypeSymbol? memberType = member switch
            {
                IFieldSymbol { IsStatic: false, IsConst: false } f => f.Type,
                IPropertySymbol { IsStatic: false } p => p.Type,
                _ => null
            };

            if (memberType is INamedTypeSymbol namedMemberType)
            {
                if (IsDbContext(namedMemberType))
                {
                    context.ReportDiagnostic(Diagnostic.Create(
                        DiagnosticDescriptors.ELM012,
                        argument.GetLocation(),
                        handlerType.Name,
                        $"holds DbContext member '{member.Name}' of type '{namedMemberType.Name}'"));
                    return;
                }

                if (ImplementsDisposable(namedMemberType))
                {
                    context.ReportDiagnostic(Diagnostic.Create(
                        DiagnosticDescriptors.ELM012,
                        argument.GetLocation(),
                        handlerType.Name,
                        $"holds disposable member '{member.Name}' of type '{namedMemberType.Name}'"));
                    return;
                }
            }
        }
    }

    private static INamedTypeSymbol? ResolveHandlerType(ExpressionSyntax expression, SyntaxNodeAnalysisContext context)
    {
        // Case A: new MyHandler(...)
        if (expression is ObjectCreationExpressionSyntax creation)
        {
            return context.SemanticModel.GetTypeInfo(creation, context.CancellationToken).Type as INamedTypeSymbol;
        }

        // Case B: Variable identifier
        if (expression is IdentifierNameSyntax identifier)
        {
            var symbol = context.SemanticModel.GetSymbolInfo(identifier, context.CancellationToken).Symbol;
            if (symbol is ILocalSymbol local)
            {
                foreach (var syntaxRef in local.DeclaringSyntaxReferences)
                {
                    if (syntaxRef.GetSyntax(context.CancellationToken) is VariableDeclaratorSyntax { Initializer: { Value: { } initExpr } })
                    {
                        if (context.SemanticModel.GetTypeInfo(initExpr, context.CancellationToken).Type is INamedTypeSymbol concreteType &&
                            concreteType.TypeKind != TypeKind.Interface)
                        {
                            return concreteType;
                        }
                    }
                }
            }
        }

        // Case C: Factory method or local function invocation
        if (expression is InvocationExpressionSyntax factoryCall &&
            context.SemanticModel.GetSymbolInfo(factoryCall, context.CancellationToken).Symbol is IMethodSymbol factoryMethod)
        {
            if (factoryMethod.ReturnType is INamedTypeSymbol { TypeKind: not TypeKind.Interface } directReturnType)
            {
                return directReturnType;
            }

            foreach (var syntaxRef in factoryMethod.DeclaringSyntaxReferences)
            {
                var methodSyntax = syntaxRef.GetSyntax(context.CancellationToken);
                foreach (var ret in methodSyntax.DescendantNodes().OfType<ReturnStatementSyntax>())
                {
                    if (ret.Expression != null &&
                        context.SemanticModel.GetTypeInfo(ret.Expression, context.CancellationToken).Type is INamedTypeSymbol { TypeKind: not TypeKind.Interface } retConcrete)
                    {
                        return retConcrete;
                    }
                }
            }
        }

        // Fallback: semantic model expression type
        var type = context.SemanticModel.GetTypeInfo(expression, context.CancellationToken).Type as INamedTypeSymbol;
        return type is { TypeKind: not TypeKind.Interface } ? type : null;
    }

    private static bool ImplementsDisposable(ITypeSymbol type)
    {
        if (type.ToDisplayString() is "System.IDisposable" or "System.IAsyncDisposable")
            return true;

        return type.AllInterfaces.Any(i =>
            i.ToDisplayString() is "System.IDisposable" or "System.IAsyncDisposable");
    }

    private static bool IsDbContext(ITypeSymbol type)
    {
        if (type.Name.EndsWith("DbContext", StringComparison.Ordinal))
            return true;

        var current = type.BaseType;
        while (current != null)
        {
            if (current.Name == "DbContext" || current.ToDisplayString().EndsWith(".DbContext", StringComparison.Ordinal))
                return true;
            current = current.BaseType;
        }

        return false;
    }

    private static bool HasScopedLifetime(ITypeSymbol type)
    {
        foreach (var attr in type.GetAttributes())
        {
            if (attr.AttributeClass?.Name is "ServiceLifetimeAttribute" or "ServiceLifetime" &&
                attr.ConstructorArguments.Length > 0 &&
                attr.ConstructorArguments[0].Value is int val && val == 1 /* HandlerLifetime.Scoped */)
            {
                return true;
            }
        }

        return false;
    }
}
