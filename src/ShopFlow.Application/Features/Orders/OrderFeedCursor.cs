using System.Buffers.Text;
using System.Globalization;
using System.Text;

namespace ShopFlow.Application.Features.Orders;

/// <summary>
/// Encodes/decodes the opaque "cursor" string of keyset pagination (Handbook §12.10).
/// </summary>
/// <remarks>
/// The cursor remembers the LAST item the client saw: "{createdAtUtc ticks}|{id}".
/// It is turned into URL-safe Base64 so clients treat it as an opaque token and the server may change the format later.
/// <para><see cref="Base64Url"/> (.NET 9+) uses '-' and '_' instead of '+' and '/' and has no '=' padding,
/// so the value can be placed in a query string without escaping.</para>
/// <para>The cursor is NOT a secret and not signed: a tampered cursor can only change which page of the caller's OWN orders
/// is returned, because the handler always filters by the current customer id (Handbook §13.5).</para>
/// </remarks>
internal static class OrderFeedCursor
{
    public static string Encode(DateTimeOffset createdAtUtc, Guid id)
    {
        // Ticks (a long) keep full precision; formatting dates as text could lose sub-second digits and skip/duplicate rows.
        var text = string.Create(CultureInfo.InvariantCulture, $"{createdAtUtc.UtcTicks}|{id}");
        return Base64Url.EncodeToString(Encoding.UTF8.GetBytes(text));
    }

    public static bool TryDecode(string? cursor, out DateTimeOffset createdAtUtc, out Guid id)
    {
        createdAtUtc = default;
        id = default;

        if (string.IsNullOrWhiteSpace(cursor))
            return false;

        try
        {
            var text = Encoding.UTF8.GetString(Base64Url.DecodeFromChars(cursor));
            var parts = text.Split('|');

            if (parts is [var ticksText, var idText]   // list pattern (Handbook §9.2)
                && long.TryParse(ticksText, NumberStyles.None, CultureInfo.InvariantCulture, out var ticks)
                && ticks <= DateTime.MaxValue.Ticks   // NumberStyles.None already rejects a minus sign
                && Guid.TryParse(idText, out id))
            {
                createdAtUtc = new DateTimeOffset(ticks, TimeSpan.Zero);
                return true;
            }

            return false;
        }
        catch (FormatException)
        {
            // Invalid Base64 → the client sent garbage. Expected bad input, so we report "false", not a 500 (Handbook §8.5).
            return false;
        }
    }
}
