namespace Common.Caching.SampleApi.Extras;

public sealed record CacheStatisticsResponse(
    long Hits,
    long Misses,
    double HitRate,
    double AverageDurationMs);
