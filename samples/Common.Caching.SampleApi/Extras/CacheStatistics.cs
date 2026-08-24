namespace Common.Caching.SampleApi.Extras;

public sealed class CacheStatistics
{
    private long _hits;
    private long _misses;
    private long _totalTicks;
    private long _samples;

    public long Hits => Interlocked.Read(ref _hits);

    public long Misses => Interlocked.Read(ref _misses);

    public double HitRate
    {
        get
        {
            var hits = Hits;
            var total = hits + Misses;

            return total == 0 ? 0 : hits / (double)total;
        }
    }

    public TimeSpan AverageDuration
    {
        get
        {
            var samples = Interlocked.Read(ref _samples);

            return samples == 0
                ? TimeSpan.Zero
                : TimeSpan.FromTicks(Interlocked.Read(ref _totalTicks) / samples);
        }
    }

    public void RecordHit() => Interlocked.Increment(ref _hits);

    public void RecordMiss() => Interlocked.Increment(ref _misses);

    public void RecordDuration(TimeSpan elapsed)
    {
        Interlocked.Add(ref _totalTicks, elapsed.Ticks);
        Interlocked.Increment(ref _samples);
    }

    public void Reset()
    {
        Interlocked.Exchange(ref _hits, 0);
        Interlocked.Exchange(ref _misses, 0);
        Interlocked.Exchange(ref _totalTicks, 0);
        Interlocked.Exchange(ref _samples, 0);
    }
}
