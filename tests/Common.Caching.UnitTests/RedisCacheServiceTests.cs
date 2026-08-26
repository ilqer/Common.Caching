using Common.Caching.Abstractions;
using Common.Caching.Redis;
using Microsoft.Extensions.Caching.Distributed;
using Microsoft.Extensions.Caching.Memory;
using Microsoft.Extensions.Options;

namespace Common.Caching.UnitTests;

public class RedisCacheServiceTests
{
    private sealed record Flight(long Id, string Number, string Origin);

    private static RedisCacheService CreateSut(TimeSpan? defaultExpiration = null)
    {
        var options = Options.Create(new CacheOptions
        {
            DefaultExpiration = defaultExpiration ?? TimeSpan.FromMinutes(5)
        });

        var distributedCache = new MemoryDistributedCache(
            Options.Create(new MemoryDistributedCacheOptions()));

        return new RedisCacheService(distributedCache, options);
    }

    [Fact]
    public async Task GetAsync_WhenKeyExists_ReturnsCachedValue()
    {
        var sut = CreateSut();
        await sut.SetAsync("product:1", "Keyboard", TimeSpan.FromMinutes(5));

        var result = await sut.GetAsync<string>("product:1");

        Assert.Equal("Keyboard", result);
    }

    [Fact]
    public async Task GetAsync_WhenKeyDoesNotExist_ReturnsNull()
    {
        var sut = CreateSut();

        var result = await sut.GetAsync<string>("product:missing");

        Assert.Null(result);
    }

    [Fact]
    public async Task GetAsync_WhenValueIsAComplexObject_RoundTripsEveryProperty()
    {
        var sut = CreateSut();
        var flight = new Flight(1, "TK1000", "Istanbul");
        await sut.SetAsync("flight:1", flight);

        var result = await sut.GetAsync<Flight>("flight:1");

        Assert.Equal(flight, result);
    }

    [Fact]
    public async Task GetAsync_WhenCalledTwice_ReturnsSeparateInstances()
    {
        var sut = CreateSut();
        await sut.SetAsync("flight:1", new Flight(1, "TK1000", "Istanbul"));

        var first = await sut.GetAsync<Flight>("flight:1");
        var second = await sut.GetAsync<Flight>("flight:1");

        Assert.Equal(first, second);
        Assert.NotSame(first, second);
    }

    [Fact]
    public async Task SetAsync_WhenCalledTwiceWithSameKey_ReturnsLatestValue()
    {
        var sut = CreateSut();
        await sut.SetAsync("product:1", "Keyboard", TimeSpan.FromMinutes(5));

        await sut.SetAsync("product:1", "Mouse", TimeSpan.FromMinutes(5));
        var result = await sut.GetAsync<string>("product:1");

        Assert.Equal("Mouse", result);
    }

    [Fact]
    public async Task SetAsync_WhenExpirationElapses_RemovesValue()
    {
        var sut = CreateSut();

        await sut.SetAsync("product:1", "Keyboard", TimeSpan.FromMilliseconds(50));
        await Task.Delay(TimeSpan.FromMilliseconds(250));

        Assert.Null(await sut.GetAsync<string>("product:1"));
    }

    [Fact]
    public async Task SetAsync_WhenExpirationIsNotProvided_UsesDefaultExpiration()
    {
        var sut = CreateSut(TimeSpan.FromMilliseconds(50));

        await sut.SetAsync("product:1", "Keyboard");

        Assert.Equal("Keyboard", await sut.GetAsync<string>("product:1"));

        await Task.Delay(TimeSpan.FromMilliseconds(250));

        Assert.Null(await sut.GetAsync<string>("product:1"));
    }

    [Fact]
    public async Task RemoveAsync_WhenKeyExists_RemovesValue()
    {
        var sut = CreateSut();
        await sut.SetAsync("product:1", "Keyboard", TimeSpan.FromMinutes(5));

        await sut.RemoveAsync("product:1");

        Assert.Null(await sut.GetAsync<string>("product:1"));
    }

    [Fact]
    public async Task ExistsAsync_WhenKeyExists_ReturnsTrue()
    {
        var sut = CreateSut();
        await sut.SetAsync("product:1", "Keyboard", TimeSpan.FromMinutes(5));

        Assert.True(await sut.ExistsAsync("product:1"));
    }

    [Fact]
    public async Task ExistsAsync_WhenKeyDoesNotExist_ReturnsFalse()
    {
        var sut = CreateSut();

        Assert.False(await sut.ExistsAsync("product:missing"));
    }

    [Fact]
    public async Task GetOrCreateAsync_WhenKeyIsMissing_InvokesFactoryAndCachesResult()
    {
        var sut = CreateSut();
        var calls = 0;

        Task<string> Factory(CancellationToken _)
        {
            calls++;
            return Task.FromResult("Keyboard");
        }

        var first = await sut.GetOrCreateAsync("product:1", Factory);
        var second = await sut.GetOrCreateAsync("product:1", Factory);

        Assert.Equal("Keyboard", first);
        Assert.Equal("Keyboard", second);
        Assert.Equal(1, calls);
    }

    [Fact]
    public async Task GetOrCreateAsync_WhenFactoryThrows_DoesNotCacheAnything()
    {
        var sut = CreateSut();

        await Assert.ThrowsAsync<InvalidOperationException>(() =>
            sut.GetOrCreateAsync<string>("product:1", _ => throw new InvalidOperationException()));

        Assert.False(await sut.ExistsAsync("product:1"));
    }

    [Theory]
    [InlineData("")]
    [InlineData(" ")]
    public async Task GetAsync_WhenKeyIsBlank_ThrowsArgumentException(string key)
    {
        var sut = CreateSut();

        await Assert.ThrowsAsync<ArgumentException>(() => sut.GetAsync<string>(key));
    }

    [Fact]
    public async Task SetAsync_WhenExpirationIsNotPositive_ThrowsArgumentOutOfRangeException()
    {
        var sut = CreateSut();

        await Assert.ThrowsAsync<ArgumentOutOfRangeException>(() =>
            sut.SetAsync("product:1", "Keyboard", TimeSpan.Zero));
    }
}
