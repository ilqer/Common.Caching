using Common.Caching.Abstractions;
using Microsoft.Extensions.DependencyInjection;

namespace Common.Caching.Memory;

public static class DependencyInjection
{
    public static IServiceCollection AddCommonMemoryCaching(
        this IServiceCollection services,
        Action<CacheOptions>? configureOptions = null)
    {
        var options = new CacheOptions();
        configureOptions?.Invoke(options);
        ValidateOptions(options);

        services.Configure<CacheOptions>(o =>
        {
            o.DefaultExpiration = options.DefaultExpiration;
            o.MaxEntries = options.MaxEntries;
        });

        services.AddMemoryCache(memoryCacheOptions => memoryCacheOptions.SizeLimit = options.MaxEntries);
        services.AddSingleton<ICacheService, MemoryCacheService>();
        return services;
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

        if (options.MaxEntries is <= 0)
        {
            throw new ArgumentOutOfRangeException(
                nameof(options.MaxEntries),
                options.MaxEntries,
                "Max entries must be greater than zero.");
        }
    }
}
