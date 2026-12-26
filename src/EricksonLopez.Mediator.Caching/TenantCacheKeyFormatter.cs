// Copyright © Erickson Lopez. MIT License.
using System;

namespace EricksonLopez.Mediator.Caching;

/// <summary>
/// Builds deterministic, tenant-isolated cache keys and invalidation prefixes for mediator requests.
/// </summary>
public static class TenantCacheKeyFormatter
{
    /// <summary>
    /// Formats a tenant-isolated query cache key in the canonical format
    /// <c>tenant:{tenantId}:query:{requestTypeFullName}:{cacheKey}</c>.
    /// </summary>
    /// <param name="tenantId">The tenant identifier, or <see langword="null"/>/whitespace for non-tenant-scoped keys.</param>
    /// <param name="requestType">The mediator request type.</param>
    /// <param name="cacheKey">The request-specific cache key segment.</param>
    /// <returns>The formatted cache key.</returns>
    /// <exception cref="ArgumentNullException">
    /// <paramref name="requestType"/> or <paramref name="cacheKey"/> is <see langword="null"/>.
    /// </exception>
    /// <exception cref="InvalidOperationException">
    /// <paramref name="tenantId"/> contains a reserved <c>':'</c> delimiter or control characters.
    /// </exception>
    public static string FormatQueryKey(string? tenantId, Type requestType, string cacheKey)
    {
        ArgumentNullException.ThrowIfNull(requestType);
        ArgumentNullException.ThrowIfNull(cacheKey);

        var typeName = requestType.FullName ?? requestType.Name;
        if (string.IsNullOrWhiteSpace(tenantId))
        {
            return $"query:{typeName}:{cacheKey}";
        }

        ReadOnlySpan<char> validTenant = ValidateTenantSegment(tenantId);
        return $"tenant:{validTenant}:query:{typeName}:{cacheKey}";
    }

    /// <summary>
    /// Formats a cache key prefixed with the active tenant identifier when present.
    /// </summary>
    /// <param name="tenantId">The tenant identifier, or <see langword="null"/>/whitespace to return <paramref name="rawKey"/> unchanged.</param>
    /// <param name="rawKey">The raw cache key or prefix.</param>
    /// <returns>The tenant-scoped cache key or prefix.</returns>
    /// <exception cref="ArgumentNullException"><paramref name="rawKey"/> is <see langword="null"/>.</exception>
    /// <exception cref="InvalidOperationException">
    /// <paramref name="tenantId"/> contains a reserved delimiter or control characters, or <paramref name="rawKey"/>
    /// attempts a cross-tenant prefix escape.
    /// </exception>
    public static string ScopeKey(string? tenantId, string rawKey)
    {
        ArgumentNullException.ThrowIfNull(rawKey);

        if (string.IsNullOrWhiteSpace(tenantId))
        {
            return rawKey;
        }

        ReadOnlySpan<char> validTenant = ValidateTenantSegment(tenantId);
        string expectedPrefix = $"tenant:{validTenant}:";
        if (rawKey.StartsWith("tenant:", StringComparison.Ordinal))
        {
            if (rawKey.StartsWith(expectedPrefix, StringComparison.Ordinal) ||
                string.Equals(rawKey, $"tenant:{validTenant}", StringComparison.Ordinal))
            {
                return rawKey;
            }

            throw new InvalidOperationException(
                "Cross-tenant cache key escape rejected: pre-scoped key does not match the active TenantId.");
        }

        return $"{expectedPrefix}{rawKey}";
    }

    private static ReadOnlySpan<char> ValidateTenantSegment(string tenantId)
    {
        ReadOnlySpan<char> trimmed = tenantId.AsSpan().Trim();
        foreach (char c in trimmed)
        {
            if (c == ':' || c < '\u0020' || c == '\u007F')
            {
                throw new InvalidOperationException(
                    "Cache isolation violation: TenantId cannot contain ':' delimiter or control characters.");
            }
        }

        return trimmed;
    }
}
