using System;
using System.Runtime.InteropServices;
using MaterialWasm;

namespace MaterialRazorSite;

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
        MaterialSize.SetGlobal(Dom.GetStorage("material-size"));

        new PageRenderer(new Site()).Mount("#app");

        Console.WriteLine("[site] mounted the .razor control site");
    }
}
