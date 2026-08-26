using Common.Caching.Abstractions;
using Microsoft.Extensions.DependencyInjection;

namespace Common.Caching.Redis;

public static class DependencyInjection
{
    public static IServiceCollection AddCommonRedisCaching(
        this IServiceCollection services,
        string connectionString,
        Action<CacheOptions>? configureOptions = null)
    {
        ValidateConnectionString(connectionString);

        var options = new CacheOptions();
        configureOptions?.Invoke(options);
        ValidateOptions(options);

        services.Configure<CacheOptions>(o =>
        {
            o.DefaultExpiration = options.DefaultExpiration;
            o.MaxEntries = options.MaxEntries;
        });

        services.AddStackExchangeRedisCache(redisOptions => redisOptions.Configuration = connectionString);
        services.AddSingleton<ICacheService, RedisCacheService>();
        return services;
    }

    private static void ValidateConnectionString(string connectionString)
    {
        if (string.IsNullOrWhiteSpace(connectionString))
        {
            throw new ArgumentException("Redis connection string cannot be null or whitespace.", nameof(connectionString));
        }
    }

    private static void ValidateOptions(CacheOptions options)
    {
        if (options.DefaultExpiration <= TimeSpan.Zero)
        {
            throw new ArgumentOutOfRangeException(
                nameof(options.DefaultExpiration),
                options.DefaultExpiration,
                "Default expiration must be greater than zero.");
        }

        if (options.MaxEntries is not null)
        {
            throw new ArgumentOutOfRangeException(
                nameof(options.MaxEntries),
                options.MaxEntries,
                "Max entries is an in-memory concern. Bound a Redis cache with the maxmemory setting on the Redis server instead.");
        }
    }
}
