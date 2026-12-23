using System;
using System.Collections.Generic;
using System.Runtime.InteropServices;
using MaterialWasm;
using MaterialWasm.Real;
using Microsoft.AspNetCore.Components;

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

        // The real component model, with the renderer that applies the edits of
        // each batch.
        new FrameRenderer(new Site(), Dom.Div(), Args).Mount("#app");

        Console.WriteLine("[site] mounted the .razor control site on the real model");
    }

    /// <summary>
    /// The arguments of an event whose type this repository owns. The renderer
    /// cannot name the type, so the app makes it from the fields of the event: a
    /// details element that opens or closes sends its state.
    /// </summary>
    private static EventArgs? Args(Type type, string eventName, Dictionary<string, string> fields)
    {
        // A details element reports its state as a toggle, and the accordion and
        // the expansion card read that state from ToggleEventArgs.
        if (eventName == "toggle")
        {
            return new ToggleEventArgs
            {
                Open = fields.TryGetValue("open", out var open) && open == "1",
            };
        }

        return null;
    }
}
