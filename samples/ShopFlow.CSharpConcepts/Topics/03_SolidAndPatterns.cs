namespace ShopFlow.CSharpConcepts.Topics;

/// <summary>
/// Topic 3 - SOLID principles and common design patterns (Singleton, Factory, Strategy, Decorator,
/// Observer, Adapter, Builder). Handbook §3.
/// </summary>
public static class Topic03SolidAndPatterns
{
    public static Task RunAsync()
    {
        Solid();
        Singleton();
        Factory();
        Strategy();
        Decorator();
        Observer();
        Adapter();
        Builder();
        return Task.CompletedTask;
    }

    // =====================================================================
    // 3.1 SOLID
    // =====================================================================

    // --- S: Single Responsibility ---
    // BEFORE: one class validates, calculates AND saves -> three reasons to change.
    private class OrderGodClass
    {
        public void Process(decimal total) { /* validate */ /* calculate tax */ /* save to DB */ }
    }
    // AFTER: one reason to change each.
    private class OrderValidator { public bool IsValid(decimal total) => total > 0; }
    private class TaxCalculator { public decimal Tax(decimal total) => total * 0.18m; }

    // --- O: Open/Closed ---
    // BEFORE: adding a customer type means editing this switch (modifying tested code).
    private static decimal DiscountBefore(string type, decimal t) => type switch { "gold" => t * 0.1m, "silver" => t * 0.05m, _ => 0 };
    // AFTER: add a new class, do not touch existing ones.
    private interface IDiscountRule { decimal Discount(decimal t); }
    private class GoldRule : IDiscountRule { public decimal Discount(decimal t) => t * 0.1m; }
    private class SilverRule : IDiscountRule { public decimal Discount(decimal t) => t * 0.05m; }

    // --- L: Liskov Substitution ---
    // BEFORE: a subclass that breaks the base class's promise.
    private class PaymentBefore { public virtual string Pay(decimal a) => "paid"; }
    private class CodPaymentBroken : PaymentBefore { public override string Pay(decimal a) => throw new NotSupportedException(); } // callers of the base type now crash
    // AFTER: only give the capability to types that truly support it.
    private interface IOnlinePayable { string Pay(decimal a); }
    private class CardPay : IOnlinePayable { public string Pay(decimal a) => $"card {a}"; }
    // Cash on delivery simply does not implement IOnlinePayable.

    // --- I: Interface Segregation ---
    // BEFORE: fat interface forces every implementer to support everything.
    private interface IOrderRepositoryFat { void Add(); void Delete(); void BulkImport(); void Export(); }
    // AFTER: small, focused interfaces; clients depend only on what they use.
    private interface IOrderReader { string Get(int id); }
    private interface IOrderWriter { void Add(string order); }
    private class InMemoryOrders : IOrderReader, IOrderWriter
    {
        private readonly List<string> _items = [];
        public string Get(int id) => _items[id];
        public void Add(string order) => _items.Add(order);
    }

    // --- D: Dependency Inversion ---
    // BEFORE: high-level class creates the low-level one itself (hard to test/replace).
    private class SmtpSender { public string Send(string m) => "smtp: " + m; }
    private class ConfirmationBefore { private readonly SmtpSender _s = new(); public string Run() => _s.Send("order placed"); }
    // AFTER: depend on an abstraction, supplied from outside (this is what DI containers automate).
    private interface IMessageSender { string Send(string m); }
    private class SmtpMessageSender : IMessageSender { public string Send(string m) => "smtp: " + m; }
    private class FakeMessageSender : IMessageSender { public string Send(string m) => "fake: " + m; }
    private class ConfirmationAfter(IMessageSender sender) { public string Run() => sender.Send("order placed"); }

    /// <summary>
    /// SOLID: Single responsibility, Open/closed, Liskov substitution, Interface segregation,
    /// Dependency inversion. Each is shown as a tiny before/after. Handbook §3.1.
    /// </summary>
    private static void Solid()
    {
        Print.Header("3.1 SOLID");
        var v = new OrderValidator(); var t = new TaxCalculator();
        Console.WriteLine($"S: validator and tax are separate classes -> valid={v.IsValid(100)}, tax={t.Tax(100)}");

        IDiscountRule[] rules = [new GoldRule(), new SilverRule()];
        Console.WriteLine($"O: before (switch) gold={DiscountBefore("gold", 1000)}; after (new rule classes) gold={rules[0].Discount(1000)}, silver={rules[1].Discount(1000)}");

        try { new CodPaymentBroken().Pay(10); } catch (NotSupportedException) { Console.WriteLine("L: BEFORE - subclass broke the base contract (NotSupportedException)"); }
        Console.WriteLine($"L: AFTER - {new CardPay().Pay(10)} (only online payers implement IOnlinePayable)");

        var store = new InMemoryOrders(); IOrderWriter w = store; IOrderReader r = store; w.Add("ORD-1");
        Console.WriteLine($"I: a read-only consumer only sees IOrderReader -> {r.Get(0)}");

        Console.WriteLine($"D: before '{new ConfirmationBefore().Run()}' (hard-wired), after '{new ConfirmationAfter(new FakeMessageSender()).Run()}' (injected fake, easy to unit test)");
    }

    // =====================================================================
    // 3.2 Singleton
    // =====================================================================
    private sealed class PricingCache
    {
        // Lazy<T>: created on first access, thread-safe by default.
        private static readonly Lazy<PricingCache> _instance = new(() => new PricingCache());
        public static PricingCache Instance => _instance.Value;
        public static int InstancesCreated;
        private PricingCache() { InstancesCreated++; }   // private ctor: nobody else can create one
    }

    /// <summary>
    /// Singleton = exactly one instance for the whole app. Lazy&lt;T&gt; gives lazy, thread-safe creation.
    /// In ASP.NET Core prefer services.AddSingleton&lt;T&gt;() over a hand-written static (easier to test).
    /// Handbook §3.2.
    /// </summary>
    private static void Singleton()
    {
        Print.Header("3.2 Singleton with Lazy<T>");
        var a = PricingCache.Instance; var b = PricingCache.Instance;
        Console.WriteLine($"Same instance: {ReferenceEquals(a, b)}, constructor ran {PricingCache.InstancesCreated} time(s)");
    }

    // =====================================================================
    // 3.3 Factory
    // =====================================================================
    private interface IShippingMethod { string Name { get; } decimal Cost(decimal weightKg); }
    private class Standard : IShippingMethod { public string Name => "Standard"; public decimal Cost(decimal w) => 40 + w * 5; }
    private class Express : IShippingMethod { public string Name => "Express"; public decimal Cost(decimal w) => 120 + w * 10; }
    private static class ShippingFactory
    {
        public static IShippingMethod Create(string kind) => kind.ToLowerInvariant() switch
        {
            "standard" => new Standard(),
            "express" => new Express(),
            _ => throw new ArgumentException($"Unknown shipping method '{kind}'")
        };
    }

    /// <summary>
    /// Factory = one place that decides which concrete class to create, so callers depend only on the interface.
    /// Handbook §3.3.
    /// </summary>
    private static void Factory()
    {
        Print.Header("3.3 Factory");
        foreach (var kind in new[] { "standard", "express" })
        {
            var m = ShippingFactory.Create(kind);
            Console.WriteLine($"{m.Name} shipping for 2 kg costs {m.Cost(2)}");
        }
    }

    // =====================================================================
    // 3.4 Strategy
    // =====================================================================
    private interface IDiscountStrategy { decimal Apply(decimal subtotal); }
    private class PercentDiscount(decimal percent) : IDiscountStrategy { public decimal Apply(decimal s) => s - s * percent / 100; }
    private class FlatDiscount(decimal amount) : IDiscountStrategy { public decimal Apply(decimal s) => s >= 1000 ? s - amount : s; }

    /// <summary>
    /// Strategy = put each interchangeable algorithm behind one interface and pick one at run time
    /// (ShopFlow: FESTIVE10 percent vs FLAT100). With DI you can register several and resolve by key
    /// (keyed services). Handbook §3.4.
    /// </summary>
    private static void Strategy()
    {
        Print.Header("3.4 Strategy");
        var strategies = new Dictionary<string, IDiscountStrategy>
        {
            ["FESTIVE10"] = new PercentDiscount(10),
            ["FLAT100"] = new FlatDiscount(100)
        };
        foreach (var (code, s) in strategies)
            Console.WriteLine($"{code}: subtotal 1500 -> {s.Apply(1500)}");
    }

    // =====================================================================
    // 3.6 Decorator
    // =====================================================================
    private interface IProductPriceService { decimal GetPrice(string sku); }
    private class DbPriceService : IProductPriceService
    {
        public int Calls;
        public decimal GetPrice(string sku) { Calls++; return 499m; }
    }
    // Decorator: same interface, wraps another instance, adds behaviour (caching) without changing the original.
    private class CachedPriceService(IProductPriceService inner) : IProductPriceService
    {
        private readonly Dictionary<string, decimal> _cache = [];
        public decimal GetPrice(string sku)
        {
            if (_cache.TryGetValue(sku, out var hit)) return hit;
            return _cache[sku] = inner.GetPrice(sku);
        }
    }

    /// <summary>
    /// Decorator = wrap an object with another that implements the same interface to add behaviour
    /// (caching, logging, retry) without modifying the original. Handbook §3.6.
    /// </summary>
    private static void Decorator()
    {
        Print.Header("3.6 Decorator");
        var db = new DbPriceService();
        IProductPriceService svc = new CachedPriceService(db);
        svc.GetPrice("SKU-1"); svc.GetPrice("SKU-1"); svc.GetPrice("SKU-1");
        Console.WriteLine($"3 lookups through the caching decorator -> inner service called {db.Calls} time(s)");
    }

    // =====================================================================
    // 3.7 Observer (events)
    // =====================================================================
    private class OrderPlacedEventArgs(string orderNumber) : EventArgs { public string OrderNumber { get; } = orderNumber; }
    private class OrderPublisher
    {
        public event EventHandler<OrderPlacedEventArgs>? OrderPlaced;   // publisher knows nothing about subscribers
        public void Place(string number) => OrderPlaced?.Invoke(this, new OrderPlacedEventArgs(number));
    }

    /// <summary>
    /// Observer = a publisher raises an event; any number of subscribers react without the publisher
    /// knowing them. C# implements it with events. Handbook §3.7.
    /// </summary>
    private static void Observer()
    {
        Print.Header("3.7 Observer via events");
        var pub = new OrderPublisher();
        pub.OrderPlaced += (_, e) => Console.WriteLine($"  email service: confirmation for {e.OrderNumber}");
        pub.OrderPlaced += (_, e) => Console.WriteLine($"  stock service: reserve items for {e.OrderNumber}");
        pub.Place("ORD-2026-00001");
    }

    // =====================================================================
    // 3.7 Adapter
    // =====================================================================
    private class LegacyCurrencyApi { public double ConvertInrToUsdDouble(double inr) => inr / 83.0; }
    private interface IExchangeRateClient { decimal ToUsd(decimal inr); }
    // Adapter: makes the legacy API look like the interface our code expects.
    private class LegacyAdapter(LegacyCurrencyApi legacy) : IExchangeRateClient
    {
        public decimal ToUsd(decimal inr) => Math.Round((decimal)legacy.ConvertInrToUsdDouble((double)inr), 2);
    }

    /// <summary>
    /// Adapter = a thin wrapper that translates one interface (often a third-party or legacy one) into
    /// the interface your code expects. Handbook §3.7.
    /// </summary>
    private static void Adapter()
    {
        Print.Header("3.7 Adapter");
        IExchangeRateClient client = new LegacyAdapter(new LegacyCurrencyApi());
        Console.WriteLine($"8300 INR = {client.ToUsd(8300)} USD (legacy double API hidden behind decimal interface)");
    }

    // =====================================================================
    // 3.7 Builder
    // =====================================================================
    private record OrderSummary(string Customer, IReadOnlyList<string> Items, string? Coupon, bool GiftWrap);
    private class OrderBuilder
    {
        private string _customer = "";
        private readonly List<string> _items = [];
        private string? _coupon;
        private bool _gift;
        public OrderBuilder ForCustomer(string c) { _customer = c; return this; }   // returning 'this' enables chaining
        public OrderBuilder AddItem(string i) { _items.Add(i); return this; }
        public OrderBuilder WithCoupon(string c) { _coupon = c; return this; }
        public OrderBuilder GiftWrapped() { _gift = true; return this; }
        public OrderSummary Build() => string.IsNullOrEmpty(_customer) || _items.Count == 0
            ? throw new InvalidOperationException("Customer and at least one item are required")
            : new OrderSummary(_customer, _items.ToList(), _coupon, _gift);
    }

    /// <summary>
    /// Builder = construct a complex object step by step with a fluent API and validate once in Build().
    /// Handbook §3.7.
    /// </summary>
    private static void Builder()
    {
        Print.Header("3.7 Builder");
        var o = new OrderBuilder().ForCustomer("Asha").AddItem("Keyboard").AddItem("Mouse").WithCoupon("WELCOME5").GiftWrapped().Build();
        Console.WriteLine($"{o.Customer}: {string.Join(", ", o.Items)} coupon={o.Coupon} gift={o.GiftWrap}");
    }
}
