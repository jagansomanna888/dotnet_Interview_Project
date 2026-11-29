using ShopFlow.Application.Abstractions.Services;
using ShopFlow.Application.Common;

namespace ShopFlow.Application.Features.Products;

/// <summary>
/// Small helper shared by the handlers that read or invalidate cached products.
/// </summary>
internal static class ProductCache
{
    /// <summary>Cache-aside invalidation: after a write, delete the cached copy so the next read loads fresh data (Handbook §16.1).</summary>
    public static async Task InvalidateAsync(ICacheService cache, Guid productId, CancellationToken cancellationToken) =>
        await cache.RemoveAsync(CacheKeys.Product(productId), cancellationToken);

    /// <summary>
    /// Decodes the Base64 RowVersion the client sent back. SQL Server's <c>rowversion</c> is always exactly 8 bytes.
    /// Returns false for anything that is not valid Base64 of 8 bytes. No exception is used for this EXPECTED bad input
    /// (Handbook §8.5): <c>TryXxx</c> methods are the standard way.
    /// </summary>
    public static bool TryDecodeRowVersion(string base64, out byte[] rowVersion)
    {
        Span<byte> buffer = stackalloc byte[16];   // small, short-lived buffer on the stack, no heap allocation (Handbook §1.2, §7.6)
        if (Convert.TryFromBase64String(base64, buffer, out var written) && written == 8)
        {
            rowVersion = buffer[..written].ToArray();
            return true;
        }

        rowVersion = [];
        return false;
    }
}
