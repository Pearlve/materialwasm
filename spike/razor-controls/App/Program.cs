using System;
using System.Runtime.InteropServices;
using MaterialWasm;

namespace RazorControls;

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

        Console.WriteLine("[page] mounted the control page");
    }
}
