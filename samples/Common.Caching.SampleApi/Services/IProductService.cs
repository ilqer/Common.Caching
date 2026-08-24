using Common.Caching.SampleApi.Models;

namespace Common.Caching.SampleApi.Services;

public interface IProductService
{
    Task<Product?> GetProductAsync(int id, CancellationToken cancellationToken = default);

    Task<bool> ProductExistsAsync(int id, CancellationToken cancellationToken = default);

    Task UpdateProductAsync(Product product, CancellationToken cancellationToken = default);

    Task InvalidateProductAsync(int id, CancellationToken cancellationToken = default);

    Task WarmUpAsync(CancellationToken cancellationToken = default);
}
