using BenchmarkDotNet.Attributes;
using Common.Caching.Abstractions;
using Common.Caching.Memory;
using Common.Caching.Redis;
using Microsoft.Extensions.DependencyInjection;

namespace Common.Caching.Benchmarks;

public sealed record Product(int Id, string Name, decimal Price);

[MemoryDiagnoser]
public class CacheBenchmarks
{
    private const string KEY = "product:1";
    private static readonly Product Value = new(1, "Mechanical Keyboard", 1499.90m);

    private ICacheService _memory = null!;
    private ICacheService _redis = null!;

    [GlobalSetup]
    public async Task SetupAsync()
    {
        _memory = Resolve(services => services.AddCommonMemoryCaching());
        _redis = Resolve(services => services.AddCommonRedisCaching());

        await _memory.SetAsync(KEY, Value);
        await _redis.SetAsync(KEY, Value);
    }

    [GlobalCleanup]
    public async Task CleanupAsync()
    {
        await _redis.RemoveAsync(KEY);
    }

    private static ICacheService Resolve(Action<IServiceCollection> register)
    {
        var services = new ServiceCollection();
        register(services);
        return services.BuildServiceProvider().GetRequiredService<ICacheService>();
    }

    [Benchmark(Baseline = true)]
    public Task<Product?> MemoryGet() => _memory.GetAsync<Product>(KEY);

    [Benchmark]
    public Task<Product?> RedisGet() => _redis.GetAsync<Product>(KEY);

    [Benchmark]
    public Task MemorySet() => _memory.SetAsync(KEY, Value);

    [Benchmark]
    public Task RedisSet() => _redis.SetAsync(KEY, Value);
}
