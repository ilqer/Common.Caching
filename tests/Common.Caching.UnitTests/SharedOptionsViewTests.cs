using Common.Caching.Abstractions;
using Common.Caching.Memory;
using Common.Caching.Redis;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Options;

namespace Common.Caching.UnitTests;

public class SharedOptionsViewTests
{
    [Fact]
    public void AddCommonMemoryCaching_WhenResolvedAsCacheOptions_ReturnsTheConfiguredValue()
    {
        var services = new ServiceCollection();

        services.AddCommonMemoryCaching(options => options.DefaultExpiration = TimeSpan.FromSeconds(30));
        var provider = services.BuildServiceProvider();

        Assert.Equal(
            TimeSpan.FromSeconds(30),
            provider.GetRequiredService<IOptions<CacheOptions>>().Value.DefaultExpiration);
    }

    [Fact]
    public void AddCommonRedisCaching_WhenResolvedAsCacheOptions_ReturnsTheConfiguredValue()
    {
        var services = new ServiceCollection();

        services.AddCommonRedisCaching(options => options.DefaultExpiration = TimeSpan.FromSeconds(30));
        var provider = services.BuildServiceProvider();

        Assert.Equal(
            TimeSpan.FromSeconds(30),
            provider.GetRequiredService<IOptions<CacheOptions>>().Value.DefaultExpiration);
    }

    [Fact]
    public void AddCommonMemoryCaching_WhenResolvedAsCacheOptions_ReturnsTheSameInstanceAsMemoryOptions()
    {
        var services = new ServiceCollection();

        services.AddCommonMemoryCaching(options => options.MaxEntries = 128);
        var provider = services.BuildServiceProvider();

        Assert.Same(
            provider.GetRequiredService<IOptions<MemoryOptions>>().Value,
            provider.GetRequiredService<IOptions<CacheOptions>>().Value);
    }

    [Fact]
    public void AddCommonRedisCaching_WhenResolvedAsCacheOptions_ReturnsTheSameInstanceAsRedisOptions()
    {
        var services = new ServiceCollection();

        services.AddCommonRedisCaching(options => options.ConnectTimeout = 1234);
        var provider = services.BuildServiceProvider();

        Assert.Same(
            provider.GetRequiredService<IOptions<RedisOptions>>().Value,
            provider.GetRequiredService<IOptions<CacheOptions>>().Value);
    }
}
