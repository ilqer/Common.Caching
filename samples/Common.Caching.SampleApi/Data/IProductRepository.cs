using Common.Caching.SampleApi.Models;

namespace Common.Caching.SampleApi.Data;

public interface IProductRepository
{
    Task<Product?> GetByIdAsync(int id, CancellationToken cancellationToken = default);

    Task<IReadOnlyList<Product>> GetAllAsync(CancellationToken cancellationToken = default);

    Task UpdateAsync(Product product, CancellationToken cancellationToken = default);

    int QueryCount { get; }

    void ResetQueryCount();
}
