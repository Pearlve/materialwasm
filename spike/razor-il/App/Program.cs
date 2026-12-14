using System;
using System.Collections.Generic;
using System.Runtime.InteropServices;
using MaterialWasm;
using Microsoft.AspNetCore.Components;
using Microsoft.AspNetCore.Components.Rendering;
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

        // A page holds one renderer, and one renderer holds one page. A second
        // renderer puts the first page away, so this page holds both the counter
        // and the copied control. The copied button rides in the page's tree.
        new PageRenderer(new Counter
        {
            Title = "Spike",
            Extra = Copied,
        }).Mount("#app");

        Console.WriteLine("[spike] mounted the .razor page and the copied control");
    }

    /// <summary>
    /// The control that `material add button --razor` copied into this project.
    /// </summary>
    private static void Copied(RenderTreeBuilder builder)
    {
        builder.OpenComponent<SpikeRazor.Components.Material.Button>(0);
        builder.AddComponentParameter(1, "ChildContent",
            (RenderFragment)(content => content.AddContent(0, "Save")));
        builder.AddComponentParameter(2, "OnClick",
            EventCallback.Factory.Create<MouseEventArgs>(null!, _ => Console.WriteLine("[spike] the copied button fired")));
        builder.AddComponentParameter(3, "Attributes",
            new Dictionary<string, object> { ["aria-label"] = "Save the form" });
        builder.CloseComponent();
    }
}
