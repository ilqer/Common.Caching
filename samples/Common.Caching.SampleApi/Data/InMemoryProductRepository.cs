using Common.Caching.SampleApi.Models;

namespace Common.Caching.SampleApi.Data;

public sealed class InMemoryProductRepository : IProductRepository
{
    private static readonly TimeSpan SimulatedQueryLatency = TimeSpan.FromSeconds(2);

    private readonly object _syncRoot = new();

    private readonly List<Product> _products =
    [
        new Product(1, "Mechanical Keyboard", 1499.90m),
        new Product(2, "Ultrawide Monitor", 8999.00m),
        new Product(3, "Noise Cancelling Headphones", 4250.50m),
        new Product(4, "Standing Desk", 6100.00m),
        new Product(5, "Ergonomic Chair", 7300.75m)
    ];

    private int _queryCount;

    public int QueryCount => Volatile.Read(ref _queryCount);

    public async Task<Product?> GetByIdAsync(int id, CancellationToken cancellationToken = default)
    {
        Interlocked.Increment(ref _queryCount);
        await Task.Delay(SimulatedQueryLatency, cancellationToken);

        lock (_syncRoot)
        {
            return _products.FirstOrDefault(p => p.Id == id);
        }
    }

    public async Task<IReadOnlyList<Product>> GetAllAsync(CancellationToken cancellationToken = default)
    {
        Interlocked.Increment(ref _queryCount);
        await Task.Delay(SimulatedQueryLatency, cancellationToken);

        lock (_syncRoot)
        {
            return _products.ToList();
        }
    }

    public async Task UpdateAsync(Product product, CancellationToken cancellationToken = default)
    {
        Interlocked.Increment(ref _queryCount);
        await Task.Delay(SimulatedQueryLatency, cancellationToken);

        lock (_syncRoot)
        {
            var index = _products.FindIndex(p => p.Id == product.Id);

            if (index >= 0)
            {
                _products[index] = product;
            }
        }
    }

    public void ResetQueryCount()
    {
        Interlocked.Exchange(ref _queryCount, 0);
    }
}
