using Common.Caching.Abstractions;
using Common.Caching.Memory;
using Microsoft.Extensions.Caching.Memory;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Options;

namespace Common.Caching.UnitTests;

public class DependencyInjectionTests
{
    [Fact]
    public void AddCommonMemoryCaching_WhenCalled_RegistersICacheServiceAsSingleton()
    {
        var services = new ServiceCollection();

        services.AddCommonMemoryCaching();
        var provider = services.BuildServiceProvider();

        var first = provider.GetRequiredService<ICacheService>();
        var second = provider.GetRequiredService<ICacheService>();

        Assert.IsType<MemoryCacheService>(first);
        Assert.Same(first, second);
    }

    [Fact]
    public void AddCommonMemoryCaching_WhenConfigureOptionsProvided_AppliesConfiguredValues()
    {
        var services = new ServiceCollection();

        services.AddCommonMemoryCaching(options => options.DefaultExpiration = TimeSpan.FromMinutes(10));
        var provider = services.BuildServiceProvider();

        var options = provider.GetRequiredService<IOptions<MemoryOptions>>().Value;

        Assert.Equal(TimeSpan.FromMinutes(10), options.DefaultExpiration);
    }

    [Fact]
    public async Task AddCommonMemoryCaching_WhenDefaultExpirationConfigured_CacheServiceAppliesIt()
    {
        var services = new ServiceCollection();

        services.AddCommonMemoryCaching(options => options.DefaultExpiration = TimeSpan.FromMilliseconds(50));
        var provider = services.BuildServiceProvider();
        var cacheService = provider.GetRequiredService<ICacheService>();

        await cacheService.SetAsync("product:1", "Keyboard");

        Assert.Equal("Keyboard", await cacheService.GetAsync<string>("product:1"));

        await Task.Delay(TimeSpan.FromMilliseconds(250));

        Assert.Null(await cacheService.GetAsync<string>("product:1"));
    }

    [Fact]
    public void AddCommonMemoryCaching_WhenDefaultExpirationIsNotPositive_ThrowsArgumentOutOfRangeException()
    {
        var services = new ServiceCollection();

        Assert.Throws<ArgumentOutOfRangeException>(
            () => services.AddCommonMemoryCaching(options => options.DefaultExpiration = TimeSpan.Zero));
    }

    [Fact]
    public void AddCommonMemoryCaching_WhenMaxEntriesIsNotPositive_ThrowsArgumentOutOfRangeException()
    {
        var services = new ServiceCollection();

        Assert.Throws<ArgumentOutOfRangeException>(
            () => services.AddCommonMemoryCaching(options => options.MaxEntries = 0));
    }

    [Fact]
    public void AddCommonMemoryCaching_WhenMaxEntriesConfigured_AppliesItToMemoryCache()
    {
        var services = new ServiceCollection();

        services.AddCommonMemoryCaching(options => options.MaxEntries = 128);
        var provider = services.BuildServiceProvider();

        var memoryCacheOptions = provider.GetRequiredService<IOptions<MemoryCacheOptions>>().Value;

        Assert.Equal(128, memoryCacheOptions.SizeLimit);
    }

    [Fact]
    public void AddCommonMemoryCaching_WhenMaxEntriesNotConfigured_LeavesCacheUnbounded()
    {
        var services = new ServiceCollection();

        services.AddCommonMemoryCaching();
        var provider = services.BuildServiceProvider();

        var memoryCacheOptions = provider.GetRequiredService<IOptions<MemoryCacheOptions>>().Value;

        Assert.Null(memoryCacheOptions.SizeLimit);
    }
}
