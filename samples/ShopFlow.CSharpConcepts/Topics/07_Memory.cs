using System.Buffers;

namespace ShopFlow.CSharpConcepts.Topics;

/// <summary>
/// Topic 7 - Memory management: GC, disposal, pooling, Span, leaks. Handbook §7.
/// </summary>
public static class Topic07Memory
{
    public static async Task RunAsync()
    {
        GcDemo();
        Disposal();
        await AsyncDisposal();
        DisposePattern();
        Pooling();
        Spans();
        StackAlloc();
        LeakExplanation();
    }

    /// <summary>
    /// The GC frees heap objects nobody references. Objects are grouped in generations: gen0 (new, collected
    /// often and cheaply), gen1 (buffer), gen2 (long-lived). Objects of 85,000 bytes or more go to the Large
    /// Object Heap (collected only with gen2, expensive). Handbook §7.1, §7.2.
    /// </summary>
    private static void GcDemo()
    {
        Print.Header("7.1/7.2 GC and generations");
        var order = new object();
        Console.WriteLine($"New object is in generation {GC.GetGeneration(order)}");
        GC.Collect();   // for the demo only! never call this in production code
        Console.WriteLine($"After surviving one GC it moved to generation {GC.GetGeneration(order)}");

        var big = new byte[100_000];   // >= 85,000 bytes -> Large Object Heap (reported as gen2)
        Console.WriteLine($"100 KB array is in generation {GC.GetGeneration(big)} (LOH counts as gen2)");

        int g0 = GC.CollectionCount(0), g2 = GC.CollectionCount(2);
        object? sink = null;
        for (int i = 0; i < 200_000; i++) sink = new byte[1024];   // many short-lived objects (200 MB total, ~1 KB each)
        GC.KeepAlive(sink);
        Console.WriteLine($"Allocating 200,000 short-lived 1 KB arrays caused {GC.CollectionCount(0) - g0} gen0 and {GC.CollectionCount(2) - g2} gen2 collections");
        GC.KeepAlive(order); GC.KeepAlive(big);
    }

    // ---------- 7.3 ----------
    private class DbConnectionLike : IDisposable
    {
        private readonly string _name;
        public DbConnectionLike(string name) { _name = name; Console.WriteLine($"  {_name} opened"); }
        public void Dispose() => Console.WriteLine($"  {_name} disposed (resource released deterministically)");
    }

    /// <summary>
    /// IDisposable = "I hold an unmanaged resource (connection, file, socket); release it NOW, do not wait
    /// for the GC". 'using' guarantees Dispose even if an exception is thrown. The GC only frees MEMORY, not
    /// those resources. Handbook §7.3.
    /// </summary>
    private static void Disposal()
    {
        Print.Header("7.3 IDisposable and using");
        using (var c1 = new DbConnectionLike("connection-1"))      // classic using block
        {
            Console.WriteLine("  working with connection-1");
        }                                                           // Dispose called here
        using var c2 = new DbConnectionLike("connection-2");        // using declaration: disposed at end of enclosing scope
        Console.WriteLine("  working with connection-2 (will be disposed when this method ends)");
    }

    private class AsyncResource : IAsyncDisposable
    {
        public async ValueTask DisposeAsync()
        {
            await Task.Delay(10);   // e.g. flush a buffer to the network
            Console.WriteLine("  AsyncResource flushed and disposed asynchronously");
        }
    }

    /// <summary>IAsyncDisposable + await using: for resources whose cleanup itself is asynchronous (DbContext, streams). Handbook §7.3.</summary>
    private static async Task AsyncDisposal()
    {
        Print.Header("7.3 await using / IAsyncDisposable");
        await using var r = new AsyncResource();
        Console.WriteLine("  using the async resource");
    }

    // ---------- 7.4 ----------
    private class ReportWriter : IDisposable
    {
        private bool _disposed;
        private readonly MemoryStream _buffer = new();   // MANAGED disposable member

        public void Write(string text) { ObjectDisposedException.ThrowIf(_disposed, this); _buffer.Write(System.Text.Encoding.UTF8.GetBytes(text)); }

        public void Dispose()
        {
            Dispose(disposing: true);
            GC.SuppressFinalize(this);   // already cleaned up, so the finalizer need not run
        }

        // disposing = true  : called from Dispose(); safe to touch other managed objects.
        // disposing = false : called from the finalizer; other managed objects may already be finalized - touch NOTHING managed.
        protected virtual void Dispose(bool disposing)
        {
            if (_disposed) return;          // idempotent: calling Dispose twice is allowed
            if (disposing) _buffer.Dispose();
            // Unmanaged handles would be released here. Best practice: wrap them in a SafeHandle instead of
            // writing a finalizer yourself; then most classes only need the managed branch.
            _disposed = true;
        }
        // A finalizer (~ReportWriter) is a safety net for forgotten Dispose calls; it makes the object survive an
        // extra GC cycle, so only add one when you directly own an unmanaged resource. Handbook §7.4.
    }

    /// <summary>Dispose pattern: idempotent Dispose, GC.SuppressFinalize, Dispose(bool), ObjectDisposedException guard. Handbook §7.4.</summary>
    private static void DisposePattern()
    {
        Print.Header("7.4 Dispose pattern");
        var w = new ReportWriter();
        w.Write("daily sales");
        w.Dispose(); w.Dispose();   // second call is a harmless no-op
        try { w.Write("late"); } catch (ObjectDisposedException) { Console.WriteLine("Using the writer after Dispose throws ObjectDisposedException (good)"); }
    }

    /// <summary>
    /// ArrayPool&lt;T&gt; rents reusable arrays so frequent large buffers do not create GC pressure (and LOH
    /// allocations). Always Return the array (try/finally). The rented array may be BIGGER than requested.
    /// Handbook §7.2.
    /// </summary>
    private static void Pooling()
    {
        Print.Header("7.2 ArrayPool<T>");
        var pool = ArrayPool<byte>.Shared;
        byte[] buffer = pool.Rent(100_000);
        try
        {
            Console.WriteLine($"Rented a buffer of {buffer.Length:N0} bytes (asked for 100,000) - reused instead of allocated");
        }
        finally { pool.Return(buffer); }
    }

    /// <summary>
    /// Span&lt;T&gt; / ReadOnlySpan&lt;T&gt; = a window over existing memory (string, array, stack). Slicing creates
    /// NO copy and NO allocation, unlike Substring/Split. Span is a ref struct: it lives on the stack only, so it
    /// cannot be a field of a class or be used across await. Memory&lt;T&gt; is the heap-friendly equivalent that CAN be
    /// stored in fields and used in async methods (get a Span from it with .Span when you need to process).
    /// Handbook §7.6.
    /// </summary>
    private static void Spans()
    {
        Print.Header("7.6 Span<T> parsing without allocations");
        const string orderNumber = "ORD-2026-00045";
        ReadOnlySpan<char> span = orderNumber;
        var yearPart = span[4..8];          // "2026" - just a view
        var seqPart = span[9..];            // "00045"
        int year = int.Parse(yearPart);     // parse directly from the span
        int seq = int.Parse(seqPart);
        Console.WriteLine($"{orderNumber} -> year {year}, sequence {seq} (no Substring, no Split, zero extra allocations)");

        long before = GC.GetAllocatedBytesForCurrentThread();
        for (int i = 0; i < 1000; i++) _ = int.Parse(orderNumber.AsSpan(9));
        Console.WriteLine($"1000 span parses allocated {GC.GetAllocatedBytesForCurrentThread() - before} bytes");
        before = GC.GetAllocatedBytesForCurrentThread();
        for (int i = 0; i < 1000; i++) _ = int.Parse(orderNumber.Split('-')[2]);
        Console.WriteLine($"1000 Split-based parses allocated {GC.GetAllocatedBytesForCurrentThread() - before:N0} bytes");

        // Memory<T> example: can be stored and passed to async code, Span cannot.
        Memory<char> mem = new char[5];
        "ABCDE".AsSpan().CopyTo(mem.Span);
        Console.WriteLine($"Memory<char> holds '{new string(mem.Span)}'");
    }

    /// <summary>stackalloc reserves a small buffer on the STACK: no GC involvement, freed automatically at method end. Keep it small. Handbook §7.6, §1.2.</summary>
    private static void StackAlloc()
    {
        Print.Header("7.6 stackalloc");
        Span<char> buffer = stackalloc char[16];       // safe (no 'unsafe' needed) when assigned to a Span
        "INV-".CopyTo(buffer);
        42.TryFormat(buffer[4..], out int written);
        Console.WriteLine($"Formatted on the stack: {new string(buffer[..(4 + written)])}");
    }

    /// <summary>
    /// Memory leaks in managed code = objects that are still REACHABLE so the GC cannot free them.
    /// Typical causes: (1) events never unsubscribed (publisher holds subscriber alive, see §5.2),
    /// (2) static collections/caches that only grow, (3) undisposed resources, (4) new HttpClient per request
    /// (socket exhaustion - use IHttpClientFactory), (5) captive dependency: a singleton holding a scoped
    /// service (DbContext) keeps it alive forever. Handbook §7.5.
    /// </summary>
    private static void LeakExplanation()
    {
        Print.Header("7.5 Event handler leak");
        var publisher = new Publisher();
        WeakReference weak = Subscribe(publisher);
        GC.Collect(); GC.WaitForPendingFinalizers(); GC.Collect();
        Console.WriteLine($"Subscriber still alive after GC (publisher references it): {weak.IsAlive}");
        // Fix: keep the handler in a variable and unsubscribe (publisher.Event -= handler) when the subscriber is done.
        GC.KeepAlive(publisher);
    }

    private class Publisher { public event Action? Event; public void Raise() => Event?.Invoke(); }
    private class Subscriber { public void OnEvent() { } }

    [System.Runtime.CompilerServices.MethodImpl(System.Runtime.CompilerServices.MethodImplOptions.NoInlining)]
    private static WeakReference Subscribe(Publisher p)
    {
        var s = new Subscriber();
        p.Event += s.OnEvent;        // publisher -> delegate -> subscriber: subscriber cannot be collected
        return new WeakReference(s);
    }
}
