using Common.Caching.Abstractions;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Options;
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

        return AddRedisCache(services, options, null);
    }

    public static IServiceCollection AddCommonRedisCaching(
        this IServiceCollection services,
        Action<RedisOptions>? configureOptions = null)
    {
        var options = new RedisOptions();
        configureOptions?.Invoke(options);

        return AddRedisCache(services, options, null);
    }

    public static IServiceCollection AddCommonRedisCaching(
        this IServiceCollection services,
        string connectionString,
        Action<RedisOptions>? configureOptions = null)
    {
        ValidateConnectionString(connectionString);

        var options = new RedisOptions();
        configureOptions?.Invoke(options);

        return AddRedisCache(services, options, ConfigurationOptions.Parse(connectionString));
    }

    private static IServiceCollection AddRedisCache(
        IServiceCollection services,
        RedisOptions options,
        ConfigurationOptions? parsedConfiguration)
    {
        if (parsedConfiguration is null)
        {
            ApplyHostDefault(options);
        }

        ValidateRedisOptions(options);

        var configuration = parsedConfiguration ?? BuildConfigurationOptions(options);

        services.Configure<RedisOptions>(o =>
        {
            o.DefaultExpiration = options.DefaultExpiration;
            o.FailureThreshold = options.FailureThreshold;
            o.BreakDuration = options.BreakDuration;
            o.MaxValueSizeBytes = options.MaxValueSizeBytes;
            o.InstanceName = options.InstanceName;
            o.LockTimeout = options.LockTimeout;
            o.LockRetryDelay = options.LockRetryDelay;
            o.LockRetryCount = options.LockRetryCount;
        });

        var multiplexer = new Lazy<IConnectionMultiplexer>(() => ConnectionMultiplexer.Connect(configuration));

        services.AddSingleton(_ => multiplexer.Value);

        services.AddStackExchangeRedisCache(redisOptions =>
        {
            redisOptions.ConfigurationOptions = configuration;
            redisOptions.InstanceName = options.InstanceName;
            redisOptions.ConnectionMultiplexerFactory = () => Task.FromResult(multiplexer.Value);
        });

        services.AddSingleton<IOptions<CacheOptions>>(serviceProvider =>
            Options.Create<CacheOptions>(serviceProvider.GetRequiredService<IOptions<RedisOptions>>().Value));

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

        if (options.MaxValueSizeBytes is <= 0)
        {
            throw new ArgumentOutOfRangeException(
                nameof(RedisOptions.MaxValueSizeBytes), options.MaxValueSizeBytes, "Max value size must be greater than zero.");
        }

        if (options.LockRetryCount <= 0)
        {
            throw new ArgumentOutOfRangeException(
                nameof(RedisOptions.LockRetryCount), options.LockRetryCount, "Lock retry count must be greater than zero.");
        }

        if (options.LockTimeout <= TimeSpan.Zero)
        {
            throw new ArgumentOutOfRangeException(
                nameof(RedisOptions.LockTimeout), options.LockTimeout, "Lock timeout must be greater than zero.");
        }

        if (options.FailureThreshold <= 0)
        {
            throw new ArgumentOutOfRangeException(
                nameof(RedisOptions.FailureThreshold), options.FailureThreshold, "Failure threshold must be greater than zero.");
        }

        if (options.BreakDuration <= TimeSpan.Zero)
        {
            throw new ArgumentOutOfRangeException(
                nameof(RedisOptions.BreakDuration), options.BreakDuration, "Break duration must be greater than zero.");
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
