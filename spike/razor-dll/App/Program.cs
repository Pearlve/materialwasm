using System;
using System.Runtime.InteropServices;
using MaterialWasm;

namespace RazorDllApp;

public static unsafe class App
{
    public static void Main()
    {
        Aot.SetStart(&Start);
    }

    [UnmanagedCallersOnly]
    private static void Start()
    {
        MaterialTheme.Apply(ThemeMode.Light, Accent.Violet);

        var page = new PageRenderer(new Home());
        page.Mount("#app");

        Console.WriteLine("[page] mounted the page with the controls DLL");
    }
}
