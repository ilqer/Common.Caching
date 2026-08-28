using Common.Caching.Abstractions;
using Common.Caching.Memory;
using Microsoft.Extensions.Caching.Memory;
using Microsoft.Extensions.Options;

namespace Common.Caching.UnitTests;

public class MemoryCacheServiceTests
{
    private static MemoryCacheService CreateSut(TimeSpan? defaultExpiration = null)
    {
        var options = Options.Create(new MemoryOptions
        {
            DefaultExpiration = defaultExpiration ?? TimeSpan.FromMinutes(5)
        });

        return new MemoryCacheService(new MemoryCache(new MemoryCacheOptions()), options);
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
    public async Task SetAsync_WhenCalledTwiceWithSameKey_ReturnsLatestValue()
    {
        var sut = CreateSut();
        await sut.SetAsync("product:1", "Keyboard", TimeSpan.FromMinutes(5));

        await sut.SetAsync("product:1", "Mouse", TimeSpan.FromMinutes(5));
        var result = await sut.GetAsync<string>("product:1");

        Assert.Equal("Mouse", result);
    }

    [Fact]
    public async Task RemoveAsync_WhenKeyExists_RemovesValue()
    {
        var sut = CreateSut();
        await sut.SetAsync("product:1", "Keyboard", TimeSpan.FromMinutes(5));

        await sut.RemoveAsync("product:1");
        var result = await sut.GetAsync<string>("product:1");

        Assert.Null(result);
    }

    [Fact]
    public async Task ExistsAsync_WhenKeyExists_ReturnsTrue()
    {
        var sut = CreateSut();
        await sut.SetAsync("product:1", "Keyboard", TimeSpan.FromMinutes(5));

        var result = await sut.ExistsAsync("product:1");

        Assert.True(result);
    }

    [Fact]
    public async Task ExistsAsync_WhenKeyDoesNotExist_ReturnsFalse()
    {
        var sut = CreateSut();

        var result = await sut.ExistsAsync("product:missing");

        Assert.False(result);
    }

    [Fact]
    public async Task GetAsync_AfterExpiration_ReturnsNull()
    {
        var sut = CreateSut();
        await sut.SetAsync("product:1", "Keyboard", TimeSpan.FromMilliseconds(10));

        await Task.Delay(TimeSpan.FromMilliseconds(100));
        var result = await sut.GetAsync<string>("product:1");

        Assert.Null(result);
    }

    [Fact]
    public async Task GetOrCreateAsync_WhenCacheMiss_InvokesFactoryAndCachesResult()
    {
        var sut = CreateSut();
        var factoryCallCount = 0;

        var result = await sut.GetOrCreateAsync(
            "product:1",
            _ =>
            {
                factoryCallCount++;
                return Task.FromResult("Keyboard");
            },
            TimeSpan.FromMinutes(5));

        Assert.Equal("Keyboard", result);
        Assert.Equal(1, factoryCallCount);
        Assert.Equal("Keyboard", await sut.GetAsync<string>("product:1"));
    }

    [Fact]
    public async Task GetOrCreateAsync_WhenCacheHit_DoesNotInvokeFactory()
    {
        var sut = CreateSut();
        await sut.SetAsync("product:1", "Keyboard", TimeSpan.FromMinutes(5));
        var factoryCallCount = 0;

        var result = await sut.GetOrCreateAsync(
            "product:1",
            _ =>
            {
                factoryCallCount++;
                return Task.FromResult("Mouse");
            },
            TimeSpan.FromMinutes(5));

        Assert.Equal("Keyboard", result);
        Assert.Equal(0, factoryCallCount);
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("   ")]
    public async Task SetAsync_WhenKeyIsNullOrWhitespace_ThrowsArgumentException(string? key)
    {
        var sut = CreateSut();

        await Assert.ThrowsAsync<ArgumentException>(
            () => sut.SetAsync(key!, "Keyboard", TimeSpan.FromMinutes(5)));
    }

    [Theory]
    [MemberData(nameof(NonPositiveExpirations))]
    public async Task SetAsync_WhenExpirationIsNotPositive_ThrowsArgumentOutOfRangeException(TimeSpan expiration)
    {
        var sut = CreateSut();

        await Assert.ThrowsAsync<ArgumentOutOfRangeException>(
            () => sut.SetAsync("product:1", "Keyboard", expiration));
    }

    [Fact]
    public async Task SetAsync_WhenExpirationIsNotProvided_UsesConfiguredDefaultExpiration()
    {
        var sut = CreateSut(TimeSpan.FromMilliseconds(50));
        await sut.SetAsync("product:1", "Keyboard");

        Assert.Equal("Keyboard", await sut.GetAsync<string>("product:1"));

        await Task.Delay(TimeSpan.FromMilliseconds(250));

        Assert.Null(await sut.GetAsync<string>("product:1"));
    }

    [Fact]
    public async Task GetOrCreateAsync_WhenExpirationIsNotProvided_UsesConfiguredDefaultExpiration()
    {
        var sut = CreateSut(TimeSpan.FromMilliseconds(50));

        var result = await sut.GetOrCreateAsync("product:1", _ => Task.FromResult("Keyboard"));

        Assert.Equal("Keyboard", result);
        Assert.Equal("Keyboard", await sut.GetAsync<string>("product:1"));

        await Task.Delay(TimeSpan.FromMilliseconds(250));

        Assert.Null(await sut.GetAsync<string>("product:1"));
    }

    [Fact]
    public async Task SetAsync_WhenExpirationIsNotProvided_KeepsValueBeforeDefaultExpirationElapses()
    {
        var sut = CreateSut(TimeSpan.FromMinutes(5));

        await sut.SetAsync("product:1", "Keyboard");
        await Task.Delay(TimeSpan.FromMilliseconds(100));

        Assert.Equal("Keyboard", await sut.GetAsync<string>("product:1"));
    }

    public static IEnumerable<object[]> NonPositiveExpirations()
    {
        yield return new object[] { TimeSpan.Zero };
        yield return new object[] { TimeSpan.FromSeconds(-1) };
    }
}
