using System.Collections.Concurrent;
using System.Text.Json;
using Common.Caching.Abstractions;
using Microsoft.Extensions.Caching.Distributed;
using Microsoft.Extensions.Options;
using StackExchange.Redis;

namespace Common.Caching.Redis;

public sealed class RedisCacheService : ICacheService
{
    private const string RELEASE_LOCK_SCRIPT =
        "if redis.call('get', KEYS[1]) == ARGV[1] then return redis.call('del', KEYS[1]) else return 0 end";

    private readonly IDistributedCache _cache;
    private readonly IConnectionMultiplexer? _multiplexer;
    private readonly ConcurrentDictionary<string, SemaphoreSlim> _keyLocks = new();
    private readonly TimeSpan _defaultExpiration;
    private readonly int _failureThreshold;
    private readonly TimeSpan _breakDuration;
    private readonly long? _maxValueSizeBytes;
    private readonly string _instanceName;
    private readonly TimeSpan _lockTimeout;
    private readonly TimeSpan _lockRetryDelay;
    private readonly int _lockRetryCount;
    private int _failures;
    private long _openUntilTicks;

    public RedisCacheService(
        IDistributedCache cache,
        IOptions<RedisOptions> options,
        IConnectionMultiplexer? multiplexer = null)
    {
        _cache = cache;
        _multiplexer = multiplexer;
        _defaultExpiration = options.Value.DefaultExpiration;
        _failureThreshold = options.Value.FailureThreshold;
        _breakDuration = options.Value.BreakDuration;
        _maxValueSizeBytes = options.Value.MaxValueSizeBytes;
        _instanceName = options.Value.InstanceName ?? string.Empty;
        _lockTimeout = options.Value.LockTimeout;
        _lockRetryDelay = options.Value.LockRetryDelay;
        _lockRetryCount = options.Value.LockRetryCount;
    }

    public async Task<T?> GetAsync<T>(string key, CancellationToken cancellationToken = default)
    {
        ValidateKey(key);

        var entry = await TryGetAsync<T>(key, cancellationToken);
        return entry.Value;
    }

    private async Task<CacheEntry<T>> TryGetAsync<T>(string key, CancellationToken cancellationToken)
    {
        if (IsBreakerOpen)
        {
            return CacheEntry<T>.Missing;
        }

        try
        {
            var bytes = await _cache.GetAsync(key, cancellationToken);
            RecordSuccess();

            return bytes is null
                ? CacheEntry<T>.Missing
                : new CacheEntry<T>(true, JsonSerializer.Deserialize<T>(bytes));
        }
        catch (RedisException)
        {
            RecordFailure();
            return CacheEntry<T>.Missing;
        }
        catch (JsonException)
        {
            return CacheEntry<T>.Missing;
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

        if (IsBreakerOpen)
        {
            return;
        }

        var payload = Serialize(value);

        if (_maxValueSizeBytes is not null && payload.LongLength > _maxValueSizeBytes)
        {
            return;
        }

        try
        {
            await _cache.SetAsync(key, payload, CreateEntryOptions(expiration), cancellationToken);
            RecordSuccess();
        }
        catch (RedisException)
        {
            RecordFailure();
        }
    }

    // When Redis is down this bypasses the failure like the others, so the entry is never removed. Be careful needs fix
    public async Task RemoveAsync(string key, CancellationToken cancellationToken = default)
    {
        ValidateKey(key);

        if (IsBreakerOpen)
        {
            return;
        }

        try
        {
            await _cache.RemoveAsync(key, cancellationToken);
            RecordSuccess();
        }
        catch (RedisException)
        {
            RecordFailure();
        }
    }

    public async Task<bool> ExistsAsync(string key, CancellationToken cancellationToken = default)
    {
        ValidateKey(key);

        if (IsBreakerOpen)
        {
            return false;
        }

        try
        {
            bool exists;

            if (_multiplexer is null)
            {
                exists = await _cache.GetAsync(key, cancellationToken) is not null;
            }
            else
            {
                exists = await _multiplexer.GetDatabase().KeyExistsAsync(PhysicalKey(key));
            }

            RecordSuccess();
            return exists;
        }
        catch (RedisException)
        {
            RecordFailure();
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

        var cached = await TryGetAsync<T>(key, cancellationToken);

        if (cached.Found)
        {
            return cached.Value!;
        }

        return await CreateWithLocalLockAsync(key, factory, expiration, cancellationToken);
    }

    private async Task<T> CreateWithLocalLockAsync<T>(
        string key,
        Func<CancellationToken, Task<T>> factory,
        TimeSpan expiration,
        CancellationToken cancellationToken)
    {
        var keyLock = _keyLocks.GetOrAdd(key, _ => new SemaphoreSlim(1, 1));
        await keyLock.WaitAsync(cancellationToken);

        try
        {
            var cached = await TryGetAsync<T>(key, cancellationToken);

            if (cached.Found)
            {
                return cached.Value!;
            }

            return _multiplexer is null || IsBreakerOpen
                ? await CreateAndStoreAsync(key, factory, expiration, cancellationToken)
                : await CreateWithDistributedLockAsync(key, factory, expiration, cancellationToken);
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

    private async Task<T> CreateWithDistributedLockAsync<T>(
        string key,
        Func<CancellationToken, Task<T>> factory,
        TimeSpan expiration,
        CancellationToken cancellationToken)
    {
        var database = _multiplexer!.GetDatabase();
        var lockKey = PhysicalKey($"lock:{key}");
        var token = Guid.NewGuid().ToString("N");

        try
        {
            for (var attempt = 0; attempt < _lockRetryCount; attempt++)
            {
                if (await database.StringSetAsync(lockKey, token, _lockTimeout, When.NotExists))
                {
                    try
                    {
                        return await CreateAndStoreAsync(key, factory, expiration, cancellationToken);
                    }
                    finally
                    {
                        await ReleaseLockAsync(database, lockKey, token);
                    }
                }

                await Task.Delay(_lockRetryDelay, cancellationToken);
                var cached = await TryGetAsync<T>(key, cancellationToken);

                if (cached.Found)
                {
                    return cached.Value!;
                }
            }
        }
        catch (RedisException)
        {
            RecordFailure();
        }

        return await CreateAndStoreAsync(key, factory, expiration, cancellationToken);
    }

    private async Task<T> CreateAndStoreAsync<T>(
        string key,
        Func<CancellationToken, Task<T>> factory,
        TimeSpan expiration,
        CancellationToken cancellationToken)
    {
        var value = await factory(cancellationToken);

        if (value is not null)
        {
            await SetAsync(key, value, expiration, cancellationToken);
        }

        return value;
    }

    private async Task ReleaseLockAsync(IDatabase database, string lockKey, string token)
    {
        try
        {
            await database.ScriptEvaluateAsync(
                RELEASE_LOCK_SCRIPT,
                new RedisKey[] { lockKey },
                new RedisValue[] { token });
        }
        catch (RedisException)
        {
            RecordFailure();
        }
    }

    private string PhysicalKey(string key)
    {
        return _instanceName + key;
    }

    private bool IsBreakerOpen => Interlocked.Read(ref _openUntilTicks) > DateTime.UtcNow.Ticks;

    private void RecordSuccess()
    {
        Interlocked.Exchange(ref _failures, 0);
    }

    private void RecordFailure()
    {
        if (Interlocked.Increment(ref _failures) >= _failureThreshold)
        {
            Interlocked.Exchange(ref _openUntilTicks, DateTime.UtcNow.Add(_breakDuration).Ticks);
        }
    }

    private static byte[] Serialize<T>(T value)
    {
        return JsonSerializer.SerializeToUtf8Bytes(value);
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
