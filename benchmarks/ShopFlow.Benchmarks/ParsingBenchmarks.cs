using BenchmarkDotNet.Attributes;

namespace ShopFlow.Benchmarks;

/// <summary>
/// Handbook §7.6: Span&lt;T&gt; slices memory without copying. Parsing the year out of an order
/// number with Substring allocates a new string; AsSpan().Slice() allocates nothing.
/// </summary>
[MemoryDiagnoser]
public class ParsingBenchmarks
{
    private const string OrderNumber = "ORD-20261129-AB12CD34";

    [Benchmark(Baseline = true)]
    public int WithSubstring() => int.Parse(OrderNumber.Substring(4, 4));   // allocates "2026"

    [Benchmark]
    public int WithSpan() => int.Parse(OrderNumber.AsSpan(4, 4));          // zero allocations
}
