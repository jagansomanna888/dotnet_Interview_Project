namespace ShopFlow.CSharpConcepts.Topics;

/// <summary>
/// Topic 8 - Exceptions: try/catch/finally, rethrow, custom types, filters, Result pattern. Handbook §8.
/// </summary>
public static class Topic08Exceptions
{
    public static Task RunAsync()
    {
        TryCatchFinally();
        ThrowVsThrowEx();
        CustomExceptions();
        Filters();
        Wrapping();
        ResultPattern();
        TryParseVsException();
        return Task.CompletedTask;
    }

    /// <summary>
    /// try = code that may fail; catch = handle a specific exception type (most specific first);
    /// finally = ALWAYS runs (cleanup), even after return or an unhandled exception. Handbook §8.1.
    /// </summary>
    private static void TryCatchFinally()
    {
        Print.Header("8.1 try / catch / finally");
        try
        {
            Console.WriteLine("  try: dividing total by zero items");
            int items = 0;
            Console.WriteLine(100 / items);
        }
        catch (DivideByZeroException ex)            // specific first
        {
            Console.WriteLine($"  catch: {ex.GetType().Name}");
        }
        catch (Exception ex)                        // general last
        {
            Console.WriteLine($"  never reached here: {ex.Message}");
        }
        finally
        {
            Console.WriteLine("  finally: always runs (release connections, locks, files)");
        }
    }

    private static void FailsDeepInside() => throw new InvalidOperationException("stock lookup failed");   // <- original throw site

    private static void RethrowBad()
    {
        try { FailsDeepInside(); }
#pragma warning disable CA2200 // intentional: demonstrating the bad pattern
        catch (Exception ex) { throw ex; }   // BAD: resets the stack trace to THIS line
#pragma warning restore CA2200
    }
    private static void RethrowGood()
    {
        try { FailsDeepInside(); }
        catch (Exception) { throw; }         // GOOD: preserves the original stack trace
    }

    /// <summary>
    /// 'throw;' rethrows the same exception and keeps its original StackTrace. 'throw ex;' throws it again as
    /// if it started here, losing where it really happened - makes debugging harder. Handbook §8.2.
    /// </summary>
    private static void ThrowVsThrowEx()
    {
        Print.Header("8.2 throw vs throw ex");
        try { RethrowBad(); } catch (Exception ex) { Console.WriteLine($"throw ex; -> trace mentions FailsDeepInside? {ex.StackTrace!.Contains("FailsDeepInside")}"); }
        try { RethrowGood(); } catch (Exception ex) { Console.WriteLine($"throw;    -> trace mentions FailsDeepInside? {ex.StackTrace!.Contains("FailsDeepInside")}"); }
    }

    // ---------- 8.3 ----------
    // Custom exception: meaningful name, extra data, the standard constructors. Mirrors ShopFlow.Domain exceptions.
    private class OutOfStockException : Exception
    {
        public string Sku { get; } = "";
        public int Requested { get; }
        public int Available { get; }
        public OutOfStockException(string sku, int requested, int available)
            : base($"Only {available} of {sku} available, {requested} requested")
            => (Sku, Requested, Available) = (sku, requested, available);
        public OutOfStockException(string message, Exception inner) : base(message, inner) { }
    }

    /// <summary>Custom exceptions carry domain data and let callers catch precisely that failure. Handbook §8.3.</summary>
    private static void CustomExceptions()
    {
        Print.Header("8.3 Custom exceptions");
        try { throw new OutOfStockException("SKU-7", 5, 2); }
        catch (OutOfStockException ex) { Console.WriteLine($"Caught: {ex.Message} (Sku={ex.Sku}, Available={ex.Available})"); }
    }

    /// <summary>
    /// Exception filters: catch (...) when (condition). The catch only runs if the condition is true, and
    /// the stack is NOT unwound otherwise (better debugging than catch + rethrow). Handbook §8.4.
    /// </summary>
    private static void Filters()
    {
        Print.Header("8.4 Exception filters (when)");
        foreach (var requested in new[] { 5, 500 })
        {
            try { throw new OutOfStockException("SKU-7", requested, 2); }
            catch (OutOfStockException ex) when (ex.Requested > 100)
            {
                Console.WriteLine($"  requested {requested}: suspicious bulk order, flag for review");
            }
            catch (OutOfStockException ex)
            {
                Console.WriteLine($"  requested {requested}: normal out-of-stock, offer back-order ({ex.Available} left)");
            }
        }
    }

    /// <summary>
    /// Wrap a low-level exception in a higher-level one and pass the original as InnerException, so layers
    /// do not leak implementation details but no diagnostic information is lost. Handbook §8.2.
    /// </summary>
    private static void Wrapping()
    {
        Print.Header("8.2 InnerException wrapping");
        try
        {
            try { throw new TimeoutException("SQL command timed out"); }                     // low-level (infrastructure)
            catch (TimeoutException ex) { throw new OutOfStockException("Could not check stock for SKU-7", ex); }   // domain-level
        }
        catch (OutOfStockException ex)
        {
            Console.WriteLine($"Outer: {ex.Message}");
            Console.WriteLine($"Inner: {ex.InnerException?.GetType().Name}: {ex.InnerException?.Message}");
        }
    }

    // ---------- 8.5 ----------
    // Simplified version of ShopFlow.Domain.Common.Result<T>.
    private readonly record struct Result<T>(bool IsSuccess, T? Value, string? Error)
    {
        public static Result<T> Ok(T value) => new(true, value, null);
        public static Result<T> Fail(string error) => new(false, default, error);
    }

    private static Result<decimal> ApplyCoupon(decimal subtotal, string code) => code switch
    {
        "FESTIVE10" => Result<decimal>.Ok(subtotal * 0.9m),
        "FLAT100" when subtotal >= 1000 => Result<decimal>.Ok(subtotal - 100),
        "FLAT100" => Result<decimal>.Fail("FLAT100 needs a subtotal of at least 1000"),
        _ => Result<decimal>.Fail($"Unknown coupon '{code}'")
    };

    /// <summary>
    /// Exceptions are slow and meant for UNEXPECTED problems. Expected business outcomes (invalid coupon,
    /// not found) are better returned as a Result&lt;T&gt; value: explicit in the signature, cheap, no hidden
    /// control flow. ShopFlow handlers return Result&lt;T&gt; and the API maps it to HTTP codes. Handbook §8.5.
    /// </summary>
    private static void ResultPattern()
    {
        Print.Header("8.5 Result<T> pattern");
        foreach (var (subtotal, code) in new[] { (1500m, "FESTIVE10"), (500m, "FLAT100"), (500m, "BOGUS") })
        {
            var r = ApplyCoupon(subtotal, code);
            Console.WriteLine(r.IsSuccess ? $"  {code}: new total {r.Value}" : $"  {code}: rejected - {r.Error}");
        }
    }

    /// <summary>
    /// For input that is often invalid (user text) use TryParse: returns false instead of throwing.
    /// Throwing costs thousands of CPU cycles per exception. Handbook §8.5.
    /// </summary>
    private static void TryParseVsException()
    {
        Print.Header("8.5 TryParse vs exceptions");
        var inputs = new[] { "12", "abc", "", "7" };
        int good = 0;
        foreach (var s in inputs) if (int.TryParse(s, out _)) good++;
        Console.WriteLine($"TryParse: {good} of {inputs.Length} quantities valid, no exception thrown");

        int failed = 0;
        foreach (var s in inputs) { try { _ = int.Parse(s); } catch (FormatException) { failed++; } }
        Console.WriteLine($"int.Parse: {failed} FormatException(s) thrown just to learn the same thing");
    }
}
