using System.Collections.Concurrent;
using Common.Caching.Abstractions;
using Microsoft.Extensions.Caching.Memory;
using Microsoft.Extensions.Options;

namespace Common.Caching.Memory;

public sealed class MemoryCacheService : ICacheService
{
    private readonly IMemoryCache _cache;
    private readonly ConcurrentDictionary<string, SemaphoreSlim> _keyLocks = new();
    private readonly TimeSpan _defaultExpiration;

    public MemoryCacheService(IMemoryCache cache, IOptions<MemoryOptions> options)
    {
        _cache = cache;
        _defaultExpiration = options.Value.DefaultExpiration;
    }

    public Task<T?> GetAsync<T>(string key, CancellationToken cancellationToken = default)
    {
        ValidateKey(key);

        _cache.TryGetValue(key, out T? value);
        return Task.FromResult(value);
    }

    public Task SetAsync<T>(
        string key,
        T value,
        CancellationToken cancellationToken = default)
    {
        return SetAsync(key, value, _defaultExpiration, cancellationToken);
    }

    public Task SetAsync<T>(
        string key,
        T value,
        TimeSpan expiration,
        CancellationToken cancellationToken = default)
    {
        ValidateKey(key);
        ValidateExpiration(expiration);

        _cache.Set(key, value, CreateEntryOptions(expiration));
        return Task.CompletedTask;
    }

    public Task RemoveAsync(string key, CancellationToken cancellationToken = default)
    {
        ValidateKey(key);

        _cache.Remove(key);
        return Task.CompletedTask;
    }

    public Task<bool> ExistsAsync(string key, CancellationToken cancellationToken = default)
    {
        ValidateKey(key);

        return Task.FromResult(_cache.TryGetValue(key, out _));
    }

    public Task<T> GetOrCreateAsync<T>(
        string key,
        Func<CancellationToken, Task<T>> factory,
        CancellationToken cancellationToken = default)
    {
        return GetOrCreateAsync(key, factory, _defaultExpiration, cancellationToken);
    }

    public async Task<T> GetOrCreateAsync<T>(
        string key,
        Func<CancellationToken, Task<T>> factory,
        TimeSpan expiration,
        CancellationToken cancellationToken = default)
    {
        ValidateKey(key);
        ValidateExpiration(expiration);

        if (_cache.TryGetValue(key, out T? cached) && cached is not null)
        {
            return cached;
        }

        var keyLock = _keyLocks.GetOrAdd(key, _ => new SemaphoreSlim(1, 1));
        await keyLock.WaitAsync(cancellationToken);

        try
        {
            if (_cache.TryGetValue(key, out T? existing) && existing is not null)
            {
                return existing;
            }

            var value = await factory(cancellationToken);

            if (value is not null)
            {
                _cache.Set(key, value, CreateEntryOptions(expiration));
            }

            return value;
        }
        finally
        {
            keyLock.Release();

            if (keyLock.CurrentCount == 1)
            {
                _keyLocks.TryRemove(key, out _);
            }
        }
    }

    private static MemoryCacheEntryOptions CreateEntryOptions(TimeSpan expiration)
    {
        return new MemoryCacheEntryOptions
        {
            AbsoluteExpirationRelativeToNow = expiration,
            Size = 1
        };
    }

    private static void ValidateKey(string key)
    {
        if (string.IsNullOrWhiteSpace(key))
        {
            throw new ArgumentException("Cache key cannot be null or whitespace.", nameof(key));
        }
    }

    private static void ValidateExpiration(TimeSpan expiration)
    {
        if (expiration <= TimeSpan.Zero)
        {
            throw new ArgumentOutOfRangeException(nameof(expiration), expiration, "Expiration must be greater than zero.");
        }
    }
}
