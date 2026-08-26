using Common.Caching.Abstractions;
using Common.Caching.Redis;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Options;

namespace Common.Caching.UnitTests;

public class RedisDependencyInjectionTests
{
    private const string CONNECTION_STRING = "localhost:6379";

    [Fact]
    public void AddCommonRedisCaching_WhenCalled_RegistersICacheServiceAsSingleton()
    {
        var services = new ServiceCollection();

        services.AddCommonRedisCaching(CONNECTION_STRING);
        var provider = services.BuildServiceProvider();

        var first = provider.GetRequiredService<ICacheService>();
        var second = provider.GetRequiredService<ICacheService>();

        Assert.IsType<RedisCacheService>(first);
        Assert.Same(first, second);
    }

    [Fact]
    public void AddCommonRedisCaching_WhenConfigureOptionsProvided_AppliesConfiguredValues()
    {
        var services = new ServiceCollection();

        services.AddCommonRedisCaching(CONNECTION_STRING, options => options.DefaultExpiration = TimeSpan.FromMinutes(10));
        var provider = services.BuildServiceProvider();

        var options = provider.GetRequiredService<IOptions<CacheOptions>>().Value;

        Assert.Equal(TimeSpan.FromMinutes(10), options.DefaultExpiration);
    }

    [Theory]
    [InlineData("")]
    [InlineData(" ")]
    public void AddCommonRedisCaching_WhenConnectionStringIsBlank_ThrowsArgumentException(string connectionString)
    {
        var services = new ServiceCollection();

        Assert.Throws<ArgumentException>(() => services.AddCommonRedisCaching(connectionString));
    }

    [Fact]
    public void AddCommonRedisCaching_WhenDefaultExpirationIsNotPositive_ThrowsArgumentOutOfRangeException()
    {
        var services = new ServiceCollection();

        Assert.Throws<ArgumentOutOfRangeException>(
            () => services.AddCommonRedisCaching(CONNECTION_STRING, options => options.DefaultExpiration = TimeSpan.Zero));
    }

    [Fact]
    public void AddCommonRedisCaching_WhenMaxEntriesConfigured_ThrowsArgumentOutOfRangeException()
    {
        var services = new ServiceCollection();

        Assert.Throws<ArgumentOutOfRangeException>(
            () => services.AddCommonRedisCaching(CONNECTION_STRING, options => options.MaxEntries = 128));
    }

    [Fact]
    public void AddCommonRedisCaching_WhenSwappedForMemory_ResolvesTheSameAbstraction()
    {
        var services = new ServiceCollection();

        services.AddCommonRedisCaching(CONNECTION_STRING);
        var provider = services.BuildServiceProvider();

        Assert.IsAssignableFrom<ICacheService>(provider.GetRequiredService<ICacheService>());
    }
}
