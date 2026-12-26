// Copyright © Erickson Lopez. MIT License.
using System.Collections.Generic;

namespace EricksonLopez.Mediator.Caching;

/// <summary>
/// Defines a command contract that invalidates one or more logical query cache scopes after successful execution.
/// </summary>
public interface IInvalidatesQueryCache
{
    /// <summary>
    /// Gets the logical cache scopes (e.g., query names or domain scopes) to evict under the active tenant/company prefix.
    /// </summary>
    IReadOnlyList<string> InvalidatedScopes { get; }

    /// <summary>
    /// Gets a value indicating whether all cached entries under the active tenant and company prefix should be evicted.
    /// </summary>
    bool InvalidateAllCompanyQueries => false;
}
