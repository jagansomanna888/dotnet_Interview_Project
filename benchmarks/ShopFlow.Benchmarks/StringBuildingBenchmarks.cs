using System.Text;
using BenchmarkDotNet.Attributes;

namespace ShopFlow.Benchmarks;

/// <summary>
/// Proves Handbook §1.4: strings are immutable, so "+=" in a loop creates a new string every time,
/// while StringBuilder edits one buffer. [MemoryDiagnoser] adds an "Allocated" column to the results.
/// </summary>
[MemoryDiagnoser]
public class StringBuildingBenchmarks
{
    [Params(10, 1_000)]
    public int LineCount { get; set; }

    /// <summary>Builds an invoice text with string concatenation (the slow way).</summary>
    [Benchmark(Baseline = true)]
    public string Concatenation()
    {
        var invoice = string.Empty;
        for (var i = 0; i < LineCount; i++)
            invoice += $"Line {i}: Product-{i} x 2\n";   // allocates a brand-new string each iteration
        return invoice;
    }

    /// <summary>Same output with StringBuilder (one growing buffer).</summary>
    [Benchmark]
    public string Builder()
    {
        var sb = new StringBuilder();
        for (var i = 0; i < LineCount; i++)
            sb.Append("Line ").Append(i).Append(": Product-").Append(i).Append(" x 2\n");
        return sb.ToString();
    }
}
