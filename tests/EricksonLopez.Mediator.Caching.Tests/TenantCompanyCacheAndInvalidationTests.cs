// Copyright © Erickson Lopez. MIT License.
using System;
using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;
using AwesomeAssertions;
using EricksonLopez.Caching;
using EricksonLopez.Mediator;
using EricksonLopez.Mediator.Caching;
using EricksonLopez.Result;
using Xunit;

namespace EricksonLopez.Mediator.Caching.Tests;

public sealed class TenantCompanyCacheAndInvalidationTests
{
    private sealed class FakeTenantCompanyContext(string? tenantId, string? companyId) : ITenantCompanyCacheContext
    {
        public string? TenantId { get; } = tenantId;
        public string? CompanyId { get; } = companyId;
    }

    private sealed record SampleInvalidatingCommand(IReadOnlyList<string> InvalidatedScopes)
        : ICommand<Result<int>>, IInvalidatesQueryCache;

    private readonly struct ConstantNext<TResponse>(TResponse value) : INext<TResponse>
    {
        public ValueTask<TResponse> InvokeAsync() => new(value);
    }

    private sealed class ThrowingRedisCacheProvider : ICacheProvider
    {
        public int RemoveCalls { get; private set; }

        public Task<Result<T?>> GetAsync<T>(string key, CancellationToken cancellationToken = default)
            => Task.FromResult(Result<T?>.Success(default));

        public Task<Result<T>> GetOrCreateAsync<T>(
            string key,
            Func<CancellationToken, Task<T>> factory,
            CacheEntryOptions? options = null,
            CancellationToken cancellationToken = default)
            => factory(cancellationToken).ContinueWith(t => Result<T>.Success(t.GetAwaiter().GetResult()), cancellationToken);

        public Task<Result<bool>> SetAsync<T>(
            string key,
            T value,
            CacheEntryOptions? options = null,
            CancellationToken cancellationToken = default)
            => Task.FromResult(Result<bool>.Success(true));

        public Task<Result<bool>> RemoveAsync(string key, CancellationToken cancellationToken = default)
            => Task.FromResult(Result<bool>.Success(true));

        public Task<Result<bool>> ExistsAsync(string key, CancellationToken cancellationToken = default)
            => Task.FromResult(Result<bool>.Success(false));

        public Task<Result<bool>> RemoveByPrefixAsync(string prefix, CancellationToken cancellationToken = default)
        {
            RemoveCalls++;
            throw new InvalidOperationException("Simulated post-commit Redis socket timeout");
        }
    }

    [Fact]
    public void TenantCompanyCacheKeyFormatter_FormatsCanonicalKeyAndFailsClosedOnEmptyIds()
    {
        string key = TenantCompanyCacheKeyFormatter.Format("ten-1", "comp-2", "inventory", "stock:42");
        key.Should().Be("tenant:ten-1:company:comp-2:inventory:stock:42");

        string prefix = TenantCompanyCacheKeyFormatter.FormatPrefix("ten-1", "comp-2", "query:GetStock");
        prefix.Should().Be("tenant:ten-1:company:comp-2:query:GetStock:");

        Action emptyTenant = () => TenantCompanyCacheKeyFormatter.Format("", "comp-2", "s", "k");
        emptyTenant.Should().Throw<InvalidOperationException>();

        Action emptyGuidTenant = () => TenantCompanyCacheKeyFormatter.Format(Guid.Empty.ToString(), "comp-2", "s", "k");
        emptyGuidTenant.Should().Throw<InvalidOperationException>();

        Action emptyCompany = () => TenantCompanyCacheKeyFormatter.Format("ten-1", "   ", "s", "k");
        emptyCompany.Should().Throw<InvalidOperationException>();
    }

    [Fact]
    public async Task CacheInvalidationPipelineBehavior_SuppressesPostCommitRedisExceptionsAndSkipsFailedResults()
    {
        var provider = new ThrowingRedisCacheProvider();
        var context = new FakeTenantCompanyContext("t-100", "c-200");
        Exception? capturedEx = null;
        string? capturedPrefix = null;

        var behavior = new CacheInvalidationPipelineBehavior<SampleInvalidatingCommand, Result<int>>(
            provider,
            context,
            (ex, pfx) =>
            {
                capturedEx = ex;
                capturedPrefix = pfx;
            });

        var cmd = new SampleInvalidatingCommand(["query:GetCatalog"]);

        // 1. Failed Result<int> -> must NOT invoke cache eviction
        var failRes = await behavior.Handle(
            cmd,
            new ConstantNext<Result<int>>(Result<int>.Failure(Error.Validation("Bad", "Invalid"))),
            CancellationToken.None);

        failRes.IsFailure.Should().BeTrue();
        provider.RemoveCalls.Should().Be(0);

        // 2. Successful Result<int> -> invokes eviction, suppresses Redis exception, preserves committed Result!
        var okRes = await behavior.Handle(
            cmd,
            new ConstantNext<Result<int>>(Result<int>.Success(77)),
            CancellationToken.None);

        okRes.IsSuccess.Should().BeTrue();
        okRes.Value.Should().Be(77);
        provider.RemoveCalls.Should().Be(1);
        capturedEx.Should().NotBeNull();
        capturedPrefix.Should().Be("tenant:t-100:company:c-200:query:GetCatalog:");
    }
}
