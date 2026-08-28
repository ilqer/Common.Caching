namespace Common.Caching.Redis;

internal readonly struct CacheEntry<T>
{
    public static readonly CacheEntry<T> Missing = new(false, default);

    public CacheEntry(bool found, T? value)
    {
        Found = found;
        Value = value;
    }

    public bool Found { get; }

    public T? Value { get; }
}
