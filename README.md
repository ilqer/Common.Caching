# Common.Caching

A small caching library for .NET that hides *which* cache technology you use.

## Install

Pick a provider. You only need that one package — it brings `Common.Caching.Abstractions` with it.

```
dotnet add package Common.Caching.Memory
```

```
dotnet add package Common.Caching.Redis
```

## Usage

Register it once in `Program.cs`:

```csharp
builder.Services.AddCommonMemoryCaching();
```

That is the only line in your whole application that knows you are using memory caching.

Then ask for `ICacheService` anywhere you need it:

```csharp
public ProductService(ICacheService cacheService, IProductRepository productRepository)
{
    _cacheService = cacheService;
    _productRepository = productRepository;
}

public Task<Product?> GetProductAsync(int id, CancellationToken cancellationToken = default)
{
    return _cacheService.GetOrCreateAsync(
        $"product:{id}",
        ct => _productRepository.GetByIdAsync(id, ct),
        cancellationToken);
}
```

`GetOrCreateAsync` does the whole cache-aside flow: look in the cache, return it if found
(**cache hit**), otherwise run the function you passed in, save the result and return it
(**cache miss**). Notice this class never mentions `IMemoryCache` — that is the point of the project.

The rest of the interface is `GetAsync`, `SetAsync`, `RemoveAsync` and `ExistsAsync`. Call
`RemoveAsync` whenever the real data changes, so nobody reads a stale value.

## Configuration

```csharp
builder.Services.AddCommonMemoryCaching(options =>
{
    options.DefaultExpiration = TimeSpan.FromMinutes(10);
    options.MaxEntries = 1024;
});
```

`DefaultExpiration` defaults to 5 minutes. `SetAsync` and `GetOrCreateAsync` also have overloads
taking a `TimeSpan`, to override it for a single call.

`MaxEntries` lives on `MemoryOptions`, not on the shared `CacheOptions`, so it is not visible from
the Redis package at all. Redis is bounded by the `maxmemory` setting on the server instead.

`CacheOptions` in the abstractions package carries only `DefaultExpiration`, the one setting every
provider understands. Each provider extends it: `MemoryOptions` adds `MaxEntries`, `RedisOptions`
adds connection and resilience settings. A provider-specific option is therefore a compile error on
the wrong provider rather than a runtime exception.

## Switching to Redis

```csharp
builder.Services.AddCommonRedisCaching(builder.Configuration.GetSection("RedisOptions"));
```

That single line is the whole migration. Every class that depends on `ICacheService` stays exactly
as it is, because none of them ever knew which provider was behind the interface.

## Configuring Redis

```json
"RedisOptions": {
  "Password": "",
  "AllowAdmin": true,
  "Ssl": false,
  "KeepAlive": 180,
  "AbortOnConnectFail": false,
  "ConnectTimeout": 5000,
  "ConnectRetry": 60,
  "PoolSize": 5,
  "SyncTimeout": 5000,
  "AsyncTimeout": 5000,
  "Database": 0,
  "Hosts": [
    { "Host": "localhost", "Port": "6379" }
  ]
}
```

Every key is optional. With no section at all the defaults above apply, which means **no password
and `localhost:6379`**. An empty `Password` is sent as no password rather than as an empty one.
Listing more than one entry in `Hosts` registers every endpoint, which is how you point at a
replica set.

`InstanceName` is not in the sample above because it is unset by default. Set it to prefix every
key, for example `"InstanceName": "sampleapi:"` when the Redis server is shared with another
application.

### Bounding the cache size

Redis limits **bytes**, not entries, and it is a server setting rather than a client one. Start the
server with a ceiling and an eviction policy:

```
docker run -d --name redis -p 6379:6379 redis:7-alpine redis-server --maxmemory 256mb --maxmemory-policy allkeys-lru
```

`allkeys-lru` drops the least recently used key when the ceiling is reached. The default policy is
`noeviction`, which fails writes instead of evicting, so set it explicitly on any server you expect
to fill up.

### Redis being unavailable

Every method swallows `RedisException` and behaves as a miss, so the application falls back to its
real data source instead of failing. After `FailureThreshold` consecutive failures (default 5) the
provider stops calling Redis for `BreakDuration` (default 30 seconds), which avoids paying the
connection timeout on every request while the server is down. The first call after that window
retries, and any success resets the counter.

A cached value that no longer deserializes into its type is also treated as a miss and overwritten
on the next write, so a changed model shape cannot take the application down. Deserialization
failures do not count towards the breaker.

### Stampede protection

`GetOrCreateAsync` guarantees the factory runs once per key even when many requests miss at the
same moment. Within a process a per-key `SemaphoreSlim` serialises the waiters, and every waiter
re-checks the cache after acquiring it. The Redis provider additionally takes a `SET NX PX`
distributed lock so a cluster of servers also collapses to a single factory call; `LockTimeout`,
`LockRetryDelay` and `LockRetryCount` tune it. If Redis is unreachable the local lock still applies,
and a waiter that never sees a value runs the factory rather than failing.

### Per-entry size limit

`MaxValueSizeBytes` skips caching any value whose serialized form exceeds it. The caller still
receives the value; only the write is skipped, so an oversized entry becomes a permanent miss for
that key rather than an error. Leave it unset for no limit.

`PoolSize` is bound and validated but currently unused: `Microsoft.Extensions.Caching.StackExchangeRedis`
multiplexes over a single connection. It is accepted so existing configuration files bind without
changes.

There are two other overloads. `AddCommonRedisCaching(options => ...)` configures in code with no
`IConfiguration`, and `AddCommonRedisCaching("localhost:6379")` takes a raw StackExchange.Redis
connection string.

```
docker run -d --name redis -p 6379:6379 redis:7-alpine
```

Two things behave differently once the cache lives in another process:

- Values travel as UTF-8 JSON, so anything you cache has to be serializable.
- `GetAsync` hands back a fresh copy rather than the instance you stored, so mutating what you read
  can no longer corrupt the cache for everyone else.

`MaxEntries` caps how many items the cache may hold. Leave it unset and the cache grows without
limit. When it is full, `IMemoryCache` evicts on its own — expired entries first, then low priority
ones, then the least recently used.

Note this is a limit on the **number** of entries, not on memory. One cache instance holds every
type you put in it, so a cached `int[]` of 250 million items and a five-character `string` each
count as exactly one entry. If you need to bound megabytes rather than entries, this is not the
tool for it — .NET cannot measure the memory an object graph occupies without help from you.

Both options are validated at startup, so a bad value fails immediately instead of later.

One more thing worth knowing: reading a key back as a different type than it was stored as returns
`null` rather than throwing, so it behaves like a cache miss. Keep your keys unique per type.

## Benchmarks

`benchmarks/Common.Caching.Benchmarks` measures both providers with BenchmarkDotNet. It is not
packaged (`IsPackable=false`), so nothing here ships to consumers.

Redis has to be reachable first, because the Redis benchmarks talk to a real server:

```
docker run -d --name redis -p 6379:6379 redis:7-alpine
```

Then run it. **Release configuration is mandatory** — BenchmarkDotNet refuses to run a Debug build,
because unoptimised timings are meaningless:

```
dotnet run -c Release --project benchmarks/Common.Caching.Benchmarks
```

The full run takes a few minutes. BenchmarkDotNet builds its own optimised harness, warms up the
JIT, then runs each method many times until the numbers are statistically stable. Results print to
the console and are also written to `benchmarks/Common.Caching.Benchmarks/BenchmarkDotNet.Artifacts/`.

To run a single benchmark instead of all four:

```
dotnet run -c Release --project benchmarks/Common.Caching.Benchmarks -- --filter '*MemoryGet*'
```

`[GlobalSetup]` registers both providers and pre-loads the key once before timing starts, so the
`Get` benchmarks measure a cache **hit** rather than a first-time miss. `[GlobalCleanup]` removes
the key from Redis afterwards. `MemoryGet` is the baseline, so every other row prints as a ratio
against it, and `[MemoryDiagnoser]` adds an allocations-per-call column.

Representative results:

| Method | Mean | Ratio |
| --- | --- | --- |
| MemoryGet | 37 ns | 1.00 |
| MemorySet | 99 ns | 2.7 |
| RedisSet | 358 us | 9,600 |
| RedisGet | 384 us | 10,347 |

Redis is roughly four orders of magnitude slower than memory because every call is a network
round-trip and a JSON serialize/deserialize. That is still far cheaper than the query it replaces:
the sample API's simulated data source takes 2 seconds, about 5,000x slower again. The point of the
table is not that memory wins, it is that both are worth having for different reasons — memory is
per-process and lost on restart, Redis is shared across every instance.

## Commands

```
dotnet test
dotnet pack src/Common.Caching.Abstractions -c Release
dotnet pack src/Common.Caching.Memory -c Release
dotnet pack src/Common.Caching.Redis -c Release
dotnet run -c Release --project benchmarks/Common.Caching.Benchmarks
```

## Architecture decisions

**Why an abstraction instead of `IMemoryCache` directly?** If every service injects `IMemoryCache`,
every service is tied to one technology and switching to Redis means editing all of them.

**Why is the Memory provider a separate project?** `Abstractions` has zero dependencies, so anyone
who only wants the contract does not have to install `Microsoft.Extensions.Caching.Memory`.
`Common.Caching.Redis` will later reference only `Abstractions` too, and the two providers will
never know about each other.

**Why is the API `async` when `IMemoryCache` is not?** Memory caching returns completed tasks today,
but Redis talks over the network. Designing the contract as `async` now means adding Redis later is
not a breaking change. Same reasoning for `CancellationToken`.

**Why is the cache a singleton?** A cache only helps if everyone shares the same one. If it were
`Scoped`, every request would get its own empty cache and nothing would ever be a hit.

**How will Redis be added?** A new project implementing the same `ICacheService`, plus its own
`AddCommonRedisCaching()` extension. Consumers change one line. Redis-specific features must not be
added to `ICacheService` — the shared contract should only hold behaviour every provider supports.

## Not included on purpose

Redis, distributed locks, pattern-based key deletion, stampede protection and pub/sub invalidation
are out of scope for this version.

There is no eviction policy setting. Eviction is whatever `IMemoryCache` does when `MaxEntries` is
reached, which is good enough and saves reimplementing something the framework already provides.
