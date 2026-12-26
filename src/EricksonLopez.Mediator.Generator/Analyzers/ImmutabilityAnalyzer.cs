// Copyright © Erickson Lopez. MIT License.
using System;
using System.Collections.Immutable;
using System.Linq;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.Diagnostics;

namespace EricksonLopez.Mediator.Generator.Analyzers;

/// <summary>
/// Roslyn diagnostic analyzer ELM013: Enforces immutability on message contracts (ICommand, IQuery, INotification, IStreamRequest)
/// by flagging public setters, mutable fields, and non-readonly structs.
/// </summary>
[DiagnosticAnalyzer(LanguageNames.CSharp)]
public sealed class ImmutabilityAnalyzer : DiagnosticAnalyzer
{
    /// <summary>Defines the diagnostic identifier for message immutability violations.</summary>
    public const string DiagnosticId = "ELM013";

    /// <inheritdoc/>
    public override ImmutableArray<DiagnosticDescriptor> SupportedDiagnostics =>
        ImmutableArray.Create(DiagnosticDescriptors.ELM013);

    /// <inheritdoc/>
    public override void Initialize(AnalysisContext context)
    {
        context.ConfigureGeneratedCodeAnalysis(GeneratedCodeAnalysisFlags.None);
        context.EnableConcurrentExecution();
        context.RegisterSymbolAction(AnalyzeNamedType, SymbolKind.NamedType);
    }

    private static void AnalyzeNamedType(SymbolAnalysisContext context)
    {
        var typeSymbol = (INamedTypeSymbol)context.Symbol;

        // Skip interfaces and enums
        if (typeSymbol.TypeKind is not (TypeKind.Class or TypeKind.Struct))
            return;

        // Verify if type implements any Mediator message contract
        if (!IsMediatorMessage(typeSymbol))
            return;

        // Rule 1: Structs must be declared 'readonly struct' or 'readonly record struct'
        if (typeSymbol.IsValueType && !typeSymbol.IsReadOnly)
        {
            var location = typeSymbol.Locations.FirstOrDefault() ?? Location.None;
            context.ReportDiagnostic(Diagnostic.Create(
                DiagnosticDescriptors.ELM013,
                location,
                typeSymbol.Name,
                "struct is not marked 'readonly' (consider 'readonly struct' or 'readonly record struct')"));
        }

        // Rule 2 & 3: Check declared members for mutable setters and mutable fields
        foreach (var member in typeSymbol.GetMembers())
        {
            if (member is IPropertySymbol property && !property.IsStatic)
            {
                if (property.SetMethod != null && !property.SetMethod.IsInitOnly)
                {
                    if (property.SetMethod.DeclaredAccessibility is
                        Accessibility.Public or Accessibility.Internal or
                        Accessibility.Protected or Accessibility.ProtectedOrInternal)
                    {
                        var location = property.Locations.FirstOrDefault() ?? typeSymbol.Locations.FirstOrDefault() ?? Location.None;
                        context.ReportDiagnostic(Diagnostic.Create(
                            DiagnosticDescriptors.ELM013,
                            location,
                            typeSymbol.Name,
                            $"property '{property.Name}' has a mutable setter (use 'init;' or getter-only)"));
                    }
                }
                else if (property.DeclaredAccessibility is
                         Accessibility.Public or Accessibility.Internal or
                         Accessibility.Protected or Accessibility.ProtectedOrInternal &&
                         IsMutableCollectionOrArray(property.Type, out var collectionReason))
                {
                    var location = property.Locations.FirstOrDefault() ?? typeSymbol.Locations.FirstOrDefault() ?? Location.None;
                    context.ReportDiagnostic(Diagnostic.Create(
                        DiagnosticDescriptors.ELM013,
                        location,
                        typeSymbol.Name,
                        $"property '{property.Name}' exposes mutable {collectionReason}"));
                }
            }
            else if (member is IFieldSymbol field && !field.IsStatic && !field.IsConst)
            {
                // Skip compiler-generated backing fields
                if (field.IsImplicitlyDeclared || field.Name.StartsWith("<", StringComparison.Ordinal))
                    continue;

                if (!field.IsReadOnly)
                {
                    if (field.DeclaredAccessibility is
                        Accessibility.Public or Accessibility.Internal or
                        Accessibility.Protected or Accessibility.ProtectedOrInternal)
                    {
                        var location = field.Locations.FirstOrDefault() ?? typeSymbol.Locations.FirstOrDefault() ?? Location.None;
                        context.ReportDiagnostic(Diagnostic.Create(
                            DiagnosticDescriptors.ELM013,
                            location,
                            typeSymbol.Name,
                            $"field '{field.Name}' is not marked readonly"));
                    }
                }
                else if (field.DeclaredAccessibility is
                         Accessibility.Public or Accessibility.Internal or
                         Accessibility.Protected or Accessibility.ProtectedOrInternal &&
                         IsMutableCollectionOrArray(field.Type, out var fieldCollectionReason))
                {
                    var location = field.Locations.FirstOrDefault() ?? typeSymbol.Locations.FirstOrDefault() ?? Location.None;
                    context.ReportDiagnostic(Diagnostic.Create(
                        DiagnosticDescriptors.ELM013,
                        location,
                        typeSymbol.Name,
                        $"field '{field.Name}' exposes mutable {fieldCollectionReason}"));
                }
            }
        }
    }

    private static bool IsMediatorMessage(ITypeSymbol typeSymbol)
    {
        return typeSymbol.AllInterfaces.Any(i =>
            i.ContainingNamespace?.ToDisplayString() == "EricksonLopez.Mediator" &&
            i.Name is "ICommand" or "IQuery" or "INotification" or "IStreamRequest" or "IRequest");
    }

    private static bool IsMutableCollectionOrArray(ITypeSymbol type, out string reason)
    {
        if (type is IArrayTypeSymbol arrayType)
        {
            reason = $"array '{arrayType.ToDisplayString(SymbolDisplayFormat.MinimallyQualifiedFormat)}' (use IReadOnlyList<T>, ImmutableArray<T>, or ReadOnlyMemory<T>)";
            return true;
        }

        if (type is INamedTypeSymbol named)
        {
            var ns = named.ContainingNamespace?.ToDisplayString();
            if (ns is "System.Collections.Generic" or "System.Collections.ObjectModel" or "System.Collections" &&
                named.Name is "List" or "Dictionary" or "HashSet" or "Queue" or "Stack" or "LinkedList" or
                    "SortedList" or "SortedDictionary" or "SortedSet" or "Collection" or "ObservableCollection" or
                    "IList" or "ICollection" or "IDictionary" or "ISet" or "ArrayList" or "Hashtable")
            {
                reason = $"collection '{named.ToDisplayString(SymbolDisplayFormat.MinimallyQualifiedFormat)}' (use IReadOnlyList<T>, IReadOnlyDictionary<TKey, TValue>, or ImmutableArray<T>)";
                return true;
            }
        }

        reason = string.Empty;
        return false;
    }
}
