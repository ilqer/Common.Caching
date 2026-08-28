using Common.Caching.Abstractions;
using Common.Caching.Redis;
using Microsoft.Extensions.Caching.Distributed;
using Microsoft.Extensions.Options;
using StackExchange.Redis;

namespace Common.Caching.UnitTests;

public class RedisCacheServiceFallbackTests
{
    private sealed class UnreachableDistributedCache : IDistributedCache
    {
        public byte[]? Get(string key) => throw new RedisConnectionException(ConnectionFailureType.UnableToConnect, "down");

        public Task<byte[]?> GetAsync(string key, CancellationToken token = default) =>
            throw new RedisConnectionException(ConnectionFailureType.UnableToConnect, "down");

        public void Refresh(string key) => throw new RedisConnectionException(ConnectionFailureType.UnableToConnect, "down");

        public Task RefreshAsync(string key, CancellationToken token = default) =>
            throw new RedisConnectionException(ConnectionFailureType.UnableToConnect, "down");

        public void Remove(string key) => throw new RedisConnectionException(ConnectionFailureType.UnableToConnect, "down");

        public Task RemoveAsync(string key, CancellationToken token = default) =>
            throw new RedisConnectionException(ConnectionFailureType.UnableToConnect, "down");

        public void Set(string key, byte[] value, DistributedCacheEntryOptions options) =>
            throw new RedisConnectionException(ConnectionFailureType.UnableToConnect, "down");

        public Task SetAsync(string key, byte[] value, DistributedCacheEntryOptions options, CancellationToken token = default) =>
            throw new RedisConnectionException(ConnectionFailureType.UnableToConnect, "down");
    }

    private static RedisCacheService CreateSut() =>
        new(new UnreachableDistributedCache(), Options.Create(new RedisOptions()));

    [Fact]
    public async Task GetAsync_WhenRedisIsUnreachable_ReturnsNullInsteadOfThrowing()
    {
        var sut = CreateSut();

        Assert.Null(await sut.GetAsync<string>("product:1"));
    }

    [Fact]
    public async Task SetAsync_WhenRedisIsUnreachable_DoesNotThrow()
    {
        var sut = CreateSut();

        await sut.SetAsync("product:1", "Keyboard");
    }

    [Fact]
    public async Task RemoveAsync_WhenRedisIsUnreachable_DoesNotThrow()
    {
        var sut = CreateSut();

        await sut.RemoveAsync("product:1");
    }

    [Fact]
    public async Task ExistsAsync_WhenRedisIsUnreachable_ReturnsFalse()
    {
        var sut = CreateSut();

        Assert.False(await sut.ExistsAsync("product:1"));
    }

    [Fact]
    public async Task GetOrCreateAsync_WhenRedisIsUnreachable_FallsBackToTheFactory()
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
        Assert.Equal(2, calls);
    }

    [Fact]
    public async Task GetAsync_WhenKeyIsBlank_StillThrowsArgumentException()
    {
        var sut = CreateSut();

        await Assert.ThrowsAsync<ArgumentException>(() => sut.GetAsync<string>(" "));
    }
}
