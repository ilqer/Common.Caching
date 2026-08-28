using Common.Caching.Redis;
using Microsoft.Extensions.Caching.Distributed;
using Microsoft.Extensions.Caching.Memory;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Options;

namespace Common.Caching.UnitTests;

public class RedisValueSizeTests
{
    private sealed record Product(int Id, string Name);

    private static RedisCacheService CreateSut(long? maxValueSizeBytes) =>
        new(new MemoryDistributedCache(Options.Create(new MemoryDistributedCacheOptions())),
            Options.Create(new RedisOptions { MaxValueSizeBytes = maxValueSizeBytes }));

    [Fact]
    public async Task SetAsync_WhenValueIsUnderTheLimit_CachesIt()
    {
        var sut = CreateSut(1024);

        await sut.SetAsync("product:1", new Product(1, "Keyboard"));

        Assert.NotNull(await sut.GetAsync<Product>("product:1"));
    }

    [Fact]
    public async Task SetAsync_WhenValueExceedsTheLimit_SkipsTheWrite()
    {
        var sut = CreateSut(16);

        await sut.SetAsync("product:1", new Product(1, new string('x', 500)));

        Assert.Null(await sut.GetAsync<Product>("product:1"));
    }

    [Fact]
    public async Task GetOrCreateAsync_WhenValueExceedsTheLimit_StillReturnsTheValue()
    {
        var sut = CreateSut(16);

        var value = await sut.GetOrCreateAsync(
            "product:1",
            _ => Task.FromResult(new Product(1, new string('x', 500))));

        Assert.Equal(500, value.Name.Length);
        Assert.Null(await sut.GetAsync<Product>("product:1"));
    }

    [Fact]
    public async Task SetAsync_WhenNoLimitIsConfigured_CachesLargeValues()
    {
        var sut = CreateSut(null);

        await sut.SetAsync("product:1", new Product(1, new string('x', 5000)));

        Assert.NotNull(await sut.GetAsync<Product>("product:1"));
    }

    [Fact]
    public void AddCommonRedisCaching_WhenMaxValueSizeIsNotPositive_ThrowsArgumentOutOfRangeException()
    {
        var services = new ServiceCollection();

        Assert.Throws<ArgumentOutOfRangeException>(
            () => services.AddCommonRedisCaching(options => options.MaxValueSizeBytes = 0));
    }
}
