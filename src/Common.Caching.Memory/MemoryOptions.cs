using Common.Caching.Abstractions;

namespace Common.Caching.Memory;

public sealed class MemoryOptions : CacheOptions
{
    public long? MaxEntries { get; set; }
}
