using System.Text;
using Common.Caching.Redis;
using Microsoft.Extensions.Caching.Distributed;
using Microsoft.Extensions.Caching.Memory;
using Microsoft.Extensions.Options;
using StackExchange.Redis;

namespace Common.Caching.UnitTests;

public class RedisCircuitBreakerTests
{
    private sealed record Flight(long Id, string Number);

    private sealed class CountingUnreachableCache : IDistributedCache
    {
        public int Calls { get; private set; }

        private Exception Fail()
        {
            Calls++;
            return new RedisConnectionException(ConnectionFailureType.UnableToConnect, "down");
        }

        public byte[]? Get(string key) => throw Fail();

        public Task<byte[]?> GetAsync(string key, CancellationToken token = default) => throw Fail();

        public void Refresh(string key) => throw Fail();

        public Task RefreshAsync(string key, CancellationToken token = default) => throw Fail();

        public void Remove(string key) => throw Fail();

        public Task RemoveAsync(string key, CancellationToken token = default) => throw Fail();

        public void Set(string key, byte[] value, DistributedCacheEntryOptions options) => throw Fail();

        public Task SetAsync(string key, byte[] value, DistributedCacheEntryOptions options, CancellationToken token = default) =>
            throw Fail();
    }

    private static RedisCacheService CreateSut(CountingUnreachableCache cache, int threshold = 3, int breakMs = 10_000) =>
        new(cache, Options.Create(new RedisOptions
        {
            FailureThreshold = threshold,
            BreakDuration = TimeSpan.FromMilliseconds(breakMs)
        }));

    [Fact]
    public async Task GetAsync_WhenFailureThresholdIsReached_StopsCallingRedis()
    {
        var cache = new CountingUnreachableCache();
        var sut = CreateSut(cache, threshold: 3);

        for (var attempt = 0; attempt < 10; attempt++)
        {
            await sut.GetAsync<Flight>("flight:1");
        }

        Assert.Equal(3, cache.Calls);
    }

    [Fact]
    public async Task SetAsync_WhenBreakerIsOpen_DoesNotCallRedis()
    {
        var cache = new CountingUnreachableCache();
        var sut = CreateSut(cache, threshold: 2);

        await sut.SetAsync("flight:1", new Flight(1, "TK1"));
        await sut.SetAsync("flight:1", new Flight(1, "TK1"));
        var callsWhenOpened = cache.Calls;

        await sut.SetAsync("flight:1", new Flight(1, "TK1"));

        Assert.Equal(2, callsWhenOpened);
        Assert.Equal(callsWhenOpened, cache.Calls);
    }

    [Fact]
    public async Task GetAsync_WhenBreakDurationHasElapsed_RetriesRedis()
    {
        var cache = new CountingUnreachableCache();
        var sut = CreateSut(cache, threshold: 1, breakMs: 150);

        await sut.GetAsync<Flight>("flight:1");
        await sut.GetAsync<Flight>("flight:1");
        Assert.Equal(1, cache.Calls);

        await Task.Delay(250);
        await sut.GetAsync<Flight>("flight:1");

        Assert.Equal(2, cache.Calls);
    }

    [Fact]
    public async Task ExistsAsync_WhenBreakerIsOpen_ReturnsFalseWithoutCallingRedis()
    {
        var cache = new CountingUnreachableCache();
        var sut = CreateSut(cache, threshold: 1);

        await sut.ExistsAsync("flight:1");
        var callsWhenOpened = cache.Calls;

        Assert.False(await sut.ExistsAsync("flight:1"));
        Assert.Equal(callsWhenOpened, cache.Calls);
    }

    [Fact]
    public async Task GetOrCreateAsync_WhenBreakerIsOpen_StillReturnsFactoryValue()
    {
        var cache = new CountingUnreachableCache();
        var sut = CreateSut(cache, threshold: 1);

        await sut.GetAsync<Flight>("flight:1");

        var value = await sut.GetOrCreateAsync("flight:1", _ => Task.FromResult(new Flight(7, "TK7")));

        Assert.Equal(new Flight(7, "TK7"), value);
    }

    [Fact]
    public async Task GetAsync_WhenCachedValueCannotBeDeserialized_ReturnsDefaultInsteadOfThrowing()
    {
        var cache = new MemoryDistributedCache(Options.Create(new MemoryDistributedCacheOptions()));
        var sut = new RedisCacheService(cache, Options.Create(new RedisOptions()));

        await cache.SetAsync("flight:1", Encoding.UTF8.GetBytes("{\"Id\":\"not-a-number\"}"));

        Assert.Null(await sut.GetAsync<Flight>("flight:1"));
    }

    [Fact]
    public async Task GetAsync_WhenDeserializationFails_DoesNotOpenTheBreaker()
    {
        var cache = new MemoryDistributedCache(Options.Create(new MemoryDistributedCacheOptions()));
        var sut = new RedisCacheService(cache, Options.Create(new RedisOptions { FailureThreshold = 1 }));

        await cache.SetAsync("flight:1", Encoding.UTF8.GetBytes("{\"Id\":\"not-a-number\"}"));
        await sut.GetAsync<Flight>("flight:1");

        await sut.SetAsync("flight:2", new Flight(2, "TK2"));

        Assert.Equal(new Flight(2, "TK2"), await sut.GetAsync<Flight>("flight:2"));
    }
}
