namespace Common.Caching.SampleApi.Extras;

public sealed record StampedeResult(
    int ParallelRequests,
    int DataSourceQueries,
    double TotalDurationMs);
