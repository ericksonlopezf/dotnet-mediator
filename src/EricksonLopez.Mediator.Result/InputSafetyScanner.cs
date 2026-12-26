// Copyright © Erickson Lopez. MIT License.
using System;
using System.Collections;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.Diagnostics.CodeAnalysis;
using System.Linq;
using System.Reflection;
using System.Runtime.CompilerServices;
using System.Text.RegularExpressions;
using EricksonLopez.Result;

namespace EricksonLopez.Mediator.Result;

/// <summary>
/// Provides reusable input-safety scanning for inbound mediator requests, guarding against
/// C0 control characters (including PostgreSQL-incompatible null bytes) and unambiguous
/// HTML/script-injection vectors before requests reach handlers or persistence.
/// </summary>
public static partial class InputSafetyScanner
{
    /// <summary>
    /// Specifies the default maximum object-graph recursion depth when scanning request properties (<c>4</c>).
    /// </summary>
    public const int DefaultMaxScanDepth = 4;

    private static readonly ConcurrentDictionary<Type, PropertyInfo[]> PropertyCache = new();

    /// <summary>
    /// Inspects an arbitrary request object graph for unsafe string content up to <paramref name="maxDepth"/>.
    /// </summary>
    /// <param name="value">The root request object to inspect.</param>
    /// <param name="error">When this method returns <see langword="true"/>, contains the validation error describing the violation.</param>
    /// <param name="maxDepth">The maximum recursion depth for nested complex objects.</param>
    /// <param name="shouldRecurse">An optional predicate determining whether a non-scalar property type should be recursively scanned.</param>
    /// <returns><see langword="true"/> if unsafe input was detected; otherwise, <see langword="false"/>.</returns>
    public static bool TryFindUnsafeInput(
        object? value,
        out Error error,
        int maxDepth = DefaultMaxScanDepth,
        Func<Type, bool>? shouldRecurse = null)
    {
        return TryFindUnsafeInputCore(value, depth: 0, maxDepth, shouldRecurse, visited: null, out error);
    }

    /// <summary>
    /// Validates a single string value for disallowed control characters and dangerous HTML/script markup.
    /// </summary>
    /// <param name="value">The string to validate.</param>
    /// <param name="error">When this method returns <see langword="true"/>, contains the validation error describing the violation.</param>
    /// <returns><see langword="true"/> if the string contains unsafe content; otherwise, <see langword="false"/>.</returns>
    public static bool TryValidateString(string? value, out Error error)
    {
        error = Error.None;
        if (string.IsNullOrEmpty(value))
        {
            return false;
        }

        foreach (char c in value)
        {
            if ((c < '\u0020' && c is not ('\t' or '\n' or '\r')) || c == '\u007F')
            {
                error = Error.Validation(
                    "Input.ControlCharacters",
                    "Input contains disallowed control characters.");
                return true;
            }
        }

        if (DangerousMarkupRegex().IsMatch(value))
        {
            error = Error.Validation(
                "Input.UnsafeMarkup",
                "Input contains disallowed HTML or script content.");
            return true;
        }

        return false;
    }

    /// <summary>
    /// Determines whether the specified type is a scalar primitive/value type that does not require property recursion.
    /// </summary>
    /// <param name="type">The type to inspect.</param>
    /// <returns><see langword="true"/> if the type is scalar; otherwise, <see langword="false"/>.</returns>
    /// <exception cref="ArgumentNullException"><paramref name="type"/> is <see langword="null"/>.</exception>
    public static bool IsScalar(Type type)
    {
        ArgumentNullException.ThrowIfNull(type);

        var underlying = Nullable.GetUnderlyingType(type) ?? type;
        return underlying.IsPrimitive
               || underlying.IsEnum
               || underlying == typeof(string)
               || underlying == typeof(decimal)
               || underlying == typeof(Guid)
               || underlying == typeof(DateTime)
               || underlying == typeof(DateTimeOffset)
               || underlying == typeof(DateOnly)
               || underlying == typeof(TimeOnly)
               || underlying == typeof(TimeSpan);
    }

    private static bool TryFindUnsafeInputCore(
        object? value,
        int depth,
        int maxDepth,
        Func<Type, bool>? shouldRecurse,
        HashSet<object>? visited,
        out Error error)
    {
        error = Error.None;

        if (value is null || depth > maxDepth)
        {
            return false;
        }

        if (value is string s)
        {
            return TryValidateString(s, out error);
        }

        var type = value.GetType();
        if (!type.IsValueType)
        {
            visited ??= new HashSet<object>(ReferenceEqualityComparer.Instance);
            if (!visited.Add(value))
            {
                return false;
            }
        }

        if (value is ITuple tuple)
        {
            for (int i = 0; i < tuple.Length; i++)
            {
                var elem = tuple[i];
                if (elem is string tupleStr)
                {
                    if (TryValidateString(tupleStr, out error))
                    {
                        return true;
                    }
                }
                else if (elem is not null &&
                         EvaluateShouldRecurse(elem.GetType(), shouldRecurse) &&
                         TryFindUnsafeInputCore(elem, depth + 1, maxDepth, shouldRecurse, visited, out error))
                {
                    return true;
                }
            }

            return false;
        }

        if (value is DictionaryEntry dictEntry)
        {
            if (TryInspectKeyOrValue(dictEntry.Key, depth, maxDepth, shouldRecurse, visited, out error) ||
                TryInspectKeyOrValue(dictEntry.Value, depth, maxDepth, shouldRecurse, visited, out error))
            {
                return true;
            }

            return false;
        }

        if (value is IEnumerable enumerable && !IsScalar(type))
        {
            foreach (var item in enumerable)
            {
                if (item is string itemString)
                {
                    if (TryValidateString(itemString, out error))
                    {
                        return true;
                    }
                }
                else if (item is not null &&
                         EvaluateShouldRecurse(item.GetType(), shouldRecurse) &&
                         TryFindUnsafeInputCore(item, depth + 1, maxDepth, shouldRecurse, visited, out error))
                {
                    return true;
                }
            }

            return false;
        }

        foreach (var property in GetScannableProperties(type))
        {
            object? propertyValue;
            try
            {
                propertyValue = property.GetValue(value);
            }
            catch (TargetInvocationException)
            {
                continue;
            }

            switch (propertyValue)
            {
                case null:
                    continue;
                case string propertyString when TryValidateString(propertyString, out error):
                    return true;
                case string:
                    continue;
                default:
                    if (EvaluateShouldRecurse(propertyValue.GetType(), shouldRecurse) &&
                        TryFindUnsafeInputCore(propertyValue, depth + 1, maxDepth, shouldRecurse, visited, out error))
                    {
                        return true;
                    }

                    break;
            }
        }

        return false;
    }

    private static bool TryInspectKeyOrValue(
        object? candidate,
        int depth,
        int maxDepth,
        Func<Type, bool>? shouldRecurse,
        HashSet<object>? visited,
        out Error error)
    {
        error = Error.None;
        if (candidate is null)
        {
            return false;
        }

        if (candidate is string candidateString)
        {
            return TryValidateString(candidateString, out error);
        }

        return EvaluateShouldRecurse(candidate.GetType(), shouldRecurse) &&
               TryFindUnsafeInputCore(candidate, depth + 1, maxDepth, shouldRecurse, visited, out error);
    }

    private static bool EvaluateShouldRecurse(Type type, Func<Type, bool>? shouldRecurse)
    {
        if (IsScalar(type))
        {
            return false;
        }

        if (shouldRecurse is not null)
        {
            return shouldRecurse(type);
        }

        return typeof(IEnumerable).IsAssignableFrom(type) ||
               typeof(ITuple).IsAssignableFrom(type) ||
               type == typeof(DictionaryEntry) ||
               (type.IsGenericType && type.GetGenericTypeDefinition() == typeof(KeyValuePair<,>)) ||
               type.Namespace is null ||
               (!type.Namespace.StartsWith("System", StringComparison.Ordinal) &&
                !type.Namespace.StartsWith("Microsoft", StringComparison.Ordinal));
    }

    private static PropertyInfo[] GetScannableProperties(Type type) =>
        PropertyCache.GetOrAdd(type, static t => InspectPublicProperties(t));

    [UnconditionalSuppressMessage(
        "Trimming",
        "IL2070:this.GetType().GetProperties()",
        Justification = "Request DTO public properties are preserved by mediator handlers and serializers.")]
    private static PropertyInfo[] InspectPublicProperties(Type type) =>
        type.GetProperties(BindingFlags.Public | BindingFlags.Instance)
            .Where(static p => p.CanRead && p.GetIndexParameters().Length == 0)
            .ToArray();

    [GeneratedRegex(
        @"<\s*/?\s*(script|iframe|img|svg|object|embed|form|input|link|meta|base|style|body|html|audio|video|source|details|marquee|math|textarea|frame|frameset|applet)\b|javascript:|vbscript:|data:text/html",
        RegexOptions.IgnoreCase | RegexOptions.CultureInvariant,
        1000)]
    private static partial Regex DangerousMarkupRegex();
}
