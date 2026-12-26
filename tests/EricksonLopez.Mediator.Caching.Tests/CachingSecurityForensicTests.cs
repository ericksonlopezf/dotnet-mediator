// Copyright © Erickson Lopez. MIT License.
using System;
using System.Collections.Concurrent;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using AwesomeAssertions;
using EricksonLopez.Caching;
using EricksonLopez.Result;
using Microsoft.Extensions.DependencyInjection;
using NSubstitute;
using Xunit;

namespace EricksonLopez.Mediator.Caching.Tests;

public sealed class CachingSecurityForensicTests
{
    private sealed class StubCompanyContext(string? tenantId, string? companyId) : ITenantCompanyCacheContext
    {
        public string? TenantId { get; } = tenantId;
        public string? CompanyId { get; } = companyId;
    }

    [Cacheable(180)]
    private sealed record AttributeTtlBalanceQuery(string AccountId) : IQuery<decimal>, ICacheableRequest
    {
        public string CacheKey => $"acct:{AccountId}";
        public TimeSpan? Expiration => null;
    }

    private sealed record InvalidateBalanceCmd : ICommand<Unit>, IInvalidateCacheRequest
    {
        public string CachePrefix => "query:";
    }

    [Fact]
    public void TenantCompanyCacheKeyFormatter_WhenTenantOrCompanyContainsColonDelimiter_ThrowsInvalidOperationException()
    {
        Action actTenant = () => TenantCompanyCacheKeyFormatter.FormatQueryKey(
            "acme:company:corp",
            "evil",
            typeof(AttributeTtlBalanceQuery),
            "k1");
        Action actCompany = () => TenantCompanyCacheKeyFormatter.FormatQueryKey(
            "acme",
            "corp:company:evil",
            typeof(AttributeTtlBalanceQuery),
            "k1");

        actTenant.Should().Throw<InvalidOperationException>();
        actCompany.Should().Throw<InvalidOperationException>();
    }

    [Fact]
    public void Formatters_WhenKeyAttemptsCrossTenantPrefixBypass_ThrowsInvalidOperationException()
    {
        Action actTenant = () => TenantCacheKeyFormatter.ScopeKey("tenant-attacker", "tenant:tenant-victim:secret");
        Action actCompany = () => TenantCompanyCacheKeyFormatter.FormatPrefix("tenant-attacker", "comp-a", "tenant:tenant-victim:company:comp-b:query");

        actTenant.Should().Throw<InvalidOperationException>();
        actCompany.Should().Throw<InvalidOperationException>();
    }

    [Fact]
    public async Task CachingPipelineBehavior_UnderTenantCompanyContext_EvictsCompanyScopedEntriesAndHonorsCacheableAttribute()
    {
        var store = new ConcurrentDictionary<string, decimal>();
        CacheEntryOptions? capturedOptions = null;
        var cache = Substitute.For<ICacheProvider>();

        cache.GetAsync<decimal>(Arg.Any<string>(), Arg.Any<CancellationToken>())
            .Returns(ci =>
            {
                string key = ci.ArgAt<string>(0);
                return store.TryGetValue(key, out decimal val)
                    ? Task.FromResult(Result<decimal>.Success(val))
                    : Task.FromResult(Result<decimal>.Failure(Error.NotFound("MISS", "Miss")));
            });

        cache.When(c => c.SetAsync(Arg.Any<string>(), Arg.Any<decimal>(), Arg.Any<CacheEntryOptions?>(), Arg.Any<CancellationToken>()))
            .Do(ci =>
            {
                store[ci.ArgAt<string>(0)] = ci.ArgAt<decimal>(1);
                capturedOptions = ci.ArgAt<CacheEntryOptions?>(2);
            });

        cache.When(c => c.RemoveByPrefixAsync(Arg.Any<string>(), Arg.Any<CancellationToken>()))
            .Do(ci =>
            {
                string pfx = ci.ArgAt<string>(0);
                foreach (string k in store.Keys.Where(k => k.StartsWith(pfx, StringComparison.Ordinal)).ToList())
                {
                    store.TryRemove(k, out _);
                }
            });

        var ctx = new StubCompanyContext("T1", "C1");
        var queryBehavior = new CachingPipelineBehavior<AttributeTtlBalanceQuery, decimal>(cache, ctx);
        var invBehavior = new CachingPipelineBehavior<InvalidateBalanceCmd, Unit>(cache, ctx);

        decimal current = 100m;
        decimal r1 = await queryBehavior.Handle(
            new AttributeTtlBalanceQuery("A1"),
            new TestNextContinuation<decimal>(() => ValueTask.FromResult(current)),
            CancellationToken.None);

        r1.Should().Be(100m);
        capturedOptions.Should().NotBeNull();
        capturedOptions!.AbsoluteExpirationRelativeToNow.Should().Be(TimeSpan.FromSeconds(180));

        current = 250m;
        await invBehavior.Handle(
            new InvalidateBalanceCmd(),
            new TestNextContinuation<Unit>(() => ValueTask.FromResult(Unit.Value)),
            CancellationToken.None);

        decimal r2 = await queryBehavior.Handle(
            new AttributeTtlBalanceQuery("A1"),
            new TestNextContinuation<decimal>(() => ValueTask.FromResult(current)),
            CancellationToken.None);

        r2.Should().Be(250m);
    }

    [Fact]
    public async Task CachingPipelineBehavior_WhenCompanyContextHasWhitespaceCompanyId_FailsClosedInsteadOfFallingBack()
    {
        var cache = Substitute.For<ICacheProvider>();
        var brokenCtx = new StubCompanyContext("T1", "   ");
        var queryBehavior = new CachingPipelineBehavior<AttributeTtlBalanceQuery, decimal>(cache, brokenCtx);

        Func<Task> act = async () => await queryBehavior.Handle(
            new AttributeTtlBalanceQuery("A1"),
            new TestNextContinuation<decimal>(() => ValueTask.FromResult(10m)),
            CancellationToken.None);

        await act.Should().ThrowAsync<InvalidOperationException>();
    }

    [Fact]
    public void AddMediatorCaching_WhenAnotherOpenPipelineBehaviorAlreadyRegistered_DoesNotDropCachingBehavior()
    {
        var services = new ServiceCollection();
        services.AddTransient(typeof(IPipelineBehavior<,>), typeof(DummyFirstOpenBehavior<,>));
        services.AddMediatorCaching();

        services.Count(d => d.ServiceType == typeof(IPipelineBehavior<,>)).Should().Be(2);
    }

    private sealed class DummyFirstOpenBehavior<TRequest, TResponse> : IPipelineBehavior<TRequest, TResponse>
    {
        public ValueTask<TResponse> Handle<TNext>(TRequest request, TNext next, CancellationToken cancellationToken = default)
            where TNext : struct, INext<TResponse>
            => next.InvokeAsync();
    }
}
