using Microsoft.Extensions.Caching.Hybrid;
using ShopFlow.Application.Abstractions.Services;

namespace ShopFlow.Infrastructure.Caching;

/// <summary>
/// <see cref="ICacheService"/> implemented on top of .NET's <see cref="HybridCache"/> (Handbook §16.1).
/// </summary>
/// <remarks>
/// <para><b>Two levels:</b> L1 = in-process memory (nanoseconds, but each server instance has its own copy);
/// L2 = distributed cache such as Redis (shared by all instances, survives restarts, but a network call).
/// HybridCache checks L1, then L2, then runs your factory, and fills both levels on the way back.
/// With no Redis configured it simply works with L1 only.</para>
/// <para><b>Stampede protection:</b> when 1,000 requests ask for the same missing key at the same moment, a plain
/// "if not in cache → query database → store" lets ALL 1,000 hit the database. <c>GetOrCreateAsync</c> runs the
/// factory only ONCE per key per process and makes the other callers wait for that result (Handbook §16.1 "cache stampede").</para>
/// <para>This is the <b>cache-aside</b> pattern: the application, not the cache, loads data on a miss.
/// Lifetime: SINGLETON – HybridCache itself is a thread-safe singleton (Handbook §11.3).</para>
/// </remarks>
public sealed class HybridCacheService(HybridCache cache) : ICacheService
{
    public ValueTask<T> GetOrCreateAsync<T>(
        string key,
        Func<CancellationToken, ValueTask<T>> factory,
        TimeSpan? expiration = null,
        CancellationToken cancellationToken = default)
    {
        // null options → the defaults configured in AddHybridCache (see DependencyInjection).
        // Expiration = lifetime in L2 (Redis); LocalCacheExpiration = lifetime in L1 (memory).
        // A short L1 time limits how long one server can serve data another server already invalidated.
        var options = expiration is { } ttl
            ? new HybridCacheEntryOptions
            {
                Expiration = ttl,
                LocalCacheExpiration = ttl < TimeSpan.FromMinutes(1) ? ttl : TimeSpan.FromMinutes(1)
            }
            : null;

        return cache.GetOrCreateAsync(key, factory, options, cancellationToken: cancellationToken);
    }

    // Removes from L1 and L2 (other servers' L1 copies expire by their short LocalCacheExpiration).
    public ValueTask RemoveAsync(string key, CancellationToken cancellationToken = default) =>
        cache.RemoveAsync(key, cancellationToken);
}
