// Copyright © Erickson Lopez. MIT License.
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.Text;

namespace EricksonLopez.Mediator.Generator;

/// <summary>
/// Represents a symbol-free, value-equatable diagnostic record for incremental caching.
/// Stores primitive span coordinates rather than Roslyn <see cref="Location"/> instances so no <see cref="SyntaxTree"/> reference is retained.
/// </summary>
internal sealed record DiagnosticInfo(
    DiagnosticDescriptor Descriptor,
    bool HasLocation,
    string FilePath,
    TextSpan TextSpan,
    LinePositionSpan LineSpan,
    EquatableArray<string> MessageArgs
)
{
    /// <summary>
    /// Reconstitutes a Roslyn <see cref="Diagnostic"/> instance from the stored primitive coordinates,
    /// binding to the matching <see cref="SyntaxTree"/> in <paramref name="compilation"/> when available so <c>#pragma warning disable</c> directives apply.
    /// </summary>
    /// <param name="compilation">The current compilation used to resolve an in-tree <see cref="Location"/> without caching syntax trees.</param>
    /// <returns>A new <see cref="Diagnostic"/> instance populated with descriptor and location data.</returns>
    public Diagnostic ToDiagnostic(Compilation? compilation = null)
    {
        Location location = Location.None;
        if (HasLocation)
        {
            SyntaxTree? matchedTree = null;
            if (compilation != null)
            {
                foreach (var tree in compilation.SyntaxTrees)
                {
                    if (string.Equals(tree.FilePath, FilePath, System.StringComparison.Ordinal) && TextSpan.End <= tree.Length)
                    {
                        matchedTree = tree;
                        break;
                    }
                }
            }

            location = matchedTree != null
                ? Location.Create(matchedTree, TextSpan)
                : Location.Create(FilePath, TextSpan, LineSpan);
        }

        return MessageArgs.Count > 0
            ? Diagnostic.Create(Descriptor, location, MessageArgs.ToArray())
            : Diagnostic.Create(Descriptor, location);
    }

    /// <summary>
    /// Creates a new <see cref="DiagnosticInfo"/> instance capturing diagnostic descriptor and primitive source coordinates.
    /// </summary>
    /// <param name="descriptor">The diagnostic descriptor defining ID, title, and severity.</param>
    /// <param name="location">The optional source code location where the diagnostic occurred.</param>
    /// <param name="messageArgs">The formatting arguments for the diagnostic message.</param>
    /// <returns>A new <see cref="DiagnosticInfo"/> instance.</returns>
    public static DiagnosticInfo Create(DiagnosticDescriptor descriptor, Location? location, params string[] messageArgs)
    {
        if (location == null || location == Location.None || !location.IsInSource)
        {
            return new DiagnosticInfo(
                descriptor,
                false,
                string.Empty,
                default,
                default,
                new EquatableArray<string>(messageArgs));
        }

        FileLinePositionSpan mapped = location.GetLineSpan();
        return new DiagnosticInfo(
            descriptor,
            true,
            mapped.Path ?? string.Empty,
            location.SourceSpan,
            mapped.Span,
            new EquatableArray<string>(messageArgs));
    }
}
