// Copyright © Erickson Lopez. MIT License.
using System;
using System.Collections.Concurrent;
using System.Threading;
using System.Threading.Tasks;
using EricksonLopez.Caching;
using EricksonLopez.Result;

namespace Sample.Support;

/// <summary>
/// Deterministic in-memory <see cref="ICacheProvider"/> implementation for offline showcase execution
/// without external Redis or distributed cache dependencies.
/// </summary>
public sealed class InMemoryShowcaseCacheProvider : ICacheProvider
{
    private readonly ConcurrentDictionary<string, object?> _entries = new(StringComparer.Ordinal);

    /// <summary>
    /// Gets the current number of cached entries.
    /// </summary>
    public int Count => _entries.Count;

    /// <inheritdoc/>
    public Task<Result<T?>> GetAsync<T>(string key, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(key);
        cancellationToken.ThrowIfCancellationRequested();

        if (_entries.TryGetValue(key, out var raw) && raw is T typed)
        {
            return Task.FromResult(Result<T?>.Success(typed));
        }

        return Task.FromResult(Result<T?>.Success(default));
    }

    /// <inheritdoc/>
    public async Task<Result<T>> GetOrCreateAsync<T>(
        string key,
        Func<CancellationToken, Task<T>> factory,
        CacheEntryOptions? options = null,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(key);
        ArgumentNullException.ThrowIfNull(factory);
        cancellationToken.ThrowIfCancellationRequested();

        if (_entries.TryGetValue(key, out var existing) && existing is T typed)
        {
            return Result<T>.Success(typed);
        }

        var created = await factory(cancellationToken).ConfigureAwait(false);
        _entries[key] = created;
        return Result<T>.Success(created);
    }

    /// <inheritdoc/>
    public Task<Result<bool>> SetAsync<T>(
        string key,
        T value,
        CacheEntryOptions? options = null,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(key);
        cancellationToken.ThrowIfCancellationRequested();
        _entries[key] = value;
        return Task.FromResult(Result<bool>.Success(true));
    }

    /// <inheritdoc/>
    public Task<Result<bool>> RemoveAsync(string key, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(key);
        cancellationToken.ThrowIfCancellationRequested();
        return Task.FromResult(Result<bool>.Success(_entries.TryRemove(key, out _)));
    }

    /// <inheritdoc/>
    public Task<Result<bool>> RemoveByPrefixAsync(string prefix, CancellationToken cancellationToken = default)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(prefix);
        cancellationToken.ThrowIfCancellationRequested();

        foreach (var key in _entries.Keys)
        {
            if (key.StartsWith(prefix, StringComparison.Ordinal))
            {
                _entries.TryRemove(key, out _);
            }
        }

        return Task.FromResult(Result<bool>.Success(true));
    }

    /// <inheritdoc/>
    public Task<Result<bool>> ExistsAsync(string key, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(key);
        cancellationToken.ThrowIfCancellationRequested();
        return Task.FromResult(Result<bool>.Success(_entries.ContainsKey(key)));
    }
}
