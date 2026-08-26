using Common.Caching.Abstractions;
using Common.Caching.SampleApi.Services;
using Microsoft.Extensions.Options;

namespace Common.Caching.SampleApi.Extras;

public sealed class CacheWarmupWorker : BackgroundService
{
    private readonly IServiceScopeFactory _serviceScopeFactory;
    private readonly ILogger<CacheWarmupWorker> _logger;
    private readonly bool _isEnabled;
    private readonly TimeSpan _refreshInterval;

    public CacheWarmupWorker(
        IServiceScopeFactory serviceScopeFactory,
        ILogger<CacheWarmupWorker> logger,
        IConfiguration configuration,
        IOptions<CacheOptions> cacheOptions)
    {
        _serviceScopeFactory = serviceScopeFactory;
        _logger = logger;
        _isEnabled = configuration.GetValue<bool>("CacheWarmup:Enabled");
        _refreshInterval = cacheOptions.Value.DefaultExpiration / 2;
    }

    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        if (!_isEnabled)
        {
            _logger.LogInformation("Cache warm-up is disabled.");
            return;
        }

        while (!stoppingToken.IsCancellationRequested)
        {
            try
            {
                using var scope = _serviceScopeFactory.CreateScope();
                var productService = scope.ServiceProvider.GetRequiredService<IProductService>();

                await productService.WarmUpAsync(stoppingToken);

                _logger.LogInformation(
                    "Cache warm-up completed. Next run in {RefreshInterval}.", _refreshInterval);

                await Task.Delay(_refreshInterval, stoppingToken);
            }
            catch (OperationCanceledException)
            {
                break;
            }
            catch (Exception exception)
            {
                _logger.LogError(exception, "Cache warm-up failed.");

                await Task.Delay(_refreshInterval, CancellationToken.None);
            }
        }
    }
}
