// Copyright © Erickson Lopez. MIT License.
using System;

namespace EricksonLopez.Mediator.Caching;

/// <summary>
/// Builds deterministic, fail-closed multi-tenant and multi-company cache keys and invalidation prefixes
/// in the canonical <c>tenant:{tid}:company:{cid}:{scope}:{key}</c> format.
/// </summary>
public static class TenantCompanyCacheKeyFormatter
{
    /// <summary>
    /// Formats a strictly isolated cache key as <c>tenant:{tenantId}:company:{companyId}:{scope}:{key}</c>.
    /// Fails closed by throwing <see cref="InvalidOperationException"/> if <paramref name="tenantId"/> or <paramref name="companyId"/> is missing or empty (<see cref="Guid.Empty"/>).
    /// </summary>
    /// <param name="tenantId">The active non-empty tenant identifier.</param>
    /// <param name="companyId">The active non-empty company identifier.</param>
    /// <param name="scope">The logical cache scope (e.g., <c>query:GetProducts</c> or <c>inventory</c>).</param>
    /// <param name="key">The entry-specific key segment.</param>
    /// <returns>The canonical formatted cache key.</returns>
    /// <exception cref="ArgumentException">
    /// <paramref name="scope"/> or <paramref name="key"/> is <see langword="null"/>, empty, or whitespace.
    /// </exception>
    /// <exception cref="InvalidOperationException">
    /// <paramref name="tenantId"/> or <paramref name="companyId"/> is <see langword="null"/>, whitespace,
    /// <see cref="Guid.Empty"/>, or contains invalid delimiters or control characters.
    /// </exception>
    public static string Format(string? tenantId, string? companyId, string scope, string key)
    {
        ReadOnlySpan<char> validTenant = ValidateIdentifierFailClosed(tenantId, "TenantId");
        ReadOnlySpan<char> validCompany = ValidateIdentifierFailClosed(companyId, "CompanyId");

        if (string.IsNullOrWhiteSpace(scope))
        {
            throw new ArgumentException("Cache scope cannot be null or whitespace.", nameof(scope));
        }

        if (string.IsNullOrWhiteSpace(key))
        {
            throw new ArgumentException("Cache key segment cannot be null or whitespace.", nameof(key));
        }

        return $"tenant:{validTenant}:company:{validCompany}:{scope.AsSpan().Trim()}:{key.AsSpan().Trim()}";
    }

    /// <summary>
    /// Formats a query cache key as <c>tenant:{tenantId}:company:{companyId}:query:{requestTypeName}:{cacheKey}</c>.
    /// </summary>
    /// <param name="tenantId">The active non-empty tenant identifier.</param>
    /// <param name="companyId">The active non-empty company identifier.</param>
    /// <param name="requestType">The query request type.</param>
    /// <param name="cacheKey">The query-specific cache key segment.</param>
    /// <returns>The canonical formatted query cache key.</returns>
    /// <exception cref="ArgumentNullException"><paramref name="requestType"/> is <see langword="null"/>.</exception>
    /// <exception cref="ArgumentException">
    /// <paramref name="cacheKey"/> is <see langword="null"/>, empty, or whitespace.
    /// </exception>
    /// <exception cref="InvalidOperationException">
    /// <paramref name="tenantId"/> or <paramref name="companyId"/> is <see langword="null"/>, whitespace,
    /// <see cref="Guid.Empty"/>, or contains invalid delimiters or control characters.
    /// </exception>
    public static string FormatQueryKey(string? tenantId, string? companyId, Type requestType, string cacheKey)
    {
        ArgumentNullException.ThrowIfNull(requestType);
        return Format(tenantId, companyId, $"query:{requestType.Name}", cacheKey);
    }

    /// <summary>
    /// Formats a deterministic eviction prefix <c>tenant:{tenantId}:company:{companyId}:</c> or
    /// <c>tenant:{tenantId}:company:{companyId}:{scope}:</c>, failing closed when tenant or company context is missing.
    /// </summary>
    /// <param name="tenantId">The active non-empty tenant identifier.</param>
    /// <param name="companyId">The active non-empty company identifier.</param>
    /// <param name="scope">Optional scope suffix.</param>
    /// <returns>The canonical eviction prefix.</returns>
    /// <exception cref="InvalidOperationException">
    /// <paramref name="tenantId"/> or <paramref name="companyId"/> is <see langword="null"/>, whitespace,
    /// <see cref="Guid.Empty"/>, or contains invalid delimiters or control characters, or <paramref name="scope"/>
    /// attempts a cross-tenant or cross-company prefix escape.
    /// </exception>
    public static string FormatPrefix(string? tenantId, string? companyId, string? scope = null)
    {
        ReadOnlySpan<char> validTenant = ValidateIdentifierFailClosed(tenantId, "TenantId");
        ReadOnlySpan<char> validCompany = ValidateIdentifierFailClosed(companyId, "CompanyId");

        if (string.IsNullOrWhiteSpace(scope))
        {
            return $"tenant:{validTenant}:company:{validCompany}:";
        }

        ReadOnlySpan<char> cleanScope = scope.AsSpan().Trim().TrimEnd(':');
        if (cleanScope.StartsWith("tenant:", StringComparison.Ordinal))
        {
            string expectedRoot = $"tenant:{validTenant}:company:{validCompany}";
            if (cleanScope.Equals(expectedRoot, StringComparison.Ordinal) ||
                cleanScope.StartsWith($"{expectedRoot}:", StringComparison.Ordinal))
            {
                return $"{cleanScope}:";
            }

            throw new InvalidOperationException(
                "Fail-closed cache isolation violation: pre-scoped prefix does not match the active TenantId and CompanyId.");
        }

        return $"tenant:{validTenant}:company:{validCompany}:{cleanScope}:";
    }

    private static ReadOnlySpan<char> ValidateIdentifierFailClosed(string? value, string name)
    {
        if (string.IsNullOrWhiteSpace(value))
        {
            throw new InvalidOperationException(
                $"Fail-closed cache isolation violation: {name} cannot be null or empty when formatting tenant/company cache keys.");
        }

        ReadOnlySpan<char> trimmed = value.AsSpan().Trim();
        foreach (char c in trimmed)
        {
            if (c == ':' || c < '\u0020' || c == '\u007F')
            {
                throw new InvalidOperationException(
                    $"Fail-closed cache isolation violation: {name} cannot contain ':' delimiter or control characters.");
            }
        }

        if (Guid.TryParse(trimmed, out Guid parsed) && parsed == Guid.Empty)
        {
            throw new InvalidOperationException(
                $"Fail-closed cache isolation violation: {name} cannot be Guid.Empty ('{trimmed}').");
        }

        return trimmed;
    }
}
