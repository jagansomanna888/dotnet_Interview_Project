using System.Buffers.Text;
using System.Text;
using ShopFlow.Application.Features.Orders;

namespace ShopFlow.Application.UnitTests;

/// <summary>
/// Concept: <b>round-trip test</b> – encode then decode must give back the original values – plus tests for
/// bad input, which must return <c>false</c> instead of throwing (Handbook §8.5, §12.10).
/// </summary>
public class OrderFeedCursorTests
{
    [Fact]
    public void EncodeThenTryDecode_ReturnsOriginalValues()
    {
        // Arrange – include sub-second ticks to prove no precision is lost.
        var createdAt = new DateTimeOffset(2026, 1, 15, 10, 30, 45, TimeSpan.Zero).AddTicks(1234567);
        var id = Guid.NewGuid();

        // Act
        var cursor = OrderFeedCursor.Encode(createdAt, id);
        var ok = OrderFeedCursor.TryDecode(cursor, out var decodedAt, out var decodedId);

        // Assert
        Assert.True(ok);
        Assert.Equal(createdAt, decodedAt);
        Assert.Equal(id, decodedId);
    }

    [Fact]
    public void Encode_ProducesUrlSafeText()
    {
        // Act
        var cursor = OrderFeedCursor.Encode(DateTimeOffset.UtcNow, Guid.NewGuid());

        // Assert – safe to put in a query string without escaping: no '+', '/' or '=' padding.
        Assert.DoesNotContain('+', cursor);
        Assert.DoesNotContain('/', cursor);
        Assert.DoesNotContain('=', cursor);
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("   ")]
    [InlineData("!!!not base64!!!")]
    public void TryDecode_MissingOrGarbageInput_ReturnsFalse(string? cursor)
    {
        Assert.False(OrderFeedCursor.TryDecode(cursor, out _, out _));
    }

    [Theory]
    [InlineData("just-one-part")]
    [InlineData("123|not-a-guid")]
    [InlineData("-5|11111111-1111-1111-1111-111111111111")]   // negative ticks are rejected
    [InlineData("abc|11111111-1111-1111-1111-111111111111")]
    public void TryDecode_ValidBase64ButWrongContent_ReturnsFalse(string plainText)
    {
        // Arrange – the text is valid Base64Url, but the content inside is not "ticks|guid".
        var cursor = Base64Url.EncodeToString(Encoding.UTF8.GetBytes(plainText));

        // Act + Assert
        Assert.False(OrderFeedCursor.TryDecode(cursor, out _, out _));
    }
}
