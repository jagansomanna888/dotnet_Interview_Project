using System.Collections;
using System.Text;

namespace ShopFlow.CSharpConcepts.Topics;

/// <summary>
/// Topic 1 - C# fundamentals. Value vs reference types, boxing, strings, constants,
/// nullable values, var/dynamic/object, ref/out/in and equality. Handbook §1.
/// </summary>
public static class Topic01Fundamentals
{
    public static Task RunAsync()
    {
        ValueVsReference();
        Boxing();
        Strings();
        Constants();
        NullableValues();
        VarDynamicObject();
        RefOutIn();
        Equality();
        return Task.CompletedTask;
    }

    // ---------- 1.1 / 1.2 ----------
    private struct PriceStruct { public decimal Amount; }          // value type
    private class PriceClass { public decimal Amount; }            // reference type

    /// <summary>
    /// A value type (int, decimal, struct, enum) holds its data directly; assigning copies the data.
    /// A reference type (class, string, array) holds a pointer to an object; assigning copies the pointer.
    /// Handbook §1.1, §1.2.
    /// </summary>
    private static void ValueVsReference()
    {
        Print.Header("1.1/1.2 Value vs reference types");

        // Stack vs heap (simplified): local value-type variables live in the method's stack frame
        // (or inline inside their containing object). Class instances always live on the managed heap;
        // the local variable on the stack only holds the reference to it. Handbook §1.2.
        int a = 10;
        int b = a;          // copy of the value
        b = 99;
        Console.WriteLine($"a = {a} (unchanged, value type copied), b = {b}");

        var s1 = new PriceStruct { Amount = 100m };
        var s2 = s1;        // whole struct copied
        s2.Amount = 500m;
        Console.WriteLine($"struct: s1 = {s1.Amount}, s2 = {s2.Amount} (independent copies)");

        var c1 = new PriceClass { Amount = 100m };
        var c2 = c1;        // only the reference is copied; one object, two variables
        c2.Amount = 500m;
        Console.WriteLine($"class : c1 = {c1.Amount}, c2 = {c2.Amount} (same object, both see the change)");
    }

    // ---------- 1.3 ----------
    /// <summary>
    /// Boxing wraps a value type in a heap object (when converted to object/interface); unboxing copies it back.
    /// It allocates, so avoid it in hot paths: use generic collections. Handbook §1.3.
    /// </summary>
    private static void Boxing()
    {
        Print.Header("1.3 Boxing / unboxing");

        object boxed = 42;           // BOXING: new heap object holding 42
        int unboxed = (int)boxed;    // UNBOXING: copy back (wrong target type throws InvalidCastException)
        Console.WriteLine($"boxed object = {boxed}, unboxed int = {unboxed}");

        const int count = 1_000_000;

        long before = GC.GetAllocatedBytesForCurrentThread();
        var oldStyle = new ArrayList();                       // stores object -> every Add boxes
        for (int i = 0; i < count; i++) oldStyle.Add(i);
        long boxedBytes = GC.GetAllocatedBytesForCurrentThread() - before;

        before = GC.GetAllocatedBytesForCurrentThread();
        var generic = new List<int>();                        // stores int directly -> no boxing
        for (int i = 0; i < count; i++) generic.Add(i);
        long genericBytes = GC.GetAllocatedBytesForCurrentThread() - before;

        Console.WriteLine($"ArrayList of {count:N0} ints allocated ~{boxedBytes / 1024:N0} KB (boxing)");
        Console.WriteLine($"List<int> of {count:N0} ints allocated ~{genericBytes / 1024:N0} KB (no boxing)");
    }

    // ---------- 1.4 ----------
    /// <summary>
    /// Strings are immutable: every "change" creates a new string. Use StringBuilder when building
    /// text in a loop. Handbook §1.4.
    /// </summary>
    private static void Strings()
    {
        Print.Header("1.4 String immutability and StringBuilder");

        string original = "ORD-1";
        string changed = original.Replace("1", "2");   // returns a NEW string
        Console.WriteLine($"original = {original} (unchanged), changed = {changed}");

        // Each += in a loop allocates a brand new string (O(n^2) copying overall).
        string text = "";
        for (int i = 0; i < 5; i++) text += $"item{i};";
        // StringBuilder keeps one growable buffer and only creates the string once at the end.
        var sb = new StringBuilder();
        for (int i = 0; i < 5; i++) sb.Append("item").Append(i).Append(';');
        Console.WriteLine($"concat: {text}  builder: {sb}  same content: {text == sb.ToString()}");
    }

    // ---------- 1.5 ----------
    private class TaxConfig
    {
        // const: compile-time constant, baked into callers' IL. Only primitives/strings. Implicitly static.
        public const decimal MaxDiscountPercent = 50m;
        // readonly: assigned once, in declaration or constructor -> can differ per instance.
        public readonly DateTime CreatedUtc;
        // static readonly: assigned once per type at runtime (static init); not baked into callers.
        public static readonly string Currency = "INR";

        public TaxConfig() => CreatedUtc = DateTime.UtcNow;
    }

    /// <summary>
    /// const = compile-time value; readonly = set once at run time per instance;
    /// static readonly = set once at run time per type. Handbook §1.5.
    /// </summary>
    private static void Constants()
    {
        Print.Header("1.5 const vs readonly vs static readonly");
        var cfg = new TaxConfig();
        Console.WriteLine($"const {TaxConfig.MaxDiscountPercent}% | static readonly {TaxConfig.Currency} | readonly CreatedUtc set in ctor: {cfg.CreatedUtc:HH:mm:ss}");
        Console.WriteLine("Rule of thumb: changing a const in a library requires recompiling consumers; static readonly does not.");
    }

    // ---------- 1.6 ----------
    /// <summary>
    /// Nullable value types (int?, decimal?) can also be null. ?. short-circuits on null, ?? supplies a
    /// fallback, ??= assigns only when the left side is null. Handbook §1.6.
    /// </summary>
    private static void NullableValues()
    {
        Print.Header("1.6 Nullable value types and ?. ?? ??=");

        decimal? discount = null;                       // Nullable<decimal>
        Console.WriteLine($"discount.HasValue = {discount.HasValue}, GetValueOrDefault = {discount.GetValueOrDefault()}");

        string? customerNote = null;
        int? length = customerNote?.Length;             // ?. -> null instead of NullReferenceException
        Console.WriteLine($"customerNote?.Length = {(length is null ? "null" : length)}");

        string display = customerNote ?? "(no note)";   // ?? fallback
        Console.WriteLine($"?? fallback: {display}");

        customerNote ??= "Gift wrap please";            // assign only if null
        customerNote ??= "ignored, already set";
        Console.WriteLine($"??= result: {customerNote}");
    }

    // ---------- 1.7 ----------
    /// <summary>
    /// var = compiler infers a static type (still strongly typed). object = anything, needs casts.
    /// dynamic = type checked at run time (no compile-time safety). Handbook §1.7.
    /// </summary>
    private static void VarDynamicObject()
    {
        Print.Header("1.7 var vs object vs dynamic");

        var price = 99.5m;                      // compile-time type: decimal
        Console.WriteLine($"var price is {price.GetType().Name}; price.Foo() would NOT compile");

        object o = "Laptop";                    // compile-time type: object
        // o.Length would not compile; we must cast: ((string)o).Length
        Console.WriteLine($"object needs a cast: {((string)o).Length}");

        dynamic d = "Laptop";                   // member lookup happens at run time
        Console.WriteLine($"dynamic d.Length = {d.Length}");
        try
        {
            Console.WriteLine(d.NoSuchMember);  // compiles fine, fails at run time
        }
        catch (Microsoft.CSharp.RuntimeBinder.RuntimeBinderException ex)
        {
            Console.WriteLine($"dynamic error only at run time: {ex.GetType().Name}");
        }
    }

    // ---------- 1.8 ----------
    private static void AddTax(ref decimal price) => price *= 1.18m;                 // read + write the caller's variable
    private static bool TryParseQty(string s, out int qty) => int.TryParse(s, out qty); // must assign before returning
    private static decimal Total(in decimal unit, int qty) => unit * qty;            // read-only reference, avoids copying big structs

    /// <summary>
    /// ref passes a variable by reference (caller must initialise it); out is for extra return values
    /// (callee must assign it); in passes by read-only reference. Handbook §1.8.
    /// </summary>
    private static void RefOutIn()
    {
        Print.Header("1.8 ref / out / in");
        decimal price = 100m;
        AddTax(ref price);
        Console.WriteLine($"ref: price after 18% tax = {price}");

        if (TryParseQty("7", out var qty)) Console.WriteLine($"out: parsed qty = {qty}");
        Console.WriteLine($"in: total = {Total(in price, 3)}");
    }

    // ---------- 1.9 ----------
    private class CustomerClass(string email)
    {
        public string Email { get; } = email;
    }

    // Overriding Equals AND GetHashCode together is the rule: equal objects must have equal hash codes.
    private class CustomerValueEq(string email)
    {
        public string Email { get; } = email;
        public override bool Equals(object? obj) => obj is CustomerValueEq o && o.Email == Email;
        public override int GetHashCode() => Email.GetHashCode();
    }

    private record CustomerRecord(string Email);   // compiler generates value-based Equals/GetHashCode/==

    /// <summary>
    /// == on classes compares references (unless overloaded), Equals can be overridden for value equality,
    /// ReferenceEquals always compares identity. Records get value equality automatically.
    /// Equal objects MUST produce equal hash codes or Dictionary/HashSet break. Handbook §1.9.
    /// </summary>
    private static void Equality()
    {
        Print.Header("1.9 ==, Equals, ReferenceEquals, GetHashCode");

        var c1 = new CustomerClass("a@shop.com");
        var c2 = new CustomerClass("a@shop.com");
        Console.WriteLine($"class : == {c1 == c2}, Equals {c1.Equals(c2)}, ReferenceEquals {ReferenceEquals(c1, c2)}");

        var v1 = new CustomerValueEq("a@shop.com");
        var v2 = new CustomerValueEq("a@shop.com");
        Console.WriteLine($"custom: == {v1 == v2}, Equals {v1.Equals(v2)}, hash equal {v1.GetHashCode() == v2.GetHashCode()}");

        var r1 = new CustomerRecord("a@shop.com");
        var r2 = new CustomerRecord("a@shop.com");
        Console.WriteLine($"record: == {r1 == r2}, Equals {r1.Equals(r2)}, ReferenceEquals {ReferenceEquals(r1, r2)}, hash equal {r1.GetHashCode() == r2.GetHashCode()}");

        // Strings overload == to compare content, even though string is a reference type.
        string s1 = new string("abc".ToCharArray()), s2 = "abc";
        Console.WriteLine($"string: == {s1 == s2}, ReferenceEquals {ReferenceEquals(s1, s2)}");

        // Practical consequence: a HashSet of classes without Equals/GetHashCode holds duplicates.
        Console.WriteLine($"HashSet of 2 equal plain classes: {new HashSet<CustomerClass> { c1, c2 }.Count} items; of records: {new HashSet<CustomerRecord> { r1, r2 }.Count} item");
    }
}
