# ShopFlow.CSharpConcepts

A runnable .NET 10 console app that demonstrates every pure C# / .NET topic from the interview handbook
(sections 1-10) with small, heavily commented examples. It uses **no NuGet packages**.
Each demo method has a `/// <summary>` with the plain definition and the handbook section (e.g. "Handbook §6.4").
Read the source and the console output side by side.

## How to run

From the repository root:

```bash
dotnet run --project samples/ShopFlow.CSharpConcepts            # prints the topic list
dotnet run --project samples/ShopFlow.CSharpConcepts -- 6       # runs topic 6 only
dotnet run --project samples/ShopFlow.CSharpConcepts -- all     # runs every topic (a few seconds)
```

## Topics

| # | Handbook section | File | What it shows |
|---|------------------|------|---------------|
| 1 | §1 C# fundamentals (1.1-1.9) | `Topics/01_Fundamentals.cs` | value vs reference, boxing, strings, const/readonly, nullable, var/dynamic, ref/out/in, equality |
| 2 | §2 OOP (2.1-2.8) | `Topics/02_Oop.cs` | class/struct/record, pillars, abstract vs interface, override/new/sealed, statics, access modifiers, composition |
| 3 | §3 SOLID & patterns (3.1-3.4, 3.6, 3.7) | `Topics/03_SolidAndPatterns.cs` | SOLID before/after, Singleton, Factory, Strategy, Decorator, Observer, Adapter, Builder |
| 4 | §4 Collections & generics (4.1-4.5) | `Topics/04_CollectionsAndGenerics.cs` | collection choice + timing, Frozen, constraints, variance, yield, IAsyncEnumerable |
| 5 | §5 Delegates & LINQ (5.1-5.6) | `Topics/05_DelegatesAndLinq.cs` | Func/Action/Predicate, events, closures, extension methods, LINQ, deferred execution |
| 6 | §6 Async & threading (6.1-6.11) | `Topics/06_AsyncAndThreading.cs` | async/await, WhenAll/WhenAny, Parallel.ForEachAsync, cancellation, ValueTask, race conditions and fixes |
| 7 | §7 Memory (7.1-7.6) | `Topics/07_Memory.cs` | GC generations, IDisposable, dispose pattern, ArrayPool, Span, stackalloc, event leaks |
| 8 | §8 Exceptions (8.1-8.5) | `Topics/08_Exceptions.cs` | try/catch/finally, throw vs throw ex, custom, filters, Result<T> |
| 9 | §9 Modern C# (9.1-9.7) | `Topics/09_ModernCSharp.cs` | NRT, patterns, records, required, primary ctors, collection expressions, raw strings, `field`, extension members |
| 10 | §10 .NET platform (10.1-10.7) | `Topics/10_Platform.cs` | IL/JIT/AOT, runtime info, assemblies, reflection + custom attribute |

`Program.cs` registers the topics in a `Dictionary<int, (string Title, Func<Task> Run)>`.
`Topics/Print.cs` is a tiny console helper.

Notes: the timing demos (HashSet vs List, race condition) vary per machine; the "unsafe" counter may occasionally
get lucky and show the correct number. Sections 11+ (ASP.NET, EF Core, ...) are covered by the main ShopFlow app.
