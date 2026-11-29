// Handbook §9.7 - top-level statements: no Main method / Program class needed.
// Usage:  dotnet run -- 6      runs topic 6
//         dotnet run -- all    runs every topic
//         dotnet run           prints the list
using ShopFlow.CSharpConcepts.Topics;

// Handbook §5.1 - Func<Task> is a delegate type: "a reference to any method that takes no
// arguments and returns a Task". Storing methods in a dictionary lets us pick one at run time
// without a long if/else chain.
var topics = new Dictionary<int, (string Title, Func<Task> Run)>
{
    [1] = ("C# fundamentals (§1)", Topic01Fundamentals.RunAsync),
    [2] = ("OOP (§2)", Topic02Oop.RunAsync),
    [3] = ("SOLID and design patterns (§3)", Topic03SolidAndPatterns.RunAsync),
    [4] = ("Collections and generics (§4)", Topic04CollectionsAndGenerics.RunAsync),
    [5] = ("Delegates, events and LINQ (§5)", Topic05DelegatesAndLinq.RunAsync),
    [6] = ("Async and threading (§6)", Topic06AsyncAndThreading.RunAsync),
    [7] = ("Memory management (§7)", Topic07Memory.RunAsync),
    [8] = ("Exceptions (§8)", Topic08Exceptions.RunAsync),
    [9] = ("Modern C# (§9)", Topic09ModernCSharp.RunAsync),
    [10] = (".NET platform (§10)", Topic10Platform.RunAsync),
};

void PrintMenu()
{
    Console.WriteLine("ShopFlow.CSharpConcepts - runnable examples for handbook sections 1-10");
    Console.WriteLine("Usage: dotnet run -- <number|all>");
    foreach (var (number, (title, _)) in topics)
        Console.WriteLine($"  {number,2}  {title}");
}

if (args.Length == 0)
{
    PrintMenu();
    return 0;
}

if (args[0].Equals("all", StringComparison.OrdinalIgnoreCase))
{
    foreach (var (number, entry) in topics)
    {
        Console.WriteLine();
        Console.WriteLine($"################ TOPIC {number}: {entry.Title} ################");
        await entry.Run();
    }
    return 0;
}

if (int.TryParse(args[0], out var chosen) && topics.TryGetValue(chosen, out var topic))
{
    Console.WriteLine($"################ TOPIC {chosen}: {topic.Title} ################");
    await topic.Run();
    return 0;
}

Console.WriteLine($"Unknown topic '{args[0]}'.");
PrintMenu();
return 1;
