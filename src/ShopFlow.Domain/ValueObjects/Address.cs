namespace ShopFlow.Domain.ValueObjects;

/// <summary>
/// A shipping address. A <b>positional record</b> (C# 9): the compiler generates the constructor,
/// init-only properties, value equality, <c>ToString</c> and <c>with</c> support (Handbook §9.3).
/// </summary>
/// <remarks>
/// EF Core stores it as columns inside the Orders table using a "complex type",
/// not as a separate table (Handbook §14.9 – owned/complex types).
/// <code>
/// var home = new Address("12 MG Road", "Bengaluru", "KA", "560001", "IN");
/// var office = home with { Line1 = "4th Floor, Tech Park" };   // copy with one change
/// </code>
/// </remarks>
public sealed record Address(string Line1, string City, string State, string PostalCode, string Country);
