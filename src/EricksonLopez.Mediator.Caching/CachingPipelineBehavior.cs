// Copyright © Erickson Lopez. MIT License.
using System;
using System.Threading;
using System.Threading.Tasks;
using EricksonLopez.Caching;
using EricksonLopez.Result;

namespace EricksonLopez.Mediator.Caching;

/// <summary>
/// Provides transparent response caching for requests implementing <see cref="ICacheableRequest"/> and
/// automated prefix invalidation for requests implementing <see cref="IInvalidateCacheRequest"/>.
/// </summary>
/// <typeparam name="TRequest">The request type.</typeparam>
/// <typeparam name="TResponse">The response type.</typeparam>
public sealed class CachingPipelineBehavior<TRequest, TResponse> : IPipelineBehavior<TRequest, TResponse>
{
    private static readonly TimeSpan? AttributeExpiration = ResolveAttributeExpiration();
    private readonly ICacheProvider? _cacheProvider;
    private readonly ITenantCacheContext? _tenantContext;

    /// <summary>
    /// Initializes a new instance of the <see cref="CachingPipelineBehavior{TRequest, TResponse}"/> class.
    /// </summary>
    /// <param name="cacheProvider">The optional cache provider.</param>
    /// <param name="tenantContext">The optional tenant context for multi-tenant cache key isolation.</param>
    public CachingPipelineBehavior(
        ICacheProvider? cacheProvider = null,
        ITenantCacheContext? tenantContext = null)
    {
        _cacheProvider = cacheProvider;
        _tenantContext = tenantContext;
    }

    /// <inheritdoc/>
    public async ValueTask<TResponse> Handle<TNext>(
        TRequest request,
        TNext next,
        CancellationToken cancellationToken) where TNext : struct, INext<TResponse>
    {
        if (_cacheProvider is null)
        {
            return await next.InvokeAsync().ConfigureAwait(false);
        }

        if (request is ICacheableRequest cacheable)
        {
            string effectiveKey;
            if (_tenantContext is ITenantCompanyCacheContext companyContext)
            {
                effectiveKey = TenantCompanyCacheKeyFormatter.FormatQueryKey(
                    companyContext.TenantId,
                    companyContext.CompanyId,
                    typeof(TRequest),
                    cacheable.CacheKey);
            }
            else
            {
                effectiveKey = _tenantContext is not null
                    ? TenantCacheKeyFormatter.FormatQueryKey(_tenantContext.TenantId, typeof(TRequest), cacheable.CacheKey)
                    : cacheable.CacheKey;
            }

            var cached = await _cacheProvider.GetAsync<TResponse>(effectiveKey, cancellationToken).ConfigureAwait(false);
            if (cached.IsSuccess && cached.Value is not null && (cached.Value is not IResultOutcome cachedOutcome || !cachedOutcome.IsUninitialized))
            {
                return cached.Value;
            }

            var response = await next.InvokeAsync().ConfigureAwait(false);

            if (response is IResultOutcome responseOutcome && responseOutcome.IsFailure)
            {
                return response;
            }

            var effectiveTtl = cacheable.Expiration ?? AttributeExpiration;
            var options = effectiveTtl.HasValue
                ? CacheEntryOptions.FromAbsolute(effectiveTtl.Value)
                : null;

            await _cacheProvider.SetAsync(effectiveKey, response, options, cancellationToken).ConfigureAwait(false);
            return response;
        }

        if (request is IInvalidateCacheRequest invalidator)
        {
            var response = await next.InvokeAsync().ConfigureAwait(false);

            if (response is not IResultOutcome outcome || outcome.IsSuccess)
            {
                string effectivePrefix;
                if (_tenantContext is ITenantCompanyCacheContext invalidationCompanyContext)
                {
                    effectivePrefix = TenantCompanyCacheKeyFormatter.FormatPrefix(
                        invalidationCompanyContext.TenantId,
                        invalidationCompanyContext.CompanyId,
                        invalidator.CachePrefix);
                }
                else
                {
                    effectivePrefix = _tenantContext is not null
                        ? TenantCacheKeyFormatter.ScopeKey(_tenantContext.TenantId, invalidator.CachePrefix)
                        : invalidator.CachePrefix;
                }

                await _cacheProvider.RemoveByPrefixAsync(effectivePrefix, cancellationToken).ConfigureAwait(false);
            }

            return response;
        }

        return await next.InvokeAsync().ConfigureAwait(false);
    }

    private static TimeSpan? ResolveAttributeExpiration()
    {
        return Attribute.GetCustomAttribute(typeof(TRequest), typeof(CacheableAttribute)) is CacheableAttribute attr && attr.DurationSeconds > 0
            ? TimeSpan.FromSeconds(attr.DurationSeconds)
            : null;
    }
}
