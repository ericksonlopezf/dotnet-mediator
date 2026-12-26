// Copyright © Erickson Lopez. MIT License.
using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using AwesomeAssertions;
using EricksonLopez.Caching;
using EricksonLopez.Mediator;
using EricksonLopez.Mediator.Caching;
using EricksonLopez.Result;
using Microsoft.Extensions.DependencyInjection;
using Xunit;

namespace EricksonLopez.Mediator.Caching.Tests;

public sealed class CachingMutationKillTests
{
    private sealed class FakeTenantContext(string? tenantId) : ITenantCacheContext
    {
        public string? TenantId { get; } = tenantId;
    }

    private sealed class RecordingCacheProvider : ICacheProvider
    {
        public string? LastSetKey { get; private set; }
        public CacheEntryOptions? LastSetOptions { get; private set; }
        public List<string> RemovedPrefixes { get; } = new();

        public Task<Result<T?>> GetAsync<T>(string key, CancellationToken cancellationToken = default)
            => Task.FromResult(Result<T?>.Success(default));

        public async Task<Result<T>> GetOrCreateAsync<T>(
            string key,
            Func<CancellationToken, Task<T>> factory,
            CacheEntryOptions? options = null,
            CancellationToken cancellationToken = default)
        {
            var v = await factory(cancellationToken).ConfigureAwait(false);
            return Result<T>.Success(v);
        }

        public Task<Result<bool>> SetAsync<T>(
            string key,
            T value,
            CacheEntryOptions? options = null,
            CancellationToken cancellationToken = default)
        {
            LastSetKey = key;
            LastSetOptions = options;
            return Task.FromResult(Result<bool>.Success(true));
        }

        public Task<Result<bool>> RemoveAsync(string key, CancellationToken cancellationToken = default)
            => Task.FromResult(Result<bool>.Success(true));

        public Task<Result<bool>> RemoveByPrefixAsync(string prefix, CancellationToken cancellationToken = default)
        {
            RemovedPrefixes.Add(prefix);
            return Task.FromResult(Result<bool>.Success(true));
        }

        public Task<Result<bool>> ExistsAsync(string key, CancellationToken cancellationToken = default)
            => Task.FromResult(Result<bool>.Success(false));
    }

    private readonly struct DelegateNextLocal<TResponse>(Func<ValueTask<TResponse>> callback) : INext<TResponse>
    {
        public ValueTask<TResponse> InvokeAsync() => callback();
    }

    [Cacheable(600)]
    private sealed record DualExpirationQuery(string Key, TimeSpan? OverrideExp)
        : IQuery<string>, ICacheableRequest
    {
        public string CacheKey => Key;
        public TimeSpan? Expiration => OverrideExp;
    }

    [Cacheable(0)]
    private sealed record ZeroDurationAttributeQuery(string Key) : IQuery<string>, ICacheableRequest
    {
        public string CacheKey => Key;
    }

    private sealed record SimpleInvalidationCommand(string CachePrefix)
        : ICommand<string>, IInvalidateCacheRequest;

    [Fact]
    public async Task CacheInvalidationPipelineBehavior_NullProviderAndTenantScopes_HandledAccurately()
    {
        var nullProviderBehavior = new CacheInvalidationPipelineBehavior<SimpleInvalidationCommand, string>(cacheProvider: null);
        var ok = await nullProviderBehavior.Handle(
            new SimpleInvalidationCommand("orders:"),
            new DelegateNextLocal<string>(() => new ValueTask<string>("done")),
            CancellationToken.None);
        ok.Should().Be("done");

        var provider = new RecordingCacheProvider();
        var tenantBehavior = new CacheInvalidationPipelineBehavior<SimpleInvalidationCommand, string>(
            provider,
            new FakeTenantContext("ten-9"));

        await tenantBehavior.Handle(
            new SimpleInvalidationCommand("orders:"),
            new DelegateNextLocal<string>(() => new ValueTask<string>("ok1")),
            CancellationToken.None);
        provider.RemovedPrefixes.Should().ContainSingle().Which.Should().Be("tenant:ten-9:orders:");

        provider.RemovedPrefixes.Clear();
        await tenantBehavior.Handle(
            new SimpleInvalidationCommand("   "),
            new DelegateNextLocal<string>(() => new ValueTask<string>("ok2")),
            CancellationToken.None);
        provider.RemovedPrefixes.Should().BeEmpty();

        var noTenantBehavior = new CacheInvalidationPipelineBehavior<SimpleInvalidationCommand, string>(provider, tenantContext: null);
        await noTenantBehavior.Handle(
            new SimpleInvalidationCommand("raw:"),
            new DelegateNextLocal<string>(() => new ValueTask<string>("ok3")),
            CancellationToken.None);
        provider.RemovedPrefixes.Should().ContainSingle().Which.Should().Be("raw:");
    }

    [Fact]
    public void AddMediatorCacheInvalidation_RegistersOpenBehaviorDescriptor()
    {
        var services = new ServiceCollection();
        services.AddMediatorCacheInvalidation();

        services.Any(d =>
            d.ServiceType == typeof(IPipelineBehavior<,>) &&
            d.ImplementationType == typeof(CacheInvalidationPipelineBehavior<,>)).Should().BeTrue();
    }

    [Fact]
    public async Task CachingPipelineBehavior_ExpirationPrecedenceZeroDurationAndTenantInvalidation_BehaveAsContracted()
    {
        var provider = new RecordingCacheProvider();
        var queryBehavior = new CachingPipelineBehavior<DualExpirationQuery, string>(provider);

        await queryBehavior.Handle(
            new DualExpirationQuery("k1", TimeSpan.FromSeconds(10)),
            new DelegateNextLocal<string>(() => new ValueTask<string>("v1")),
            CancellationToken.None);

        provider.LastSetOptions.Should().NotBeNull();
        provider.LastSetOptions!.AbsoluteExpirationRelativeToNow.Should().Be(TimeSpan.FromSeconds(10));

        var zeroAttrBehavior = new CachingPipelineBehavior<ZeroDurationAttributeQuery, string>(provider);
        await zeroAttrBehavior.Handle(
            new ZeroDurationAttributeQuery("k0"),
            new DelegateNextLocal<string>(() => new ValueTask<string>("v0")),
            CancellationToken.None);

        provider.LastSetOptions.Should().BeNull();

        var invBehavior = new CachingPipelineBehavior<SimpleInvalidationCommand, string>(
            provider,
            new FakeTenantContext("ten-5"));
        await invBehavior.Handle(
            new SimpleInvalidationCommand("catalog:"),
            new DelegateNextLocal<string>(() => new ValueTask<string>("inv")),
            CancellationToken.None);

        provider.RemovedPrefixes.Should().ContainSingle().Which.Should().Be("tenant:ten-5:catalog:");
    }

    [Fact]
    public void TenantCacheKeyFormatter_GuardsEscapesAndSpaceAllowance_Enforced()
    {
        Action nullType = () => TenantCacheKeyFormatter.FormatQueryKey("t", null!, "k");
        nullType.Should().Throw<ArgumentNullException>().WithParameterName("requestType");

        Action nullKey = () => TenantCacheKeyFormatter.FormatQueryKey("t", typeof(DualExpirationQuery), null!);
        nullKey.Should().Throw<ArgumentNullException>().WithParameterName("cacheKey");

        TenantCacheKeyFormatter.FormatQueryKey("  ", typeof(DualExpirationQuery), "k1")
            .Should().StartWith("query:").And.EndWith(":k1");

        TenantCacheKeyFormatter.FormatQueryKey("ten 1", typeof(DualExpirationQuery), "k1")
            .Should().StartWith("tenant:ten 1:query:").And.EndWith(":k1");

        Action nullRaw = () => TenantCacheKeyFormatter.ScopeKey("t", null!);
        nullRaw.Should().Throw<ArgumentNullException>().WithParameterName("rawKey");

        TenantCacheKeyFormatter.ScopeKey(null, "raw").Should().Be("raw");
        TenantCacheKeyFormatter.ScopeKey("  ", "raw").Should().Be("raw");
        TenantCacheKeyFormatter.ScopeKey("t1", "tenant:t1").Should().Be("tenant:t1");
        TenantCacheKeyFormatter.ScopeKey("t1", "tenant:t1:sub").Should().Be("tenant:t1:sub");
        TenantCacheKeyFormatter.ScopeKey("t1", "sub").Should().Be("tenant:t1:sub");

        Action crossTenant = () => TenantCacheKeyFormatter.ScopeKey("t1", "tenant:t2:sub");
        crossTenant.Should().Throw<InvalidOperationException>()
            .WithMessage("*Cross-tenant cache key escape rejected*");

        Action colon = () => TenantCacheKeyFormatter.ScopeKey("t:1", "sub");
        colon.Should().Throw<InvalidOperationException>()
            .WithMessage("*TenantId cannot contain ':' delimiter or control characters*");

        Action ctrl = () => TenantCacheKeyFormatter.ScopeKey("t\u0001", "sub");
        ctrl.Should().Throw<InvalidOperationException>()
            .WithMessage("*TenantId cannot contain ':' delimiter or control characters*");

        Action del = () => TenantCacheKeyFormatter.ScopeKey("t\u007F", "sub");
        del.Should().Throw<InvalidOperationException>()
            .WithMessage("*TenantId cannot contain ':' delimiter or control characters*");
    }

    [Fact]
    public void TenantCompanyCacheKeyFormatter_AllFailClosedMessagesAndBoundaries_Verified()
    {
        Action missingTenant = () => TenantCompanyCacheKeyFormatter.Format(null, "c1", "s", "k");
        missingTenant.Should().Throw<InvalidOperationException>()
            .WithMessage("*TenantId cannot be null or empty*");

        Action missingCompany = () => TenantCompanyCacheKeyFormatter.Format("t1", "  ", "s", "k");
        missingCompany.Should().Throw<InvalidOperationException>()
            .WithMessage("*CompanyId cannot be null or empty*");

        Action emptyScope = () => TenantCompanyCacheKeyFormatter.Format("t1", "c1", " ", "k");
        emptyScope.Should().Throw<ArgumentException>()
            .WithParameterName("scope")
            .WithMessage("*Cache scope cannot be null or whitespace*");

        Action emptyKey = () => TenantCompanyCacheKeyFormatter.Format("t1", "c1", "s", " ");
        emptyKey.Should().Throw<ArgumentException>()
            .WithParameterName("key")
            .WithMessage("*Cache key segment cannot be null or whitespace*");

        Action nullType = () => TenantCompanyCacheKeyFormatter.FormatQueryKey("t1", "c1", null!, "k");
        nullType.Should().Throw<ArgumentNullException>().WithParameterName("requestType");

        TenantCompanyCacheKeyFormatter.Format("t 1", "c 1", "s", "k")
            .Should().Be("tenant:t 1:company:c 1:s:k");

        TenantCompanyCacheKeyFormatter.FormatPrefix("t1", "c1", null)
            .Should().Be("tenant:t1:company:c1:");

        TenantCompanyCacheKeyFormatter.FormatPrefix("t1", "c1", "tenant:t1:company:c1")
            .Should().Be("tenant:t1:company:c1:");

        TenantCompanyCacheKeyFormatter.FormatPrefix("t1", "c1", "tenant:t1:company:c1:orders")
            .Should().Be("tenant:t1:company:c1:orders:");

        Action badPrefix = () => TenantCompanyCacheKeyFormatter.FormatPrefix("t1", "c1", "tenant:t2:company:c1:orders");
        badPrefix.Should().Throw<InvalidOperationException>()
            .WithMessage("*pre-scoped prefix does not match the active TenantId and CompanyId*");

        Action badTenantFmt = () => TenantCompanyCacheKeyFormatter.FormatPrefix(null, "c1");
        badTenantFmt.Should().Throw<InvalidOperationException>().WithMessage("*TenantId*");

        Action badCompanyFmt = () => TenantCompanyCacheKeyFormatter.FormatPrefix("t1", "");
        badCompanyFmt.Should().Throw<InvalidOperationException>().WithMessage("*CompanyId*");

        Action badDelim = () => TenantCompanyCacheKeyFormatter.Format("t:1", "c1", "s", "k");
        badDelim.Should().Throw<InvalidOperationException>()
            .WithMessage("*TenantId cannot contain ':' delimiter or control characters*");

        Action emptyGuid = () => TenantCompanyCacheKeyFormatter.Format(Guid.Empty.ToString(), "c1", "s", "k");
        emptyGuid.Should().Throw<InvalidOperationException>()
            .WithMessage("*TenantId cannot be Guid.Empty*");
    }
}
