// Copyright © Erickson Lopez. MIT License.

namespace EricksonLopez.Mediator.Caching;

/// <summary>
/// Provides the ambient tenant identifier used by <see cref="CachingPipelineBehavior{TRequest, TResponse}"/>
/// to isolate cached responses and cache invalidation prefixes per tenant.
/// </summary>
public interface ITenantCacheContext
{
    /// <summary>
    /// Gets the active tenant identifier for the current execution scope, or <see langword="null"/> if not tenant-scoped.
    /// </summary>
    string? TenantId { get; }
}
