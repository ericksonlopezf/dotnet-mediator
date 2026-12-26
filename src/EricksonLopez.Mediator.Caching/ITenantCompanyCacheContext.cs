// Copyright © Erickson Lopez. MIT License.
namespace EricksonLopez.Mediator.Caching;

/// <summary>
/// Extends <see cref="ITenantCacheContext"/> with the active company identifier for multi-tenant, multi-company holdings.
/// </summary>
public interface ITenantCompanyCacheContext : ITenantCacheContext
{
    /// <summary>
    /// Gets the active company identifier within the current tenant scope, or <see langword="null"/> if not company-scoped.
    /// </summary>
    string? CompanyId { get; }
}
