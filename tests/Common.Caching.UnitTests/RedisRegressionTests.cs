using Common.Caching.Abstractions;
using Common.Caching.Memory;
using Common.Caching.Redis;
using Microsoft.Extensions.Caching.Distributed;
using Microsoft.Extensions.Caching.Memory;
using Microsoft.Extensions.Caching.StackExchangeRedis;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Options;

namespace Common.Caching.UnitTests;

public class RedisRegressionTests
{
    private sealed record Product(int Id, string Name);

    private static RedisCacheService CreateRedis() =>
        new(new MemoryDistributedCache(Options.Create(new MemoryDistributedCacheOptions())),
            Options.Create(new RedisOptions()));

    private static MemoryCacheService CreateMemory() =>
        new(new MemoryCache(new MemoryCacheOptions()), Options.Create(new MemoryOptions()));

    [Fact]
    public async Task GetOrCreateAsync_WhenValueTypeIsNotCached_InvokesFactory()
    {
        var calls = 0;

        var value = await CreateRedis().GetOrCreateAsync("stock:1", _ =>
        {
            calls++;
            return Task.FromResult(42);
        });

        Assert.Equal(42, value);
        Assert.Equal(1, calls);
    }

    [Fact]
    public async Task GetOrCreateAsync_WhenBoolIsNotCached_InvokesFactory()
    {
        var value = await CreateRedis().GetOrCreateAsync("flag:1", _ => Task.FromResult(true));

        Assert.True(value);
    }

    [Fact]
    public async Task GetOrCreateAsync_WhenValueTypeIsCached_DoesNotInvokeFactoryAgain()
    {
        var sut = CreateRedis();
        var calls = 0;

        await sut.GetOrCreateAsync("stock:1", _ => { calls++; return Task.FromResult(0); });
        var second = await sut.GetOrCreateAsync("stock:1", _ => { calls++; return Task.FromResult(99); });

        Assert.Equal(0, second);
        Assert.Equal(1, calls);
    }

    [Fact]
    public async Task GetOrCreateAsync_WhenFactoryReturnsNull_DoesNotCacheIt()
    {
        var sut = CreateRedis();

        await sut.GetOrCreateAsync<Product?>("product:999", _ => Task.FromResult<Product?>(null));

        Assert.False(await sut.ExistsAsync("product:999"));
    }

    [Fact]
    public async Task GetOrCreateAsync_WhenFactoryReturnsNullOnMemory_DoesNotCacheIt()
    {
        var sut = CreateMemory();

        await sut.GetOrCreateAsync<Product?>("product:999", _ => Task.FromResult<Product?>(null));

        Assert.False(await sut.ExistsAsync("product:999"));
    }

    [Fact]
    public void AddCommonRedisCaching_WithConnectionString_AppliesEveryConfiguredOption()
    {
        var services = new ServiceCollection();

        services.AddCommonRedisCaching("localhost:6379", options =>
        {
            options.FailureThreshold = 2;
            options.MaxValueSizeBytes = 1024;
            options.InstanceName = "app:";
            options.LockRetryCount = 7;
        });

        var options = services.BuildServiceProvider().GetRequiredService<IOptions<RedisOptions>>().Value;

        Assert.Equal(2, options.FailureThreshold);
        Assert.Equal(1024, options.MaxValueSizeBytes);
        Assert.Equal("app:", options.InstanceName);
        Assert.Equal(7, options.LockRetryCount);
    }

    [Fact]
    public void AddCommonRedisCaching_WithConnectionString_RegistersConnectionMultiplexer()
    {
        var services = new ServiceCollection();

        services.AddCommonRedisCaching("localhost:6379,abortConnect=false");

        Assert.Contains(services, descriptor => descriptor.ServiceType == typeof(StackExchange.Redis.IConnectionMultiplexer));
    }

    [Fact]
    public void AddCommonRedisCaching_WithConnectionString_ParsesItIntoConfigurationOptions()
    {
        var services = new ServiceCollection();

        services.AddCommonRedisCaching("localhost:6379,connectTimeout=1234,abortConnect=false");

        var redisCacheOptions = services.BuildServiceProvider().GetRequiredService<IOptions<RedisCacheOptions>>().Value;

        Assert.Equal(1234, redisCacheOptions.ConfigurationOptions!.ConnectTimeout);
    }

    [Fact]
    public void AddCommonRedisCaching_WithConnectionString_ExposesSharedCacheOptions()
    {
        var services = new ServiceCollection();

        services.AddCommonRedisCaching("localhost:6379", options => options.DefaultExpiration = TimeSpan.FromSeconds(30));

        var shared = services.BuildServiceProvider().GetRequiredService<IOptions<CacheOptions>>().Value;

        Assert.Equal(TimeSpan.FromSeconds(30), shared.DefaultExpiration);
    }
}
