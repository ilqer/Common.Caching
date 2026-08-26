using System.Text.Json;
using Common.Caching.Abstractions;
using Microsoft.Extensions.Caching.Distributed;
using Microsoft.Extensions.Options;
using StackExchange.Redis;

namespace Common.Caching.Redis;

public sealed class RedisCacheService : ICacheService
{
    private readonly IDistributedCache _cache;
    private readonly TimeSpan _defaultExpiration;

    public RedisCacheService(IDistributedCache cache, IOptions<CacheOptions> options)
    {
        _cache = cache;
        _defaultExpiration = options.Value.DefaultExpiration;
    }

    public async Task<T?> GetAsync<T>(string key, CancellationToken cancellationToken = default)
    {
        ValidateKey(key);

        try
        {
            return Deserialize<T>(await _cache.GetAsync(key, cancellationToken));
        }
        catch (RedisException)
        {
            return default;
        }
    }

    public Task SetAsync<T>(
        string key,
        T value,
        CancellationToken cancellationToken = default)
    {
        return SetAsync(key, value, _defaultExpiration, cancellationToken);
    }

    public async Task SetAsync<T>(
        string key,
        T value,
        TimeSpan expiration,
        CancellationToken cancellationToken = default)
    {
        ValidateKey(key);
        ValidateExpiration(expiration);

        try
        {
            await _cache.SetAsync(key, Serialize(value), CreateEntryOptions(expiration), cancellationToken);
        }
        catch (RedisException)
        {
        }
    }

    // When Redis is down this bypasses the failure like the others, so the entry is never removed. Be careful needs fix
    public async Task RemoveAsync(string key, CancellationToken cancellationToken = default)
    {
        ValidateKey(key);

        try
        {
            await _cache.RemoveAsync(key, cancellationToken);
        }
        catch (RedisException)
        {
        }
    }

    public async Task<bool> ExistsAsync(string key, CancellationToken cancellationToken = default)
    {
        ValidateKey(key);

        try
        {
            return await _cache.GetAsync(key, cancellationToken) is not null;
        }
        catch (RedisException)
        {
            return false;
        }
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

        var cached = await GetAsync<T>(key, cancellationToken);

        if (cached is not null)
        {
            return cached;
        }

        var value = await factory(cancellationToken);
        await SetAsync(key, value, expiration, cancellationToken);
        return value;
    }

    private static byte[] Serialize<T>(T value)
    {
        return JsonSerializer.SerializeToUtf8Bytes(value);
    }

    private static T? Deserialize<T>(byte[]? bytes)
    {
        return bytes is null ? default : JsonSerializer.Deserialize<T>(bytes);
    }

    private static DistributedCacheEntryOptions CreateEntryOptions(TimeSpan expiration)
    {
        return new DistributedCacheEntryOptions
        {
            AbsoluteExpirationRelativeToNow = expiration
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
