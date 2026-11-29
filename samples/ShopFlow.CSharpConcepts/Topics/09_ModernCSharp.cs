// Handbook §9.7 - global usings: a `global using X;` in ANY file makes X available in every file of the project.
// ImplicitUsings (set in Directory.Build.props) generates those for System, System.Linq, System.Threading.Tasks etc.
// File-scoped namespace (below, no braces) saves one indentation level for the whole file.
namespace ShopFlow.CSharpConcepts.Topics;

/// <summary>
/// Topic 9 - Modern C# (C# 8 to 14). Handbook §9.
/// </summary>
public static class Topic09ModernCSharp
{
    public static Task RunAsync()
    {
        NullableReferenceTypes();
        PatternMatching();
        RecordsInitWith();
        RequiredMembers();
        PrimaryConstructors();
        CollectionExpressions();
        RawStrings();
        FieldKeyword();
        ExtensionMembers();
        return Task.CompletedTask;
    }

    private static string? FindNickname(string customer) => customer == "Asha" ? "A" : null;

    /// <summary>
    /// With nullable reference types enabled, string means "never null" and string? means "may be null".
    /// The compiler warns where you might dereference null. It is a compile-time aid only: nothing stops a
    /// null at run time, e.g. from JSON. Handbook §9.1.
    /// </summary>
    private static void NullableReferenceTypes()
    {
        Print.Header("9.1 Nullable reference types");
        string? nick = FindNickname("Ravi");
        // Console.WriteLine(nick.Length);        // compiler warning CS8602: possible null dereference
        if (nick is not null) Console.WriteLine(nick.Length);   // after the check the compiler knows it is non-null
        Console.WriteLine($"nick is {(nick is null ? "null (compiler forced us to handle it)" : nick)}");
        string name = null!;                       // '!' = "trust me, not null" - suppresses the warning; use sparingly
        Console.WriteLine($"null-forgiving operator suppresses warnings only (name is really {(name is null ? "null" : name)})");
    }

    private abstract record Payment;
    private record CardPayment(string Last4, decimal Amount) : Payment;
    private record UpiPayment(string Handle, decimal Amount) : Payment;
    private record CodPayment(decimal Amount) : Payment;
    private record OrderInfo(string Status, decimal Total, string Region);

    private static string Describe(Payment p) => p switch      // switch expression: returns a value, compiler checks exhaustiveness
    {
        CardPayment { Amount: > 100000 } => "large card payment: needs review",   // property + relational pattern
        CardPayment c => $"card ending {c.Last4}",                                  // type pattern
        UpiPayment { Handle: var h } => $"UPI {h}",
        CodPayment => "cash on delivery",
        _ => "unknown"
    };

    private static string Shipping(decimal total) => total switch
    {
        < 500 => "paid shipping",
        >= 500 and < 2000 => "standard free shipping",     // logical 'and' pattern
        _ => "express free shipping"
    };

    private static string Classify(OrderInfo o) => o switch
    {
        { Status: "Cancelled" or "Refunded" } => "closed",                // 'or' pattern
        { Status: "Paid", Region: "South" or "North", Total: >= 1000 } => "priority fulfilment",
        { Status: not "Paid" } => "waiting for payment",
        _ => "normal"
    };

    /// <summary>
    /// Pattern matching tests the shape of a value: type, property, relational (&lt; &gt;), logical (and/or/not)
    /// and list patterns ([first, .., last]). Switch expressions return a value instead of running statements.
    /// Handbook §9.2.
    /// </summary>
    private static void PatternMatching()
    {
        Print.Header("9.2 Pattern matching and switch expressions");
        foreach (Payment p in new Payment[] { new CardPayment("4242", 500), new CardPayment("1111", 250000), new UpiPayment("asha@upi", 90), new CodPayment(300) })
            Console.WriteLine($"  {Describe(p)}");
        Console.WriteLine($"Shipping: 300 -> {Shipping(300)}, 1200 -> {Shipping(1200)}, 5000 -> {Shipping(5000)}");
        Console.WriteLine($"Property patterns: {Classify(new("Paid", 1500, "South"))}, {Classify(new("Refunded", 10, "East"))}, {Classify(new("Created", 10, "East"))}");

        // List patterns (C# 11)
        int[] qty = [1, 2, 3, 9];
        string text = qty switch
        {
            [] => "empty",
            [var only] => $"one item {only}",
            [var first, .., var last] => $"first {first}, last {last}"   // '..' slice pattern matches anything in between
        };
        Console.WriteLine($"List pattern on [1,2,3,9]: {text}");
        if (qty is [1, 2, ..]) Console.WriteLine("Starts with 1, 2");

        object o = 42;
        if (o is int n and > 10) Console.WriteLine($"is-pattern with declaration: {n}");
    }

    private record Address(string City, string Pin);
    private record Customer(string Name, Address Address)
    {
        public string Tier { get; init; } = "Standard";   // init: settable only during object initialisation, then immutable
    }

    /// <summary>
    /// record = immutable-by-convention data type with value equality and ToString. 'init' properties can
    /// only be set while constructing. 'with' makes a modified copy (shallow: nested reference objects are
    /// shared). Handbook §9.3.
    /// </summary>
    private static void RecordsInitWith()
    {
        Print.Header("9.3 records, init, with");
        var c1 = new Customer("Asha", new Address("Mysore", "570001")) { Tier = "Gold" };
        // c1.Tier = "Silver";   // compile error: init-only
        var c2 = c1 with { Name = "Asha K" };
        Console.WriteLine($"c1 = {c1}");
        Console.WriteLine($"c2 = {c2}");
        Console.WriteLine($"Shallow copy: same Address object? {ReferenceEquals(c1.Address, c2.Address)}");
    }

    private class CreateOrderRequest
    {
        public required string CustomerEmail { get; init; }   // compiler FORCES callers to set it
        public required int ProductId { get; init; }
        public int Quantity { get; init; } = 1;
    }

    /// <summary>required members: the compiler refuses to create the object unless they are set. Handbook §9.4.</summary>
    private static void RequiredMembers()
    {
        Print.Header("9.4 required members");
        var req = new CreateOrderRequest { CustomerEmail = "a@shop.com", ProductId = 7 };
        // var bad = new CreateOrderRequest { ProductId = 7 };   // compile error CS9035: CustomerEmail is required
        Console.WriteLine($"Request for product {req.ProductId} by {req.CustomerEmail}, qty {req.Quantity}");
    }

    // Primary constructor (C# 12) on a class: parameters are in scope throughout the class body.
    private class DiscountService(decimal percent, TimeProvider clock)
    {
        private readonly decimal _percent = percent;                          // copy to a readonly field if you want immutability
        public string Apply(decimal subtotal) => $"{subtotal - subtotal * _percent / 100} (priced at {clock.GetUtcNow():HH:mm} UTC)";
    }

    /// <summary>
    /// Primary constructors put constructor parameters right after the type name. Great for DI classes:
    /// no field + assignment boilerplate. (Records already did this for properties.) Handbook §9.5.
    /// </summary>
    private static void PrimaryConstructors()
    {
        Print.Header("9.5 Primary constructors");
        Console.WriteLine($"Result: {new DiscountService(10, TimeProvider.System).Apply(2000)}");
    }

    /// <summary>Collection expressions: [a, b, ..other] creates arrays, lists, spans etc. depending on the target type. Handbook §9.6.</summary>
    private static void CollectionExpressions()
    {
        Print.Header("9.6 Collection expressions and spread");
        int[] weekday = [100, 200];
        List<int> weekend = [300, 400];
        int[] all = [..weekday, ..weekend, 500];            // spread '..' inlines another collection
        IReadOnlyList<string> empty = [];
        Console.WriteLine($"Combined prices: [{string.Join(", ", all)}], empty list count {empty.Count}");
    }

    /// <summary>Raw string literals (""" ... """): no escaping of quotes/backslashes, multi-line, great for JSON and SQL. Handbook §9.7.</summary>
    private static void RawStrings()
    {
        Print.Header("9.7 Raw string literals");
        string sku = "SKU-7";
        string json = $$"""
            {
              "sku": "{{sku}}",
              "note": "quotes and \backslashes need no escaping"
            }
            """;   // $$ means interpolation holes are written {{ }}, so single { } in JSON stay literal
        Console.WriteLine(json);
    }

    // C# 14 'field' keyword: inside an accessor, 'field' is the compiler-generated backing field,
    // so you can add logic without declaring a private field yourself.
    private class ProductModel
    {
        public string Name
        {
            get;
            set => field = value?.Trim() ?? throw new ArgumentNullException(nameof(value));
        } = "";
        public decimal Price
        {
            get;
            set => field = value < 0 ? throw new ArgumentOutOfRangeException(nameof(value)) : value;
        }
    }

    /// <summary>The C# 14 'field' keyword: custom setter logic without a manual backing field. Handbook §9.7.</summary>
    private static void FieldKeyword()
    {
        Print.Header("9.7 C# 14 field keyword");
        var p = new ProductModel { Name = "  Keyboard  ", Price = 499 };
        Console.WriteLine($"Name stored trimmed: '{p.Name}'");
        try { p.Price = -1; } catch (ArgumentOutOfRangeException) { Console.WriteLine("Negative price rejected by the setter that uses 'field'"); }
        // Also in §9.7: top-level statements (see Program.cs - no Main method), file-scoped namespaces and global
        // usings (see the comments at the top of this file).
    }

    /// <summary>
    /// C# 14 extension members: 'extension(string s) { ... }' blocks can add extension PROPERTIES as well as
    /// methods. Handbook §9.7.
    /// </summary>
    private static void ExtensionMembers()
    {
        Print.Header("9.7 C# 14 extension members");
        Console.WriteLine($"\"SKU-7\".IsSku = {"SKU-7".IsSku}, \"hello\".IsSku = {"hello".IsSku}, \"sku-9\".Normalised = {"sku-9".Normalised()}");
    }
}

// Extension members (C# 14): a property-style extension on string.
internal static class StringExtensions
{
    extension(string value)
    {
        public bool IsSku => value.StartsWith("SKU-", StringComparison.Ordinal);
        public string Normalised() => value.Trim().ToUpperInvariant();
    }
}
