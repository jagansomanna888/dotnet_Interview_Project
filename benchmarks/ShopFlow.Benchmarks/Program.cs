using BenchmarkDotNet.Running;

// BenchmarkSwitcher shows a menu of all benchmark classes in this assembly,
// or runs one directly:  dotnet run -c Release -- --filter *StringBuilding*
// Never trust timings from Debug builds or from a Stopwatch around one call:
// BenchmarkDotNet warms up the JIT, runs many iterations and reports mean, error and allocations.
BenchmarkSwitcher.FromAssembly(typeof(Program).Assembly).Run(args);
