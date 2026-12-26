// Copyright © Erickson Lopez. MIT License.
using System;
using System.Threading;
using System.Threading.Tasks;
using EricksonLopez.Caching;
using EricksonLopez.Result;

namespace EricksonLopez.Mediator.Caching;

/// <summary>
/// Provides a post-commit cache invalidation pipeline behavior that inspects <see cref="IResultOutcome"/>
/// without reflection or boxing and wraps distributed cache prefix evictions in a fail-safe boundary so
/// transient cache outages never fail an already-committed business transaction.
/// </summary>
/// <typeparam name="TRequest">The request type.</typeparam>
/// <typeparam name="TResponse">The response type.</typeparam>
public sealed class CacheInvalidationPipelineBehavior<TRequest, TResponse> : IPipelineBehavior<TRequest, TResponse>
{
    private readonly ICacheProvider? _cacheProvider;
    private readonly ITenantCacheContext? _tenantContext;
    private readonly Action<Exception, string>? _onInvalidationFailure;

    /// <summary>
    /// Initializes a new instance of the <see cref="CacheInvalidationPipelineBehavior{TRequest, TResponse}"/> class.
    /// </summary>
    /// <param name="cacheProvider">The optional distributed/hybrid cache provider.</param>
    /// <param name="tenantContext">The optional tenant or tenant+company cache context.</param>
    /// <param name="onInvalidationFailure">Optional diagnostic callback invoked when a post-commit eviction encounters an exception.</param>
    public CacheInvalidationPipelineBehavior(
        ICacheProvider? cacheProvider = null,
        ITenantCacheContext? tenantContext = null,
        Action<Exception, string>? onInvalidationFailure = null)
    {
        _cacheProvider = cacheProvider;
        _tenantContext = tenantContext;
        _onInvalidationFailure = onInvalidationFailure;
    }

    /// <inheritdoc />
    public async ValueTask<TResponse> Handle<TNext>(
        TRequest request,
        TNext next,
        CancellationToken cancellationToken)
        where TNext : struct, INext<TResponse>
    {
        TResponse response = await next.InvokeAsync().ConfigureAwait(false);

        if (_cacheProvider is null)
        {
            return response;
        }

        if (response is IResultOutcome outcome && (outcome.IsFailure || outcome.IsUninitialized))
        {
            return response;
        }

        if (request is IInvalidateCacheRequest singleInvalidator)
        {
            await TryEvictPrefixSafeAsync(singleInvalidator.CachePrefix, cancellationToken).ConfigureAwait(false);
        }

        if (request is IInvalidatesQueryCache multiInvalidator)
        {
            if (multiInvalidator.InvalidateAllCompanyQueries)
            {
                await TryEvictPrefixSafeAsync(string.Empty, cancellationToken).ConfigureAwait(false);
            }
            else
            {
                for (int i = 0; i < multiInvalidator.InvalidatedScopes.Count; i++)
                {
                    await TryEvictPrefixSafeAsync(multiInvalidator.InvalidatedScopes[i], cancellationToken).ConfigureAwait(false);
                }
            }
        }

        return response;
    }

    private async ValueTask TryEvictPrefixSafeAsync(string rawScopeOrPrefix, CancellationToken cancellationToken)
    {
        string effectivePrefix = rawScopeOrPrefix;
        try
        {
            if (_tenantContext is ITenantCompanyCacheContext companyContext)
            {
                effectivePrefix = TenantCompanyCacheKeyFormatter.FormatPrefix(
                    companyContext.TenantId,
                    companyContext.CompanyId,
                    rawScopeOrPrefix);
            }
            else if (_tenantContext is not null && !string.IsNullOrWhiteSpace(rawScopeOrPrefix))
            {
                effectivePrefix = TenantCacheKeyFormatter.ScopeKey(_tenantContext.TenantId, rawScopeOrPrefix);
            }

            if (!string.IsNullOrWhiteSpace(effectivePrefix))
            {
                await _cacheProvider!.RemoveByPrefixAsync(effectivePrefix, cancellationToken).ConfigureAwait(false);
            }
        }
        catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
        {
            // Caller cancelled after handler completion; suppress post-commit cancellation to preserve committed response.
        }
        catch (Exception ex)
        {
            _onInvalidationFailure?.Invoke(ex, effectivePrefix);
        }
    }
}
