using System;
using System.Collections.Generic;
using System.Runtime.InteropServices;
using MaterialWasm;
using Microsoft.AspNetCore.Components;
using Microsoft.AspNetCore.Components.Web;
using SpikeApp;

namespace SpikeRazor;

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

        var page = new PageRenderer(new Counter { Title = "Spike" });
        page.Mount("#app");

        // The control that `material add button --razor` copied into this project.
        var copied = new PageRenderer(new SpikeRazor.Components.Material.Button
        {
            ChildContent = builder => builder.AddContent(0, "Save"),
            OnClick = EventCallback.Factory.Create<MouseEventArgs>(null!, _ => Console.WriteLine("[spike] the copied button fired")),
            Attributes = new Dictionary<string, object> { ["aria-label"] = "Save the form" },
        });
        copied.Mount("#copied");

        Console.WriteLine("[spike] mounted the .razor page and the copied control");
    }
}
