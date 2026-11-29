namespace ShopFlow.CSharpConcepts.Topics;

/// <summary>Extension methods must live in a non-generic, non-nested static class. Handbook §5.4.</summary>
internal static class OrderExtensions
{
    // 'this' on the first parameter makes it callable as price.WithTax(0.18m).
    public static decimal WithTax(this decimal price, decimal rate) => Math.Round(price * (1 + rate), 2);
    public static string ToOrderNumber(this int id) => $"ORD-{id:D5}";
}

/// <summary>
/// Topic 5 - Delegates, events, lambdas/closures, extension methods and LINQ. Handbook §5.
/// </summary>
public static class Topic05DelegatesAndLinq
{
    public static Task RunAsync()
    {
        Delegates();
        Events();
        Closures();
        ExtensionMethods();
        Linq();
        DeferredExecution();
        AnyVsCountAndFirst();
        return Task.CompletedTask;
    }

    private record OrderLine(int OrderId, string Customer, string Category, decimal Amount);
    private record Customer(string Name, string Region);

    private static readonly OrderLine[] Lines =
    [
        new(1, "Asha", "Books", 300), new(1, "Asha", "Electronics", 1500),
        new(2, "Ravi", "Electronics", 900), new(3, "Asha", "Books", 150), new(4, "Meena", "Grocery", 75)
    ];

    // ---------- 5.1 ----------
    private delegate decimal TaxRule(decimal amount);   // a custom delegate type (rarely needed now; Func covers most cases)

    /// <summary>
    /// A delegate is a type-safe reference to a method. Func&lt;..., TResult&gt; returns a value,
    /// Action&lt;...&gt; returns void, Predicate&lt;T&gt; returns bool. Delegates can be multicast
    /// (several methods invoked in order with +=). Handbook §5.1.
    /// </summary>
    private static void Delegates()
    {
        Print.Header("5.1 Func / Action / Predicate / multicast");
        Func<decimal, decimal> addTax = p => p * 1.18m;
        Action<string> log = m => Console.WriteLine($"  LOG: {m}");
        Predicate<decimal> isExpensive = p => p > 1000;
        TaxRule custom = a => a * 0.05m;
        Console.WriteLine($"Func: 1000 with tax = {addTax(1000)}; Predicate: 1500 expensive? {isExpensive(1500)}; custom delegate: {custom(1000)}");

        Action<string> notify = log;
        notify += m => Console.WriteLine($"  AUDIT: {m}");     // multicast: both run, in order
        notify("order shipped");
        Console.WriteLine($"Multicast invocation list length: {notify.GetInvocationList().Length}");
        // Func/Action returning values with multicast: only the LAST return value is kept.
    }

    // ---------- 5.2 ----------
    private class StockMonitor
    {
        public event EventHandler<int>? LowStock;     // an event only lets outsiders += and -=; they cannot invoke or replace it
        public void Check(int qty) { if (qty < 5) LowStock?.Invoke(this, qty); }
    }

    /// <summary>
    /// An event is a delegate with restricted access: subscribers can only += / -=; only the owner raises it.
    /// Always unsubscribe (-=) when the subscriber should die earlier than the publisher, otherwise the
    /// publisher keeps it alive - a classic memory leak (see topic 7). Handbook §5.2.
    /// </summary>
    private static void Events()
    {
        Print.Header("5.2 Events and unsubscribing");
        var monitor = new StockMonitor();
        void Handler(object? s, int qty) => Console.WriteLine($"  low stock warning: {qty} left");
        monitor.LowStock += Handler;
        monitor.Check(2);
        monitor.LowStock -= Handler;                 // unsubscribe: same method reference
        monitor.Check(1);
        Console.WriteLine("After -= no warning is printed for Check(1).");
    }

    // ---------- 5.3 ----------
    /// <summary>
    /// A lambda that uses an outer local variable "closes over" it: it captures the VARIABLE, not a copy
    /// of its value at that moment. Handbook §5.3.
    /// </summary>
    private static void Closures()
    {
        Print.Header("5.3 Lambdas and closures");
        decimal taxRate = 0.10m;
        Func<decimal, decimal> withTax = p => p * (1 + taxRate);
        taxRate = 0.20m;                              // changed AFTER the lambda was created
        Console.WriteLine($"Captured variable surprise: 100 -> {withTax(100)} (uses 0.20, not 0.10)");

        var actions = new List<Func<int>>();
        for (int i = 0; i < 3; i++) actions.Add(() => i);   // for: ONE variable i shared by all lambdas
        Console.WriteLine($"for-loop capture: {string.Join(",", actions.Select(a => a()))} (all see the final i = 3)");

        var fixedActions = new List<Func<int>>();
        for (int i = 0; i < 3; i++) { int copy = i; fixedActions.Add(() => copy); }   // new variable per iteration
        Console.WriteLine($"fixed with a copy: {string.Join(",", fixedActions.Select(a => a()))}");
        // foreach creates a new variable per iteration since C# 5, so it does not have this problem.
    }

    /// <summary>Extension methods add methods to existing types without inheriting or editing them. LINQ is built on them. Handbook §5.4.</summary>
    private static void ExtensionMethods()
    {
        Print.Header("5.4 Extension methods");
        Console.WriteLine($"1000m.WithTax(0.18m) = {1000m.WithTax(0.18m)}, 45.ToOrderNumber() = {45.ToOrderNumber()}");
    }

    /// <summary>LINQ = query operators over IEnumerable&lt;T&gt; (in memory) or IQueryable&lt;T&gt; (translated to SQL). Handbook §5.5.</summary>
    private static void Linq()
    {
        Print.Header("5.5 LINQ operators");

        var byCustomer = Lines.GroupBy(l => l.Customer)
                              .Select(g => new { Customer = g.Key, Total = g.Sum(l => l.Amount), Orders = g.Select(l => l.OrderId).Distinct().Count() });
        foreach (var g in byCustomer) Console.WriteLine($"GroupBy/Select: {g.Customer} spent {g.Total} in {g.Orders} order(s)");

        var orders = new[] { new { Id = 1, Items = new[] { "Keyboard", "Mouse" } }, new { Id = 2, Items = new[] { "Monitor" } } };
        Console.WriteLine($"SelectMany flattens: {string.Join(", ", orders.SelectMany(o => o.Items))}");

        Customer[] customers = [new("Asha", "South"), new("Ravi", "North"), new("Meena", "East")];
        var joined = Lines.Join(customers, l => l.Customer, c => c.Name, (l, c) => $"{l.OrderId}:{c.Region}").Distinct();
        Console.WriteLine($"Join (order -> customer region): {string.Join(", ", joined)}");

        var chunks = Enumerable.Range(1, 7).Chunk(3);
        Console.WriteLine($"Chunk(3): {string.Join(" | ", chunks.Select(c => string.Join(",", c)))}");

        Console.WriteLine($"DistinctBy customer: {string.Join(", ", Lines.DistinctBy(l => l.Customer).Select(l => l.Customer))}");
        Console.WriteLine($"Aggregate (running sentence): {Lines.Select(l => l.Category).Distinct().Aggregate((a, b) => a + " + " + b)}");
    }

    // ---------- 5.6 ----------
    /// <summary>
    /// LINQ queries are lazy: they describe work and only run when you enumerate (foreach, ToList, Count,
    /// First...). Re-enumerating re-runs the query. A side-effect counter proves it. Handbook §5.6.
    /// </summary>
    private static void DeferredExecution()
    {
        Print.Header("5.6 Deferred execution");
        int evaluations = 0;
        var query = Lines.Where(l => { evaluations++; return l.Amount > 200; });
        Console.WriteLine($"After building the query: evaluations = {evaluations} (nothing ran yet)");
        var first = query.ToList();
        Console.WriteLine($"After 1st ToList(): evaluations = {evaluations}, results = {first.Count}");
        _ = query.Count();
        Console.WriteLine($"After Count() on the same query: evaluations = {evaluations} (ran AGAIN)");
        evaluations = 0;
        var snapshot = Lines.Where(l => { evaluations++; return l.Amount > 200; }).ToList();   // immediate: materialise once
        _ = snapshot.Count; _ = snapshot.Count;
        Console.WriteLine($"Materialised once, reused twice: evaluations = {evaluations}");
    }

    /// <summary>
    /// Any() stops at the first match (cheap); Count() &gt; 0 may walk everything. First throws when empty,
    /// FirstOrDefault returns default, Single demands exactly one. Handbook §5.6.
    /// </summary>
    private static void AnyVsCountAndFirst()
    {
        Print.Header("5.6 Any vs Count, First / FirstOrDefault / Single");
        int visited = 0;
        IEnumerable<int> Numbers() { for (int i = 1; i <= 100; i++) { visited++; yield return i; } }
        _ = Numbers().Any(x => x > 0);
        Console.WriteLine($"Any(): visited {visited} element(s)");
        visited = 0;
#pragma warning disable CA1827 // intentional: demonstrating the slower pattern
        _ = Numbers().Count(x => x > 0) > 0;
#pragma warning restore CA1827
        Console.WriteLine($"Count() > 0: visited {visited} elements");

        Console.WriteLine($"FirstOrDefault on no match -> {(Lines.FirstOrDefault(l => l.Amount > 99999) is null ? "null" : "found")}");
        try { _ = Lines.First(l => l.Amount > 99999); } catch (InvalidOperationException ex) { Console.WriteLine($"First on no match throws: {ex.Message}"); }
        try { _ = Lines.Single(l => l.Customer == "Asha"); } catch (InvalidOperationException ex) { Console.WriteLine($"Single with several matches throws: {ex.Message}"); }
        Console.WriteLine($"Single with exactly one match: {Lines.Single(l => l.Customer == "Ravi").Amount}");
    }
}
