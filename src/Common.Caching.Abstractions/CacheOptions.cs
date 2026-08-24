namespace Common.Caching.Abstractions;

public sealed class CacheOptions
{
    public TimeSpan DefaultExpiration { get; set; } = TimeSpan.FromMinutes(5);

    public long? MaxEntries { get; set; }
}
