namespace ShopFlow.CSharpConcepts.Topics;

/// <summary>
/// Topic 2 - Object-oriented programming. class/struct/record, four pillars, abstract vs interface,
/// overloading vs overriding, virtual/override/new/sealed, statics, access modifiers, composition. Handbook §2.
/// </summary>
public static class Topic02Oop
{
    public static Task RunAsync()
    {
        ClassStructRecord();
        FourPillars();
        AbstractVsInterface();
        OverloadVsOverride();
        VirtualOverrideNew();
        StaticMembers();
        AccessModifiers();
        Composition();
        return Task.CompletedTask;
    }

    // ---------- 2.1 ----------
    private class MoneyClass { public decimal Amount { get; set; } }
    private struct MoneyStruct { public decimal Amount { get; set; } }
    private record ProductRecord(string Sku, decimal Price);
    private readonly record struct PointRecordStruct(decimal Amount, string Currency);

    /// <summary>
    /// class = reference type, can inherit. struct = value type, copied, no inheritance (small data only).
    /// record = reference type with value equality, ToString and non-destructive mutation via 'with'.
    /// record struct = the same idea as a value type. Handbook §2.1.
    /// </summary>
    private static void ClassStructRecord()
    {
        Print.Header("2.1 class vs struct vs record");

        var c1 = new MoneyClass { Amount = 10 }; var c2 = c1; c2.Amount = 20;
        var s1 = new MoneyStruct { Amount = 10 }; var s2 = s1; s2.Amount = 20;
        Console.WriteLine($"class  : c1={c1.Amount} c2={c2.Amount} (shared reference)");
        Console.WriteLine($"struct : s1={s1.Amount} s2={s2.Amount} (copied)");

        var p1 = new ProductRecord("SKU-1", 100m);
        var p2 = p1 with { Price = 120m };      // 'with' copies p1 and changes one property; p1 is untouched
        Console.WriteLine($"record : {p1} -> {p2}; equal to a fresh copy? {p1 == new ProductRecord("SKU-1", 100m)}");

        var m1 = new PointRecordStruct(5m, "INR");
        var m2 = m1 with { Currency = "USD" };
        Console.WriteLine($"record struct: {m1} / {m2} (value type with value equality)");
    }

    // ---------- 2.2 ----------
    private class BankLikeAccount   // Encapsulation: hide state, expose behaviour
    {
        private decimal _balance;                       // hidden field
        public decimal Balance => _balance;             // read-only view
        public void Deposit(decimal amount)
        {
            ArgumentOutOfRangeException.ThrowIfNegativeOrZero(amount);   // protects the invariant
            _balance += amount;
        }
    }

    private abstract class Notification                // Abstraction: callers only know "Send"
    {
        public abstract string Send(string to);
    }
    private class EmailNotification : Notification      // Inheritance: reuse + specialise
    {
        public override string Send(string to) => $"email to {to}";
    }
    private class SmsNotification : Notification
    {
        public override string Send(string to) => $"sms to {to}";
    }

    /// <summary>
    /// Encapsulation (hide state, protect invariants), abstraction (expose only what callers need),
    /// inheritance (reuse and specialise), polymorphism (same call, different behaviour). Handbook §2.2.
    /// </summary>
    private static void FourPillars()
    {
        Print.Header("2.2 Four pillars");
        var acc = new BankLikeAccount();
        acc.Deposit(500);
        try { acc.Deposit(-1); } catch (ArgumentOutOfRangeException) { Console.WriteLine("Encapsulation: invalid deposit rejected, balance stays " + acc.Balance); }

        // Polymorphism: one loop, the runtime type decides which Send runs.
        foreach (Notification n in new Notification[] { new EmailNotification(), new SmsNotification() })
            Console.WriteLine($"Polymorphism: {n.Send("customer@shopflow.local")}");
    }

    // ---------- 2.3 ----------
    private abstract class PaymentBase
    {
        public decimal Fee { get; protected set; }             // abstract classes can hold state
        protected PaymentBase(decimal fee) => Fee = fee;       // and constructors
        public abstract string Pay(decimal amount);            // must be overridden
        public string Describe() => $"fee {Fee}";              // shared concrete code
    }
    private interface IRefundable
    {
        string Refund(decimal amount);
        // Default interface method (C# 8): lets you add members to an interface without breaking implementers.
        string RefundPolicy() => "Refund within 7 days";
    }
    private class CardPayment() : PaymentBase(2m), IRefundable
    {
        public override string Pay(decimal amount) => $"card paid {amount}";
        public string Refund(decimal amount) => $"card refund {amount}";
    }

    /// <summary>
    /// Abstract class: shared state/code + single inheritance ("is-a"). Interface: a contract with no state,
    /// many per class ("can-do"); may have default methods. Handbook §2.3.
    /// </summary>
    private static void AbstractVsInterface()
    {
        Print.Header("2.3 Abstract class vs interface");
        var p = new CardPayment();
        Console.WriteLine($"{p.Pay(100)}, {p.Describe()}, {p.Refund(40)}");
        IRefundable r = p;   // default members are only visible through the interface type
        Console.WriteLine($"default interface method: {r.RefundPolicy()}");
    }

    // ---------- 2.4 ----------
    private class PriceCalc
    {
        // OVERLOADING: same name, different parameters, chosen at COMPILE time.
        public decimal Total(decimal price) => price;
        public decimal Total(decimal price, int qty) => price * qty;
        public decimal Total(decimal price, int qty, decimal discountPercent) => price * qty * (1 - discountPercent / 100);
        public virtual string Label() => "base";
    }
    private class FestivePriceCalc : PriceCalc
    {
        // OVERRIDING: same signature in a derived class, chosen at RUN time.
        public override string Label() => "festive";
    }

    /// <summary>
    /// Overloading = several methods with the same name and different parameters (compile-time binding).
    /// Overriding = a derived class replaces a virtual method (run-time binding). Handbook §2.4.
    /// </summary>
    private static void OverloadVsOverride()
    {
        Print.Header("2.4 Overloading vs overriding");
        var c = new PriceCalc();
        Console.WriteLine($"Overloads: {c.Total(100)}, {c.Total(100, 2)}, {c.Total(100, 2, 10)}");
        PriceCalc f = new FestivePriceCalc();
        Console.WriteLine($"Override: variable type PriceCalc, object FestivePriceCalc -> Label() = {f.Label()}");
    }

    // ---------- 2.5 ----------
    private class A
    {
        public virtual string WhoAmI() => "A.WhoAmI";
        public string Hidden() => "A.Hidden";
    }
    private class B : A
    {
        public override string WhoAmI() => "B.WhoAmI (override)";   // replaces A's behaviour
        public new string Hidden() => "B.Hidden (new)";             // HIDES, does not replace
    }
    private class C : B
    {
        public sealed override string WhoAmI() => "C.WhoAmI (sealed)";   // no class below C may override this again
    }

    /// <summary>
    /// virtual = can be overridden; override = replaces it (polymorphic); new = hides the base member
    /// (the variable's compile-time type decides); sealed = stops further overriding/inheriting. Handbook §2.5.
    /// </summary>
    private static void VirtualOverrideNew()
    {
        Print.Header("2.5 virtual / override / new / sealed  (A obj = new B())");
        A obj = new B();
        Console.WriteLine($"obj.WhoAmI() -> {obj.WhoAmI()}   (override: runtime type B wins)");
        Console.WriteLine($"obj.Hidden() -> {obj.Hidden()}   (new: variable type A wins!)");
        Console.WriteLine($"((B)obj).Hidden() -> {((B)obj).Hidden()}");
        A sealedObj = new C();
        Console.WriteLine($"sealed: {sealedObj.WhoAmI()}");
    }

    // ---------- 2.6 ----------
    private static class Money     // static class: cannot be instantiated or inherited; only static members
    {
        public static readonly string DefaultCurrency;
        public static int ConversionsDone;
        // Static constructor: runs once, automatically, before first use of the type; no parameters, no access modifier.
        static Money()
        {
            DefaultCurrency = "INR";
            Console.WriteLine("  (static constructor of Money ran - once only)");
        }
        public static decimal ToUsd(decimal inr) { ConversionsDone++; return inr / 83m; }
    }

    /// <summary>
    /// Static members belong to the type, not to an instance. A static constructor initialises them once,
    /// lazily, thread-safely. Static mutable state is shared everywhere - use with care. Handbook §2.6.
    /// </summary>
    private static void StaticMembers()
    {
        Print.Header("2.6 Static class and static constructor");
        Console.WriteLine("About to touch Money for the first time...");
        Console.WriteLine($"Default currency {Money.DefaultCurrency}; 8300 INR = {Money.ToUsd(8300):0.##} USD; conversions so far {Money.ConversionsDone}");
        _ = Money.ToUsd(1);
        Console.WriteLine($"Second use: conversions {Money.ConversionsDone} (no second static ctor message)");
    }

    // ---------- 2.7 ----------
    private class Access
    {
        public string Pub = "public: everyone";
        internal string Int = "internal: same assembly";
        protected string Prot = "protected: this class + derived (any assembly)";
        private protected string PrivProt = "private protected: derived classes in the SAME assembly only";
        protected internal string ProtInt = "protected internal: derived OR same assembly";
        private string _priv = "private: this class only";
        public string ShowPrivate() => _priv;
    }
    private class AccessChild : Access
    {
        public string Peek() => $"{Prot} | {PrivProt} | {ProtInt}";   // _priv is NOT accessible here
    }

    /// <summary>
    /// public, internal, protected, private, protected internal (either), private protected (both
    /// derived AND same assembly). Default is the most restrictive that makes sense. Handbook §2.7.
    /// </summary>
    private static void AccessModifiers()
    {
        Print.Header("2.7 Access modifiers");
        var child = new AccessChild();
        Console.WriteLine(child.Pub);
        Console.WriteLine(child.Int);
        Console.WriteLine($"Derived class sees -> {child.Peek()}");
        Console.WriteLine(child.ShowPrivate());
    }

    // ---------- 2.8 ----------
    // Inheritance version (fragile): an order "is a" logger? No - it just wants to log.
    // Composition version: Order HAS a logger and a price calculator that can be swapped.
    private interface IOrderLogger { void Log(string m); }
    private class ConsoleLogger : IOrderLogger { public void Log(string m) => Console.WriteLine($"  [log] {m}"); }
    private class OrderService(IOrderLogger logger, Func<decimal, decimal> discount)
    {
        public decimal Place(decimal subtotal)
        {
            var total = discount(subtotal);
            logger.Log($"order placed: subtotal {subtotal}, total {total}");
            return total;
        }
    }

    /// <summary>
    /// Prefer composition ("has-a": inject collaborators) over inheritance ("is-a": locks you into a hierarchy).
    /// Behaviour can be swapped without new subclasses and is easy to test. Handbook §2.8.
    /// </summary>
    private static void Composition()
    {
        Print.Header("2.8 Composition over inheritance");
        var festive = new OrderService(new ConsoleLogger(), s => s * 0.9m);
        var regular = new OrderService(new ConsoleLogger(), s => s);
        Console.WriteLine($"festive total {festive.Place(1000)}, regular total {regular.Place(1000)}");
    }
}
