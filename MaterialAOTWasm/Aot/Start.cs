using System.Runtime.InteropServices;

namespace MaterialWasm;

/// <summary>
/// The two calls an ahead-of-time app needs from the library: hand the page a
/// pointer to the start method, and write a line to the browser console.
/// </summary>
public static unsafe class Aot
{
    /// <summary>
    /// Gives the page a C# method it calls when the module loads. The page
    /// reads it from <c>Module.onMaterialStart</c>, once.
    /// </summary>
    public static void SetStart(delegate* unmanaged<void> start)
    {
        MainThreadSynchronizationContext.UseWhenThreaded();
        DomBackend.SetStart(start);
    }

    /// <summary>Writes a line to the browser console.</summary>
    public static void Log(string text) => DomBackend.Log(text);

    /// <summary>Writes a line to the browser console as an error.</summary>
    public static void Error(string text) => DomBackend.Error(text);
}
