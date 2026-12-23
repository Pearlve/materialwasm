using System;
using System.Runtime.InteropServices;
using MaterialWasm;
using Microsoft.AspNetCore.Components;
using Microsoft.AspNetCore.Components.Rendering;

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

        // The component model and the renderer this repository owns. The router
        // shows the page from the generated tables inside its layout.
        new PageRenderer(new Host()).Mount("#app");

        Console.WriteLine("[site] mounted the .razor control site");
    }

    /// <summary>The host: the hash router with the generated route and layout tables.</summary>
    private sealed class Host : ComponentBase
    {
        protected override void BuildRenderTree(RenderTreeBuilder builder)
        {
            builder.OpenComponent<Router>(0);
            builder.AddComponentParameter(1, nameof(Router.Routes), MaterialRouteTable.All);
            builder.AddComponentParameter(2, nameof(Router.Layouts), (Func<string?, RenderFragment, RenderFragment>)MaterialLayoutTable.Wrap);
            builder.CloseComponent();
        }
    }
}
