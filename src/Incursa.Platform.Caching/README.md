# Incursa.Platform.Caching

This package is a thin registration and naming profile over the standard .NET
`HybridCache` and `IDistributedCache` abstractions. It does not define another
cache API or select a distributed provider.

```csharp
services.AddStackExchangeRedisCache(options =>
{
    // A Redis-protocol endpoint may be Redis or a separately qualified Valkey service.
    options.Configuration = configuration.GetConnectionString("Cache");
});

ApplicationCacheProfile profile = new("orders", "production", "v1");
services.AddIncursaHybridCache(profile);

string key = profile.Namespace.CreateKey("customer-summary", organizationId, customerId);
```

Use `HybridCache` only for reconstructible derived data. Use direct
`IDistributedCache` access when an application deliberately needs provider
failures to fail closed, such as a server-side authentication-ticket store.
Neither mode makes the cache authoritative.

Applications own:

- their application/environment/schema namespace and opaque identifiers;
- invalidation points and bounded expiration policy;
- serialization and compatibility of cached payloads;
- the selected `IDistributedCache` provider and its credentials;
- outage behavior for each data class; and
- provider health, capacity, latency, hit/miss and source-load observability.

Do not place authoritative business records, transactions, durable operation
outcomes, authorization grants, or authoritative audit evidence in a cache.
