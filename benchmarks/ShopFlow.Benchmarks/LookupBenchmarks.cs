using System.Collections.Frozen;
using BenchmarkDotNet.Attributes;

namespace ShopFlow.Benchmarks;

/// <summary>
/// Handbook §4.1 interview question: "Check if 1 lakh order ids exist in another list."
/// List.Contains is O(n) per lookup; HashSet/FrozenSet lookups are O(1).
/// </summary>
[MemoryDiagnoser]
public class LookupBenchmarks
{
    private List<int> _list = [];
    private HashSet<int> _hashSet = [];
    private FrozenSet<int> _frozenSet = FrozenSet<int>.Empty;
    private int[] _incoming = [];

    [GlobalSetup]
    public void Setup()
    {
        // 10,000 existing order ids and 1,000 incoming ids to check.
        _list = Enumerable.Range(0, 10_000).ToList();
        _hashSet = [.. _list];                 // collection expression spread (Handbook §9.6)
        _frozenSet = _list.ToFrozenSet();      // read-optimised, built once (Handbook §4.1)
        _incoming = Enumerable.Range(5_000, 1_000).ToArray();
    }

    [Benchmark(Baseline = true)]
    public int ListContains() => _incoming.Count(id => _list.Contains(id));

    [Benchmark]
    public int HashSetContains() => _incoming.Count(id => _hashSet.Contains(id));

    [Benchmark]
    public int FrozenSetContains() => _incoming.Count(id => _frozenSet.Contains(id));
}
