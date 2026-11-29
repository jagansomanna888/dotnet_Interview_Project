using ShopFlow.Domain.Common;

namespace ShopFlow.Domain.ValueObjects;

/// <summary>
/// A validated, normalised email address. Once you hold an <see cref="Email"/>, it is guaranteed valid.
/// </summary>
/// <remarks>
/// <list type="bullet">
/// <item><b>Private constructor + static factory</b>: the only way in is <see cref="Create"/>, which validates.</item>
/// <item><b>Returns Result&lt;Email&gt;</b> instead of throwing: invalid user input is EXPECTED (Handbook §8.5).</item>
/// <item>EF Core stores it as a plain string column using a value converter (Handbook §14.9).</item>
/// </list>
/// </remarks>
public sealed record Email
{
    public string Value { get; }

    private Email(string value) => Value = value;

    public static Result<Email> Create(string? input)
    {
        // Pattern matching with "is" + property pattern (Handbook §9.2).
        if (input is null or { Length: 0 })
            return Error.Validation("Email.Empty", "Email is required.");

        var trimmed = input.Trim().ToLowerInvariant();

        // Simple structural check; real systems confirm by sending an email.
        var at = trimmed.IndexOf('@', StringComparison.Ordinal);
        if (at <= 0 || at != trimmed.LastIndexOf('@') || !trimmed[(at + 1)..].Contains('.', StringComparison.Ordinal))
            return Error.Validation("Email.Invalid", $"'{input}' is not a valid email address.");

        return new Email(trimmed);   // implicit conversion Email -> Result<Email>
    }

    /// <summary>Used by EF Core when reading from the database (value already valid).</summary>
    public static Email FromTrusted(string value) => new(value);

    public override string ToString() => Value;
}
