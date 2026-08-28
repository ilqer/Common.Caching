using Common.Caching.Abstractions;
using Common.Caching.Memory;
using Common.Caching.Redis;
using Microsoft.Extensions.Caching.Distributed;
using Microsoft.Extensions.Caching.Memory;
using Microsoft.Extensions.Options;

namespace Common.Caching.UnitTests;

public class StampedeTests
{
    private const int PARALLEL_REQUESTS = 100;

    private sealed record Product(int Id, string Name, decimal Price);

    private static readonly Product Value = new(1, "Mechanical Keyboard", 1499.90m);

    private static async Task<int> CountFactoryCallsAsync(ICacheService sut)
    {
        var factoryCalls = 0;

        var requests = Enumerable.Range(0, PARALLEL_REQUESTS).Select(_ =>
            sut.GetOrCreateAsync("product:1", async token =>
            {
                Interlocked.Increment(ref factoryCalls);
                await Task.Delay(50, token);
                return Value;
            }));

        var results = await Task.WhenAll(requests);

        Assert.All(results, product => Assert.Equal(Value, product));

        return factoryCalls;
    }

    [Fact]
    public async Task GetOrCreateAsync_WhenManyRequestsRaceOnMemory_InvokesFactoryOnce()
    {
        var sut = new MemoryCacheService(
            new MemoryCache(new MemoryCacheOptions()),
            Options.Create(new MemoryOptions()));

        Assert.Equal(1, await CountFactoryCallsAsync(sut));
    }

    [Fact]
    public async Task GetOrCreateAsync_WhenManyRequestsRaceOnRedis_InvokesFactoryOnce()
    {
        var sut = new RedisCacheService(
            new MemoryDistributedCache(Options.Create(new MemoryDistributedCacheOptions())),
            Options.Create(new RedisOptions()));

        Assert.Equal(1, await CountFactoryCallsAsync(sut));
    }

    [Fact]
    public async Task GetOrCreateAsync_WhenKeysDiffer_DoesNotSerialiseUnrelatedWork()
    {
        var sut = new MemoryCacheService(
            new MemoryCache(new MemoryCacheOptions()),
            Options.Create(new MemoryOptions()));

        var factoryCalls = 0;

        var requests = Enumerable.Range(0, 10).Select(index =>
            sut.GetOrCreateAsync($"product:{index}", async token =>
            {
                Interlocked.Increment(ref factoryCalls);
                await Task.Delay(20, token);
                return new Product(index, "x", 1m);
            }));

        await Task.WhenAll(requests);

        Assert.Equal(10, factoryCalls);
    }
}
