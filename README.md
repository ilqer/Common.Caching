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

`MaxEntries` is memory only. Redis is bounded by the `maxmemory` setting on the Redis server, so
it is not part of `RedisOptions` at all.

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

## Commands

```
dotnet test
dotnet pack src/Common.Caching.Abstractions -c Release
dotnet pack src/Common.Caching.Memory -c Release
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
