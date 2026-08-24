using System.Diagnostics;
using Common.Caching.SampleApi.Data;
using Common.Caching.SampleApi.Services;

namespace Common.Caching.SampleApi.Extras;

public static class CacheEndpoints
{
    private const int StampedeParallelRequests = 100;

    public static IEndpointRouteBuilder MapCacheEndpoints(this IEndpointRouteBuilder endpoints)
    {
        var group = endpoints.MapGroup("/cache").WithTags("Cache");

        group.MapGet("/stats", GetStatistics);
        group.MapPost("/stats/reset", ResetStatistics);
        group.MapPost("/stampede-demo/{id:int}", RunStampedeDemoAsync);

        return endpoints;
    }

    private static IResult GetStatistics(CacheStatistics cacheStatistics)
    {
        return Results.Ok(new CacheStatisticsResponse(
            cacheStatistics.Hits,
            cacheStatistics.Misses,
            cacheStatistics.HitRate,
            cacheStatistics.AverageDuration.TotalMilliseconds));
    }

    private static IResult ResetStatistics(CacheStatistics cacheStatistics)
    {
        cacheStatistics.Reset();

        return Results.NoContent();
    }

    private static async Task<IResult> RunStampedeDemoAsync(
        int id,
        IProductService productService,
        IProductRepository productRepository,
        CancellationToken cancellationToken)
    {
        await productService.InvalidateProductAsync(id, cancellationToken);
        productRepository.ResetQueryCount();

        var stopwatch = Stopwatch.StartNew();

        var requests = Enumerable
            .Range(0, StampedeParallelRequests)
            .Select(_ => productService.GetProductAsync(id, cancellationToken));

        await Task.WhenAll(requests);

        stopwatch.Stop();

        return Results.Ok(new StampedeResult(
            StampedeParallelRequests,
            productRepository.QueryCount,
            stopwatch.Elapsed.TotalMilliseconds));
    }
}
