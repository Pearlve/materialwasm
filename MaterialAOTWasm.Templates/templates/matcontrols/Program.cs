using System;
using System.Runtime.InteropServices;
using MaterialWasm;

namespace MaterialAotRazorApp;

public static unsafe class Program
{
    /// <summary>
    /// Runs when the module loads. It hands the page a pointer to
    /// <see cref="Start"/>, so the page calls C# through
    /// <c>Module.onMaterialStart</c>.
    /// </summary>
    public static void Main()
    {
        Aot.SetStart(&Start);
        Aot.Log("Main ran.");
    }

    [UnmanagedCallersOnly]
    private static void Start()
    {
        MaterialTheme.Apply(ThemeMode.Light, Accent.Violet);

        // The page is a .razor file. The renderer paints it into #app.
        new PageRenderer(new App()).Mount("#app");

        Console.WriteLine("[app] mounted the page with the controls DLL");
    }
}
