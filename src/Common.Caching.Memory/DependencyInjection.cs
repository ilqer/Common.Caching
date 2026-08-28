using Common.Caching.Abstractions;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Options;

namespace Common.Caching.Memory;

public static class DependencyInjection
{
    public static IServiceCollection AddCommonMemoryCaching(
        this IServiceCollection services,
        Action<MemoryOptions>? configureOptions = null)
    {
        var options = new MemoryOptions();
        configureOptions?.Invoke(options);
        ValidateOptions(options);

        services.Configure<MemoryOptions>(o =>
        {
            o.DefaultExpiration = options.DefaultExpiration;
            o.MaxEntries = options.MaxEntries;
        });

        services.AddMemoryCache(memoryCacheOptions => memoryCacheOptions.SizeLimit = options.MaxEntries);
        services.AddSingleton<IOptions<CacheOptions>>(serviceProvider =>
            Options.Create<CacheOptions>(serviceProvider.GetRequiredService<IOptions<MemoryOptions>>().Value));

        services.AddSingleton<ICacheService, MemoryCacheService>();
        return services;
    }

    private static void ValidateOptions(MemoryOptions options)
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
