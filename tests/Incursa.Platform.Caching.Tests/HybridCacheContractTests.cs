using System.Collections.Concurrent;
using Incursa.Platform.Caching;
using Microsoft.Extensions.Caching.Distributed;
using Microsoft.Extensions.Caching.Hybrid;
using Microsoft.Extensions.Caching.StackExchangeRedis;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Options;

namespace Incursa.Platform.Caching.Tests;

public sealed class HybridCacheContractTests
{
    [Fact]
    public async Task SharedDistributedCacheCarriesSerializedValuesBetweenApplicationInstances()
    {
        SharedDistributedCache shared = new();
        await using ServiceProvider first = CreateProvider(shared);
        await using ServiceProvider second = CreateProvider(shared);
        ApplicationCacheNamespace cacheNamespace = first.GetRequiredService<ApplicationCacheNamespace>();
        string key = cacheNamespace.CreateKey("customer-summary", "org_01", "customer_02");

        HybridCache firstCache = first.GetRequiredService<HybridCache>();
        CachedPayload expected = new("customer_02", 17);
        CachedPayload created = await firstCache.GetOrCreateAsync(
            key,
            _ => ValueTask.FromResult(expected),
            cancellationToken: TestContext.Current.CancellationToken);

        var secondFactoryCalls = 0;
        HybridCache secondCache = second.GetRequiredService<HybridCache>();
        CachedPayload received = await secondCache.GetOrCreateAsync(
            key,
            _ =>
            {
                Interlocked.Increment(ref secondFactoryCalls);
                return ValueTask.FromResult(new CachedPayload("unexpected", -1));
            },
            cancellationToken: TestContext.Current.CancellationToken);

        created.ShouldBe(expected);
        received.ShouldBe(expected);
        secondFactoryCalls.ShouldBe(0);
    }

    [Fact]
    public async Task HybridCacheProtectsOneInstanceFromConcurrentSourceStampede()
    {
        await using ServiceProvider provider = CreateProvider(new SharedDistributedCache());
        HybridCache cache = provider.GetRequiredService<HybridCache>();
        string key = provider.GetRequiredService<ApplicationCacheNamespace>().CreateKey("summary", "one");
        var sourceCalls = 0;

        Task<string>[] reads = Enumerable.Range(0, 8)
            .Select(_ => cache.GetOrCreateAsync(
                key,
                async cancellationToken =>
                {
                    Interlocked.Increment(ref sourceCalls);
                    await Task.Delay(25, cancellationToken);
                    return "value";
                },
                cancellationToken: TestContext.Current.CancellationToken).AsTask())
            .ToArray();

        string[] values = await Task.WhenAll(reads);
        values.ShouldAllBe(value => value == "value");
        sourceCalls.ShouldBe(1);
    }

    [Fact]
    public async Task HybridCacheTreatsDistributedOutageAsAMissWhileDirectAccessFailsClosed()
    {
        ServiceCollection services = new();
        services.AddSingleton<IDistributedCache, ThrowingDistributedCache>();
        services.AddIncursaHybridCache(new ApplicationCacheProfile("orders", "test", "v1"));
        await using ServiceProvider provider = services.BuildServiceProvider();
        HybridCache hybrid = provider.GetRequiredService<HybridCache>();
        string key = provider.GetRequiredService<ApplicationCacheNamespace>().CreateKey("summary", "one");

        string value = await hybrid.GetOrCreateAsync(
            key,
            _ => ValueTask.FromResult("reconstructed"),
            cancellationToken: TestContext.Current.CancellationToken);

        value.ShouldBe("reconstructed");
        await Should.ThrowAsync<InvalidOperationException>(async () =>
            await provider.GetRequiredService<IDistributedCache>()
                .GetAsync(key, TestContext.Current.CancellationToken));
    }

    [Fact]
    public void ValkeyCompatiblePathUsesTheStandardStackExchangeRedisRegistration()
    {
        ServiceCollection services = new();
        services.AddStackExchangeRedisCache(options =>
        {
            options.Configuration = "valkey.synthetic.invalid:6379,abortConnect=false";
            options.InstanceName = "INC:ORDERS:TEST:";
        });
        services.AddIncursaHybridCache(new ApplicationCacheProfile("orders", "test", "v1"));

        using ServiceProvider provider = services.BuildServiceProvider();
        RedisCacheOptions options = provider.GetRequiredService<IOptions<RedisCacheOptions>>().Value;

        Type providerType = provider.GetRequiredService<IDistributedCache>().GetType();
        providerType.Name.StartsWith("RedisCache", StringComparison.Ordinal).ShouldBeTrue();
        providerType.Namespace.ShouldBe("Microsoft.Extensions.Caching.StackExchangeRedis");
        options.InstanceName.ShouldBe("INC:ORDERS:TEST:");
        provider.GetRequiredService<HybridCache>().ShouldNotBeNull();
    }

    private static ServiceProvider CreateProvider(IDistributedCache distributedCache)
    {
        ServiceCollection services = new();
        services.AddSingleton(distributedCache);
        services.AddIncursaHybridCache(new ApplicationCacheProfile("orders", "test", "v1"));
        return services.BuildServiceProvider();
    }

    private sealed record CachedPayload(string CustomerId, int Revision);

    private sealed class SharedDistributedCache : IDistributedCache
    {
        private readonly ConcurrentDictionary<string, byte[]> entries = new(StringComparer.Ordinal);

        public byte[]? Get(string key) => entries.TryGetValue(key, out byte[]? value) ? value.ToArray() : null;

        public Task<byte[]?> GetAsync(string key, CancellationToken token = default) =>
            Task.FromResult(Get(key));

        public void Refresh(string key)
        {
        }

        public Task RefreshAsync(string key, CancellationToken token = default) => Task.CompletedTask;

        public void Remove(string key) => entries.TryRemove(key, out _);

        public Task RemoveAsync(string key, CancellationToken token = default)
        {
            Remove(key);
            return Task.CompletedTask;
        }

        public void Set(string key, byte[] value, DistributedCacheEntryOptions options) =>
            entries[key] = value.ToArray();

        public Task SetAsync(
            string key,
            byte[] value,
            DistributedCacheEntryOptions options,
            CancellationToken token = default)
        {
            Set(key, value, options);
            return Task.CompletedTask;
        }
    }

    private sealed class ThrowingDistributedCache : IDistributedCache
    {
        public byte[]? Get(string key) => throw Unavailable();

        public Task<byte[]?> GetAsync(string key, CancellationToken token = default) => throw Unavailable();

        public void Refresh(string key) => throw Unavailable();

        public Task RefreshAsync(string key, CancellationToken token = default) => throw Unavailable();

        public void Remove(string key) => throw Unavailable();

        public Task RemoveAsync(string key, CancellationToken token = default) => throw Unavailable();

        public void Set(string key, byte[] value, DistributedCacheEntryOptions options) => throw Unavailable();

        public Task SetAsync(
            string key,
            byte[] value,
            DistributedCacheEntryOptions options,
            CancellationToken token = default) => throw Unavailable();

        private static InvalidOperationException Unavailable() => new("Synthetic distributed-cache outage.");
    }
}
