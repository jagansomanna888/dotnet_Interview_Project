using System.Reflection;
using System.Runtime.CompilerServices;
using System.Runtime.InteropServices;

namespace ShopFlow.CSharpConcepts.Topics;

/// <summary>Marks a property whose value must be hidden in logs. Read later via reflection. Handbook §10.7.</summary>
[AttributeUsage(AttributeTargets.Property)]
internal sealed class MaskAttribute(int visibleChars = 0) : Attribute
{
    public int VisibleChars { get; } = visibleChars;
}

/// <summary>
/// Topic 10 - The .NET platform: compilation, runtime, reflection and attributes. Handbook §10.
/// </summary>
public static class Topic10Platform
{
    public static Task RunAsync()
    {
        CompilationModel();
        RuntimeInfo();
        ManagedVsUnmanaged();
        AssemblyInfo();
        Reflection();
        return Task.CompletedTask;
    }

    /// <summary>
    /// C# source -> (Roslyn compiler) -> IL + metadata in an assembly (.dll/.exe) -> (JIT compiler at run
    /// time) -> native machine code. JIT compiles each method on its first call (tiered: quick first, optimised
    /// when hot). ReadyToRun pre-compiles to native code to start faster (still has a JIT for the rest).
    /// Native AOT compiles everything ahead of time into one native executable: very fast start and small memory,
    /// but no run-time code generation, limited reflection, trimming rules. Handbook §10.1.
    /// </summary>
    private static void CompilationModel()
    {
        Print.Header("10.1 Compile -> IL -> JIT, ReadyToRun, Native AOT");
        Console.WriteLine($"RuntimeFeature.IsDynamicCodeSupported = {RuntimeFeature.IsDynamicCodeSupported} (false when published as Native AOT)");
        Console.WriteLine($"RuntimeFeature.IsDynamicCodeCompiled  = {RuntimeFeature.IsDynamicCodeCompiled} (true = JIT is in use)");
        // 10.2 - CLR = the runtime (JIT, GC, type safety). CTS = Common Type System (int is System.Int32 in every
        // .NET language). CLS = Common Language Specification (rules for cross-language compatible APIs).
        // BCL = Base Class Library (System.*, collections, IO, LINQ).
    }

    /// <summary>
    /// Runtime facts printed from the running process. .NET (Core) is cross-platform and open source; .NET
    /// Framework 4.x is Windows-only and in maintenance mode. .NET Standard was a shared API contract for
    /// libraries to target both - today new libraries just target a current .NET (e.g. net10.0). Handbook §10.2, §10.4, §10.5.
    /// </summary>
    private static void RuntimeInfo()
    {
        Print.Header("10.2/10.4 Runtime information");
        Console.WriteLine($"Framework description : {RuntimeInformation.FrameworkDescription}");
        Console.WriteLine($"Environment.Version   : {Environment.Version}");
        Console.WriteLine($"OS / architecture     : {RuntimeInformation.OSDescription} / {RuntimeInformation.ProcessArchitecture}");
        Console.WriteLine($"Runtime identifier    : {RuntimeInformation.RuntimeIdentifier}");
        Console.WriteLine($"64-bit process        : {Environment.Is64BitProcess}, processors: {Environment.ProcessorCount}");
    }

    /// <summary>
    /// Managed code runs under the CLR: automatic memory management, type safety, bounds checks. Unmanaged code
    /// (C/C++, OS APIs) is outside it: you manage memory yourself. P/Invoke ([DllImport] / [LibraryImport])
    /// calls unmanaged functions; wrap raw handles in SafeHandle. Handbook §10.3, §7.1.
    /// </summary>
    private static void ManagedVsUnmanaged()
    {
        Print.Header("10.3 Managed vs unmanaged, GC settings");
        Console.WriteLine($"GC mode: {(System.Runtime.GCSettings.IsServerGC ? "Server GC (many heaps, throughput; ASP.NET on multi-core servers)" : "Workstation GC (one heap, low latency; default for desktop/console)")}");
        Console.WriteLine($"Latency mode: {System.Runtime.GCSettings.LatencyMode}; concurrent GC setting in csproj: <ConcurrentGarbageCollection>, <ServerGarbageCollector>");
        Console.WriteLine($"Managed heap right now: {GC.GetTotalMemory(false) / 1024:N0} KB");
        // Example P/Invoke declaration (not called here, so it works on every OS):
        //   [LibraryImport("kernel32.dll")] private static partial uint GetCurrentThreadId();
        // Unsafe pointers need <AllowUnsafeBlocks>true</AllowUnsafeBlocks>; this project keeps it false (see csproj).
    }

    /// <summary>
    /// An assembly = one compiled .dll/.exe: IL, metadata and a manifest (name, version, references).
    /// Packages come from NuGet; the .csproj lists them; Central Package Management (Directory.Packages.props)
    /// keeps versions in one place. This sample references NO packages. Handbook §10.6.
    /// </summary>
    private static void AssemblyInfo()
    {
        Print.Header("10.6 Assemblies");
        var asm = Assembly.GetExecutingAssembly();
        var name = asm.GetName();
        Console.WriteLine($"Assembly: {name.Name}, version {name.Version}");
        Console.WriteLine($"Referenced assemblies: {asm.GetReferencedAssemblies().Length}; types in this assembly: {asm.GetTypes().Length}");
        Console.WriteLine($"Entry point: {asm.EntryPoint?.DeclaringType?.Name}.{asm.EntryPoint?.Name}  (compiler-generated for top-level statements)");
    }

    private class CustomerDto
    {
        public string Name { get; set; } = "Asha";
        [Mask(4)] public string CardNumber { get; set; } = "4111111111111111";
        [Mask] public string Password { get; set; } = "Secret@123";
        public decimal Balance { get; set; } = 250.50m;
    }

    /// <summary>
    /// Reflection reads type metadata at run time (properties, attributes, methods) and can even call them.
    /// Attributes attach metadata to code; frameworks read them via reflection (e.g. [Authorize], [Required]).
    /// Cost: slower than direct calls and awkward with trimming/Native AOT (use source generators instead).
    /// Handbook §10.7.
    /// </summary>
    private static void Reflection()
    {
        Print.Header("10.7 Reflection and custom [Mask] attribute");
        var dto = new CustomerDto();
        Type type = typeof(CustomerDto);                    // same as dto.GetType()
        Console.WriteLine($"Type {type.Name} has {type.GetProperties().Length} public properties:");
        foreach (var prop in type.GetProperties())
        {
            var mask = prop.GetCustomAttribute<MaskAttribute>();
            string raw = Convert.ToString(prop.GetValue(dto), System.Globalization.CultureInfo.InvariantCulture) ?? "";
            string shown = mask is null ? raw
                : new string('*', Math.Max(0, raw.Length - mask.VisibleChars)) + raw[^Math.Min(mask.VisibleChars, raw.Length)..];
            Console.WriteLine($"  {prop.Name,-11} ({prop.PropertyType.Name,-7}) {(mask is null ? "" : "[Mask] ")}-> {shown}");
        }
    }
}
