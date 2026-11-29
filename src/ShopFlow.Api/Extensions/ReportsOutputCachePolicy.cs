using Microsoft.AspNetCore.OutputCaching;

namespace ShopFlow.Api.Extensions;

/// <summary>
/// Output-cache policy for the report endpoints (Handbook §16.1).
/// </summary>
/// <remarks>
/// Why a custom policy? The built-in default policy refuses to cache any request that has an
/// <c>Authorization</c> header (to avoid leaking one user's data to another). Our reports are protected by a role
/// but are identical for every Manager/Admin, so caching them is safe, and we opt in explicitly here.
/// The cache key varies by ALL query-string values, so <c>?year=2025</c> and <c>?year=2026</c> are cached separately.
/// </remarks>
public sealed class ReportsOutputCachePolicy : IOutputCachePolicy
{
    public static readonly ReportsOutputCachePolicy Instance = new();

    private static readonly TimeSpan Lifetime = TimeSpan.FromSeconds(60);

    public ValueTask CacheRequestAsync(OutputCacheContext context, CancellationToken cancellation)
    {
        var isGet = HttpMethods.IsGet(context.HttpContext.Request.Method);

        context.EnableOutputCaching = true;
        context.AllowCacheLookup = isGet;
        context.AllowCacheStorage = isGet;
        context.AllowLocking = true; // only one request recomputes an expired entry (stampede protection, Handbook §16.1)
        context.ResponseExpirationTimeSpan = Lifetime;
        context.CacheVaryByRules.QueryKeys = "*"; // vary by every query-string key

        return ValueTask.CompletedTask;
    }

    public ValueTask ServeFromCacheAsync(OutputCacheContext context, CancellationToken cancellation) => ValueTask.CompletedTask;

    public ValueTask ServeResponseAsync(OutputCacheContext context, CancellationToken cancellation)
    {
        // Only cache successful responses; never store an error page for 60 seconds.
        if (context.HttpContext.Response.StatusCode != StatusCodes.Status200OK)
        {
            context.AllowCacheStorage = false;
        }

        return ValueTask.CompletedTask;
    }
}
