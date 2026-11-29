using System.Collections.Concurrent;
using System.Diagnostics;

namespace ShopFlow.CSharpConcepts.Topics;

/// <summary>
/// Topic 6 - Async/await, tasks, parallelism, cancellation and thread safety. Handbook §6.
/// </summary>
public static class Topic06AsyncAndThreading
{
    public static async Task RunAsync()
    {
        await BasicAsync();
        await WhenAllVsSequential();
        await WhenAnyTimeout();
        await ParallelForEachAsyncDemo();
        await Cancellation();
        await ValueTaskDemo();
        await ThreadSafety();
        CommentsOnlyTraps();
    }

    // Simulated I/O call (database / HTTP): the thread is FREE while Task.Delay waits.
    private static async Task<decimal> GetPriceAsync(string sku, int delayMs = 100, CancellationToken ct = default)
    {
        await Task.Delay(delayMs, ct);
        return sku.Length * 100m;
    }

    /// <summary>
    /// async/await: the compiler turns the method into a state machine. At each await on an incomplete
    /// task the method returns to its caller and the thread is released; when the I/O finishes, the rest
    /// of the method continues (maybe on another thread). Best for I/O-bound work (DB, HTTP, files).
    /// For CPU-bound work use Task.Run (offload to the thread pool) or Parallel. Task = a promise of a
    /// result (cheap, pooled); Thread = an OS thread (expensive, ~1 MB stack). Handbook §6.1, §6.2, §6.3.
    /// </summary>
    private static async Task BasicAsync()
    {
        Print.Header("6.1-6.3 async/await, Task vs Thread, I/O vs CPU");
        Console.WriteLine($"Before await: thread {Environment.CurrentManagedThreadId}");
        var price = await GetPriceAsync("SKU-12345");
        Console.WriteLine($"After await : thread {Environment.CurrentManagedThreadId} (may differ; console apps have no SynchronizationContext), price {price}");

        // CPU-bound: Task.Run moves heavy computation off the calling thread.
        var sum = await Task.Run(() => Enumerable.Range(1, 5_000_000).Sum(x => (long)x));
        Console.WriteLine($"CPU-bound sum computed with Task.Run on a pool thread: {sum}");

        // ConfigureAwait(false) (§6.6): "don't resume on the captured context". Use it in LIBRARY code.
        // ASP.NET Core has no SynchronizationContext, so in an API it changes nothing; in WinForms/WPF it matters.
        await Task.Delay(1).ConfigureAwait(false);
    }

    /// <summary>
    /// Independent I/O calls should be started together and awaited with Task.WhenAll: total time is the
    /// slowest call, not the sum. Handbook §6.4.
    /// </summary>
    private static async Task WhenAllVsSequential()
    {
        Print.Header("6.4 Sequential vs Task.WhenAll");
        string[] skus = ["SKU-1", "SKU-2", "SKU-3", "SKU-4"];

        var sw = Stopwatch.StartNew();
        foreach (var sku in skus) await GetPriceAsync(sku);                     // one after another
        Console.WriteLine($"Sequential: {sw.ElapsedMilliseconds} ms (~4 x 100)");

        sw.Restart();
        var tasks = skus.Select(s => GetPriceAsync(s));                          // all started now
        decimal[] prices = await Task.WhenAll(tasks);                            // wait for all
        Console.WriteLine($"Task.WhenAll: {sw.ElapsedMilliseconds} ms (~100), prices {string.Join(",", prices)}");
    }

    /// <summary>
    /// Task.WhenAny completes when the FIRST task completes - handy for a manual timeout. (Prefer a
    /// CancellationToken so the slow work really stops.) Handbook §6.4.
    /// </summary>
    private static async Task WhenAnyTimeout()
    {
        Print.Header("6.4 Task.WhenAny as a timeout");
        var slowCall = GetPriceAsync("SKU-1", delayMs: 500);
        var timeout = Task.Delay(100);
        var winner = await Task.WhenAny(slowCall, timeout);
        Console.WriteLine(winner == timeout ? "Timeout won: payment gateway too slow, give up (the slow call is still running!)" : "Call finished in time");
        await slowCall;   // observe it so no unobserved task remains
    }

    /// <summary>
    /// Parallel.ForEachAsync runs an async body for many items with a cap on concurrency, so you do not
    /// hammer a database or external API with hundreds of simultaneous calls. Handbook §6.4.
    /// </summary>
    private static async Task ParallelForEachAsyncDemo()
    {
        Print.Header("6.4 Parallel.ForEachAsync with MaxDegreeOfParallelism");
        int running = 0, maxSeen = 0;
        var options = new ParallelOptions { MaxDegreeOfParallelism = 3 };
        await Parallel.ForEachAsync(Enumerable.Range(1, 9), options, async (id, ct) =>
        {
            int now = Interlocked.Increment(ref running);
            InterlockedMax(ref maxSeen, now);
            await Task.Delay(50, ct);
            Interlocked.Decrement(ref running);
        });
        Console.WriteLine($"Processed 9 orders; never more than {maxSeen} at the same time (limit was 3)");
    }

    private static void InterlockedMax(ref int target, int value)
    {
        int current;
        while (value > (current = Volatile.Read(ref target)))
            if (Interlocked.CompareExchange(ref target, value, current) == current) break;
    }

    /// <summary>
    /// CancellationToken = a cooperative "please stop" signal. The caller owns a CancellationTokenSource
    /// (can cancel manually or after a timeout); every async method passes the token down. In ASP.NET Core
    /// the request's HttpContext.RequestAborted token cancels work when the client disconnects. Handbook §6.8.
    /// </summary>
    private static async Task Cancellation()
    {
        Print.Header("6.8 CancellationTokenSource with timeout");
        using var cts = new CancellationTokenSource(TimeSpan.FromMilliseconds(100));   // auto-cancel after 100 ms
        try
        {
            await GetPriceAsync("SKU-1", delayMs: 2000, ct: cts.Token);
        }
        catch (OperationCanceledException)
        {
            Console.WriteLine("Cancelled after ~100 ms instead of waiting 2000 ms (OperationCanceledException is the normal signal)");
        }
    }

    // ---------- 6.9 ----------
    private class PriceCache
    {
        private readonly Dictionary<string, decimal> _cache = [];
        // ValueTask<T>: when the result is already available (cache hit) NO Task object is allocated.
        public ValueTask<decimal> GetAsync(string sku)
        {
            if (_cache.TryGetValue(sku, out var cached)) return new ValueTask<decimal>(cached);   // synchronous path
            return new ValueTask<decimal>(LoadAsync(sku));                                         // real async path
        }
        private async Task<decimal> LoadAsync(string sku)
        {
            await Task.Delay(30);
            return _cache[sku] = 250m;
        }
    }

    /// <summary>
    /// ValueTask avoids a heap allocation when an async method often completes synchronously (cache hit).
    /// Rules: await it once only, never block on it twice. Default to Task unless profiling shows the need.
    /// Handbook §6.9.
    /// </summary>
    private static async Task ValueTaskDemo()
    {
        Print.Header("6.9 ValueTask cache example");
        var cache = new PriceCache();
        var sw = Stopwatch.StartNew();
        await cache.GetAsync("SKU-1");
        var miss = sw.Elapsed.TotalMilliseconds;
        sw.Restart();
        var vt = cache.GetAsync("SKU-1");
        Console.WriteLine($"2nd call completed synchronously: {vt.IsCompletedSuccessfully}; miss {miss:F0} ms, hit {sw.Elapsed.TotalMilliseconds:F3} ms");
        await vt;
    }

    // ---------- 6.10 ----------
    private static int _unsafeStock;
    private static int _lockedStock;
    private static int _interlockedStock;
    private static readonly object _lockObject = new();

    /// <summary>
    /// A race condition: several threads do read-modify-write (stock++) on shared data and updates get lost.
    /// Fixes: lock (one thread at a time), Interlocked (atomic CPU operation), SemaphoreSlim (async-friendly
    /// limiter; lock cannot contain await), ConcurrentDictionary (thread-safe collection). Handbook §6.10.
    /// </summary>
    private static async Task ThreadSafety()
    {
        Print.Header("6.10 Race condition and fixes");
        const int threads = 4, perThread = 200_000;

        void Run(Action work) => Parallel.For(0, threads, _ => { for (int i = 0; i < perThread; i++) work(); });

        Run(() => _unsafeStock++);                                    // NOT atomic: read, add, write
        Run(() => { lock (_lockObject) _lockedStock++; });            // only one thread inside at a time
        Run(() => Interlocked.Increment(ref _interlockedStock));      // atomic, lock-free
        int expected = threads * perThread;
        Console.WriteLine($"Expected {expected}");
        Console.WriteLine($"  unsafe      : {_unsafeStock} {(_unsafeStock == expected ? "(got lucky this run!)" : "<- lost updates (race condition)")}");
        Console.WriteLine($"  lock        : {_lockedStock}");
        Console.WriteLine($"  Interlocked : {_interlockedStock}");

        // SemaphoreSlim: allow at most 2 concurrent calls to a rate-limited payment API; works with await.
        var gate = new SemaphoreSlim(2);
        int inside = 0, maxInside = 0;
        await Task.WhenAll(Enumerable.Range(1, 6).Select(async _ =>
        {
            await gate.WaitAsync();
            try
            {
                InterlockedMax(ref maxInside, Interlocked.Increment(ref inside));
                await Task.Delay(30);
            }
            finally { Interlocked.Decrement(ref inside); gate.Release(); }   // always release in finally
        }));
        Console.WriteLine($"  SemaphoreSlim(2): max concurrent = {maxInside}");

        // ConcurrentDictionary.GetOrAdd: atomic "get or create" for caches. The factory may run more than once
        // under contention (only one result is stored) - keep it cheap and side-effect free.
        var carts = new ConcurrentDictionary<string, int>();
        Parallel.For(0, 1000, i => carts.AddOrUpdate("cart-1", 1, (_, old) => old + 1));
        var created = carts.GetOrAdd("cart-2", _ => 42);
        Console.WriteLine($"  ConcurrentDictionary: cart-1 count = {carts["cart-1"]}, GetOrAdd cart-2 = {created}");
    }

    /// <summary>Traps explained in comments only - running them would hang or crash the app. Handbook §6.5, §6.7, §6.11.</summary>
    private static void CommentsOnlyTraps()
    {
        Print.Header("6.5-6.7, 6.11 Traps (comments only)");
        // 6.5 DEADLOCK with .Result / .Wait():
        //     var price = GetPriceAsync("x").Result;   // in a UI app or classic ASP.NET
        //   The calling thread blocks waiting for the task. The task's continuation needs that SAME thread
        //   (via the SynchronizationContext) to finish -> both wait for each other forever.
        //   Fix: "async all the way" (await instead of .Result). ASP.NET Core has no SynchronizationContext,
        //   so it would not deadlock but still wastes a thread-pool thread (thread starvation under load).
        // 6.7 async void:
        //     async void Handler() { await ...; throw ... }
        //   Exceptions cannot be awaited/caught by the caller and crash the process. Only use async void for
        //   event handlers; everywhere else return Task.
        // 6.11 Background work in ASP.NET Core: derive from BackgroundService (IHostedService). It is a
        //   singleton, so to use scoped services (DbContext) create a scope per run via IServiceScopeFactory.
        //   See ShopFlow.Infrastructure's outbox processor for the real implementation.
        Console.WriteLine("(see comments in source: .Result deadlock, async void, BackgroundService)");
    }
}
