using System.Diagnostics;
using Common.Caching.Abstractions;
using Common.Caching.SampleApi.Data;
using Common.Caching.SampleApi.Extras;
using Common.Caching.SampleApi.Models;

namespace Common.Caching.SampleApi.Services;

public sealed class ProductService : IProductService
{
    private readonly ICacheService _cacheService;
    private readonly IProductRepository _productRepository;
    private readonly CacheStatistics _cacheStatistics;

    public ProductService(
        ICacheService cacheService,
        IProductRepository productRepository,
        CacheStatistics cacheStatistics)
    {
        _cacheService = cacheService;
        _productRepository = productRepository;
        _cacheStatistics = cacheStatistics;
    }

    private static string BuildCacheKey(int id) => $"product:{id}";

    public async Task<Product?> GetProductAsync(int id, CancellationToken cancellationToken = default)
    {
        var cacheKey = BuildCacheKey(id);
        var stopwatch = Stopwatch.StartNew();

        var cachedProduct = await _cacheService.GetAsync<Product>(cacheKey, cancellationToken);

        if (cachedProduct is not null)
        {
            stopwatch.Stop();
            _cacheStatistics.RecordHit();
            _cacheStatistics.RecordDuration(stopwatch.Elapsed);

            return cachedProduct;
        }

        var product = await _productRepository.GetByIdAsync(id, cancellationToken);

        if (product is not null)
        {
            await _cacheService.SetAsync(cacheKey, product, cancellationToken);
        }

        stopwatch.Stop();
        _cacheStatistics.RecordMiss();
        _cacheStatistics.RecordDuration(stopwatch.Elapsed);

        return product;
    }

    public async Task<bool> ProductExistsAsync(int id, CancellationToken cancellationToken = default)
    {
        if (await _cacheService.ExistsAsync(BuildCacheKey(id), cancellationToken))
        {
            return true;
        }

        return await _productRepository.GetByIdAsync(id, cancellationToken) is not null;
    }

    public async Task UpdateProductAsync(Product product, CancellationToken cancellationToken = default)
    {
        await _productRepository.UpdateAsync(product, cancellationToken);
        await _cacheService.RemoveAsync(BuildCacheKey(product.Id), cancellationToken);
    }

    public Task InvalidateProductAsync(int id, CancellationToken cancellationToken = default)
    {
        return _cacheService.RemoveAsync(BuildCacheKey(id), cancellationToken);
    }

    public async Task WarmUpAsync(CancellationToken cancellationToken = default)
    {
        var products = await _productRepository.GetAllAsync(cancellationToken);

        foreach (var product in products)
        {
            await _cacheService.SetAsync(BuildCacheKey(product.Id), product, cancellationToken);
        }
    }
}
