namespace ShopFlow.CSharpConcepts.Topics;

/// <summary>Tiny console helper so every demo prints the same style of header.</summary>
internal static class Print
{
    public static void Header(string title)
    {
        Console.WriteLine();
        Console.WriteLine($"--- {title} ---");
    }
}
