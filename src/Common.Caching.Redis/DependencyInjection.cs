using Common.Caching.Abstractions;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using StackExchange.Redis;

namespace Common.Caching.Redis;

public static class DependencyInjection
{
    public static IServiceCollection AddCommonRedisCaching(
        this IServiceCollection services,
        IConfiguration section,
        Action<RedisOptions>? configureOptions = null)
    {
        if (section is null)
        {
            throw new ArgumentNullException(nameof(section));
        }

        var options = section.Get<RedisOptions>() ?? new RedisOptions();
        configureOptions?.Invoke(options);

        return AddRedisCache(services, options);
    }

    public static IServiceCollection AddCommonRedisCaching(
        this IServiceCollection services,
        Action<RedisOptions>? configureOptions = null)
    {
        var options = new RedisOptions();
        configureOptions?.Invoke(options);

        return AddRedisCache(services, options);
    }

    public static IServiceCollection AddCommonRedisCaching(
        this IServiceCollection services,
        string connectionString,
        Action<CacheOptions>? configureOptions = null)
    {
        ValidateConnectionString(connectionString);

        var options = new CacheOptions();
        configureOptions?.Invoke(options);
        ValidateCacheOptions(options);

        services.Configure<CacheOptions>(o =>
        {
            o.DefaultExpiration = options.DefaultExpiration;
            o.MaxEntries = options.MaxEntries;
        });

        services.AddStackExchangeRedisCache(redisOptions => redisOptions.Configuration = connectionString);
        services.AddSingleton<ICacheService, RedisCacheService>();
        return services;
    }

    private static IServiceCollection AddRedisCache(IServiceCollection services, RedisOptions options)
    {
        ApplyHostDefault(options);
        ValidateRedisOptions(options);

        var configuration = BuildConfigurationOptions(options);

        services.Configure<CacheOptions>(o => o.DefaultExpiration = options.DefaultExpiration);

        services.AddStackExchangeRedisCache(redisOptions =>
        {
            redisOptions.ConfigurationOptions = configuration;
            redisOptions.InstanceName = options.InstanceName;
        });

        services.AddSingleton<ICacheService, RedisCacheService>();
        return services;
    }

    private static void ApplyHostDefault(RedisOptions options)
    {
        if (options.Hosts.Count == 0)
        {
            options.Hosts.Add(new RedisHost());
        }
    }

    private static ConfigurationOptions BuildConfigurationOptions(RedisOptions options)
    {
        var configuration = new ConfigurationOptions
        {
            AllowAdmin = options.AllowAdmin,
            Ssl = options.Ssl,
            KeepAlive = options.KeepAlive,
            AbortOnConnectFail = options.AbortOnConnectFail,
            ConnectTimeout = options.ConnectTimeout,
            ConnectRetry = options.ConnectRetry,
            SyncTimeout = options.SyncTimeout,
            AsyncTimeout = options.AsyncTimeout,
            DefaultDatabase = options.Database
        };

        if (options.Password.Length > 0)
        {
            configuration.Password = options.Password;
        }

        foreach (var host in options.Hosts)
        {
            configuration.EndPoints.Add(host.Host, ParsePort(host));
        }

        return configuration;
    }

    private static int ParsePort(RedisHost host)
    {
        if (!int.TryParse(host.Port, out var port) || port is < 1 or > 65535)
        {
            throw new ArgumentOutOfRangeException(
                nameof(RedisOptions.Hosts),
                host.Port,
                $"Redis port for host '{host.Host}' must be a number between 1 and 65535.");
        }

        return port;
    }

    private static void ValidateConnectionString(string connectionString)
    {
        if (string.IsNullOrWhiteSpace(connectionString))
        {
            throw new ArgumentException("Redis connection string cannot be null or whitespace.", nameof(connectionString));
        }
    }

    private static void ValidateCacheOptions(CacheOptions options)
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

    private static void ValidateRedisOptions(RedisOptions options)
    {
        if (options.DefaultExpiration <= TimeSpan.Zero)
        {
            throw new ArgumentOutOfRangeException(
                nameof(RedisOptions.DefaultExpiration),
                options.DefaultExpiration,
                "Default expiration must be greater than zero.");
        }

        foreach (var host in options.Hosts)
        {
            if (string.IsNullOrWhiteSpace(host.Host))
            {
                throw new ArgumentException("Redis host cannot be null or whitespace.", nameof(RedisOptions.Hosts));
            }
        }

        ValidatePositive(options.ConnectTimeout, nameof(RedisOptions.ConnectTimeout));
        ValidatePositive(options.SyncTimeout, nameof(RedisOptions.SyncTimeout));
        ValidatePositive(options.AsyncTimeout, nameof(RedisOptions.AsyncTimeout));

        if (options.ConnectRetry < 0)
        {
            throw new ArgumentOutOfRangeException(
                nameof(RedisOptions.ConnectRetry), options.ConnectRetry, "Connect retry cannot be negative.");
        }

        if (options.Database < 0)
        {
            throw new ArgumentOutOfRangeException(
                nameof(RedisOptions.Database), options.Database, "Database cannot be negative.");
        }
    }

    private static void ValidatePositive(int value, string name)
    {
        if (value <= 0)
        {
            throw new ArgumentOutOfRangeException(name, value, $"{name} must be greater than zero.");
        }
    }
}
