using Common.Caching.SampleApi.Services;

namespace Common.Caching.SampleApi.Extras;

public sealed class CacheWarmupWorker : BackgroundService
{
    private static readonly TimeSpan RefreshInterval = TimeSpan.FromMinutes(5);

    private readonly IServiceScopeFactory _serviceScopeFactory;
    private readonly ILogger<CacheWarmupWorker> _logger;
    private readonly bool _isEnabled;

    public CacheWarmupWorker(
        IServiceScopeFactory serviceScopeFactory,
        ILogger<CacheWarmupWorker> logger,
        IConfiguration configuration)
    {
        _serviceScopeFactory = serviceScopeFactory;
        _logger = logger;
        _isEnabled = configuration.GetValue<bool>("CacheWarmup:Enabled");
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

                _logger.LogInformation("Cache warm-up completed.");

                await Task.Delay(RefreshInterval, stoppingToken);
            }
            catch (OperationCanceledException)
            {
                break;
            }
            catch (Exception exception)
            {
                _logger.LogError(exception, "Cache warm-up failed.");

                await Task.Delay(RefreshInterval, CancellationToken.None);
            }
        }
    }
}
