using System.Collections;
using BenchmarkDotNet.Attributes;

namespace ShopFlow.Benchmarks;

/// <summary>
/// Handbook §1.3: adding ints to the old non-generic ArrayList BOXES each one (heap allocation);
/// List&lt;int&gt; stores them directly.
/// </summary>
[MemoryDiagnoser]
public class BoxingBenchmarks
{
    private const int Count = 1_000;

    [Benchmark(Baseline = true)]
    public long ArrayListSum()
    {
        var list = new ArrayList();
        for (var i = 0; i < Count; i++) list.Add(i);      // boxing
        long sum = 0;
        foreach (var item in list) sum += (int)item!;     // unboxing
        return sum;
    }

    [Benchmark]
    public long GenericListSum()
    {
        var list = new List<int>(Count);
        for (var i = 0; i < Count; i++) list.Add(i);      // no boxing
        long sum = 0;
        foreach (var item in list) sum += item;
        return sum;
    }
}
