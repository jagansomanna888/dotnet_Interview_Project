using System.Collections.Frozen;
using System.Diagnostics;
using System.Runtime.CompilerServices;

namespace ShopFlow.CSharpConcepts.Topics;

/// <summary>
/// Topic 4 - Collections and generics. Handbook §4.
/// </summary>
public static class Topic04CollectionsAndGenerics
{
    public static async Task RunAsync()
    {
        ChoosingCollections();
        FrozenCollections();
        Interfaces();
        GenericRepository();
        GenericMax();
        Variance();
        YieldReturn();
        await AsyncStreams();
    }

    /// <summary>
    /// Pick the collection by the operation you do most: List = ordered, index access, O(n) search;
    /// Dictionary = O(1) lookup by key; HashSet = O(1) "is it in the set?"; Queue = FIFO; Stack = LIFO.
    /// Handbook §4.1.
    /// </summary>
    private static void ChoosingCollections()
    {
        Print.Header("4.1 Choosing a collection");

        // HashSet vs List.Contains timing - same data, same question, very different cost.
        const int n = 20_000;
        var ids = Enumerable.Range(1, n).ToList();
        var idSet = ids.ToHashSet();
        var sw = Stopwatch.StartNew();
        int hits = 0;
        for (int i = 1; i <= n; i++) if (ids.Contains(i)) hits++;            // O(n) each -> O(n^2) total
        var listTime = sw.Elapsed.TotalMilliseconds;
        sw.Restart();
        for (int i = 1; i <= n; i++) if (idSet.Contains(i)) hits++;          // O(1) each
        var setTime = sw.Elapsed.TotalMilliseconds;
        Console.WriteLine($"{n:N0} lookups: List.Contains {listTime:F1} ms vs HashSet.Contains {setTime:F2} ms (hits {hits})");

        // Dictionary: look up a product price by SKU in O(1).
        var prices = new Dictionary<string, decimal> { ["SKU-1"] = 499m, ["SKU-2"] = 1299m };
        if (prices.TryGetValue("SKU-2", out var price)) Console.WriteLine($"Dictionary: SKU-2 costs {price}");   // TryGetValue: one lookup, no exception

        // Queue = first in, first out: orders processed in arrival order.
        var queue = new Queue<string>(["ORD-1", "ORD-2", "ORD-3"]);
        Console.WriteLine($"Queue (FIFO): first processed = {queue.Dequeue()}, next = {queue.Peek()}");

        // Stack = last in, first out: undo the most recent cart change first.
        var stack = new Stack<string>();
        stack.Push("add Keyboard"); stack.Push("add Mouse");
        Console.WriteLine($"Stack (LIFO): undo -> {stack.Pop()}");

        Console.WriteLine("Thread-safe options: ConcurrentDictionary / ConcurrentQueue (§6.10); read-only snapshots: Frozen* / Immutable*.");
    }

    /// <summary>
    /// FrozenDictionary is built once and is then read-only but optimised for fastest reads
    /// (good for reference data loaded at startup, e.g. country/tax tables). Handbook §4.1.
    /// </summary>
    private static void FrozenCollections()
    {
        Print.Header("4.1 FrozenDictionary");
        FrozenDictionary<string, decimal> taxRates = new Dictionary<string, decimal>
        {
            ["Electronics"] = 0.18m, ["Books"] = 0.05m, ["Grocery"] = 0m
        }.ToFrozenDictionary();
        Console.WriteLine($"Books tax = {taxRates["Books"]:P0}; frozen has no Add/Remove methods at all (compile-time safety)");
    }

    /// <summary>
    /// IEnumerable = can be looped (lazy, forward-only). ICollection adds Count/Add/Remove. IList adds
    /// index access. IQueryable = like IEnumerable but the query is translated (e.g. to SQL by EF Core)
    /// instead of run in memory. Expose the smallest interface your callers need. Handbook §4.2.
    /// </summary>
    private static void Interfaces()
    {
        Print.Header("4.2 IEnumerable vs ICollection vs IList vs IQueryable");
        IEnumerable<int> seq = [1, 2, 3];
        ICollection<int> col = new List<int> { 1, 2, 3 };
        IList<int> list = new List<int> { 1, 2, 3 };
        Console.WriteLine($"IEnumerable: only foreach; ICollection.Count={col.Count}; IList[1]={list[1]}");
        IQueryable<int> q = seq.AsQueryable().Where(x => x > 1);   // holds an expression tree; EF Core would turn it into SQL
        Console.WriteLine($"IQueryable keeps an expression tree: {q.Expression}");
        Console.WriteLine("Pitfall: calling .ToList() or returning IEnumerable too early from an EF query pulls ALL rows into memory before filtering.");
    }

    // ---------- 4.3 generics ----------
    private interface IEntity { int Id { get; } }
    private record ProductEntity(int Id, string Name) : IEntity;

    // Constraints: T must be a class, implement IEntity and have a parameterless ctor.
    private class Repository<T> where T : class, IEntity
    {
        private readonly Dictionary<int, T> _store = [];
        public void Add(T item) => _store[item.Id] = item;          // constraint lets us use item.Id
        public T? Find(int id) => _store.GetValueOrDefault(id);
        public IReadOnlyCollection<T> All() => _store.Values;
    }

    /// <summary>
    /// Generics let one class/method work for many types while staying type-safe and boxing-free.
    /// Constraints (where T : ...) say what T must support. Handbook §4.3.
    /// </summary>
    private static void GenericRepository()
    {
        Print.Header("4.3 Generic Repository<T> with constraints");
        var repo = new Repository<ProductEntity>();
        repo.Add(new(1, "Keyboard")); repo.Add(new(2, "Mouse"));
        Console.WriteLine($"Find(2) = {repo.Find(2)?.Name}; Find(9) = {repo.Find(9)?.Name ?? "null"}; count = {repo.All().Count}");
        // new Repository<string>() would NOT compile: string does not implement IEntity.
    }

    private static T Max<T>(IEnumerable<T> items) where T : IComparable<T>
    {
        using var e = items.GetEnumerator();
        if (!e.MoveNext()) throw new InvalidOperationException("Empty sequence");
        var best = e.Current;
        while (e.MoveNext()) if (e.Current.CompareTo(best) > 0) best = e.Current;
        return best;
    }

    /// <summary>A generic method with an interface constraint: works for any type that can compare itself. Handbook §4.3.</summary>
    private static void GenericMax()
    {
        Print.Header("4.3 Max<T> where T : IComparable<T>");
        Console.WriteLine($"Max prices {Max(new[] { 499m, 1299m, 99m })}, max SKU {Max(new[] { "SKU-3", "SKU-9", "SKU-1" })}, max qty {Max(new[] { 3, 7, 5 })}");
    }

    private class Animal { }
    private class Product { public string Name = "Keyboard"; }
    private class DigitalProduct : Product { }

    /// <summary>
    /// Covariance (out): IEnumerable&lt;Derived&gt; can be used as IEnumerable&lt;Base&gt; (read-only producer).
    /// Contravariance (in): Action&lt;Base&gt; can be used as Action&lt;Derived&gt; (consumer).
    /// Lists are invariant because they both read and write. Handbook §4.4.
    /// </summary>
    private static void Variance()
    {
        Print.Header("4.4 Covariance / contravariance");
        IEnumerable<DigitalProduct> digital = [new DigitalProduct(), new DigitalProduct()];
        IEnumerable<Product> products = digital;                      // covariance: OK, we only read from it
        Console.WriteLine($"Covariance: IEnumerable<DigitalProduct> used as IEnumerable<Product>, count {products.Count()}");
        // List<Product> bad = new List<DigitalProduct>();  // does NOT compile: otherwise you could Add(new Product())

        Action<Product> printProduct = p => Console.WriteLine($"  printing {p.Name}");
        Action<DigitalProduct> printDigital = printProduct;           // contravariance: a handler for ANY product can handle digital ones
        printDigital(new DigitalProduct());
    }

    // ---------- 4.5 ----------
    // yield return: the compiler builds a state machine; code runs one item at a time, on demand.
    private static int _generated;
    private static IEnumerable<int> OrderNumbers()
    {
        for (int i = 1; i <= 1000; i++)
        {
            _generated++;
            yield return 2026_00000 + i;
        }
    }

    /// <summary>
    /// yield return produces a sequence lazily, one element per request, without building a full list.
    /// Handbook §4.5.
    /// </summary>
    private static void YieldReturn()
    {
        Print.Header("4.5 yield return");
        var firstThree = OrderNumbers().Take(3).ToList();
        Console.WriteLine($"Took {string.Join(", ", firstThree)}; generator only produced {_generated} of 1000 items");
    }

    private static async IAsyncEnumerable<string> StreamOrdersAsync([EnumeratorCancellation] CancellationToken ct = default)
    {
        for (int i = 1; i <= 3; i++)
        {
            await Task.Delay(20, ct);      // simulate a database page / network call
            yield return $"ORD-{i:D5}";
        }
    }

    /// <summary>
    /// IAsyncEnumerable&lt;T&gt; = yield return + await: stream items as they arrive; consume with
    /// await foreach. Useful for streaming large API/DB results. Handbook §4.5.
    /// </summary>
    private static async Task AsyncStreams()
    {
        Print.Header("4.5 IAsyncEnumerable + await foreach");
        await foreach (var order in StreamOrdersAsync())
            Console.WriteLine($"  received {order} as soon as it was ready");
    }
}
