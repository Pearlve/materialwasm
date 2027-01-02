using System;
using System.Collections.Generic;
using System.Runtime.InteropServices;
using MaterialWasm;
using MaterialThreads;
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
#if !DEBUG
        BackgroundWork.Start("razor");
#endif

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
            builder.AddComponentParameter(3, nameof(Router.Redirects), Redirects);
            builder.AddComponentParameter(4, nameof(Router.Guards), Guards);
            builder.AddComponentParameter(5, nameof(Router.Stopped), Stopped);
            builder.CloseComponent();
        }

        /// <summary>An old path that sends the browser to the gated page.</summary>
        private static readonly IReadOnlyDictionary<string, string> Redirects =
            new Dictionary<string, string> { ["/old-gated"] = "/gated" };

        /// <summary>Stops the gated page, unless the address asks to open the gate.</summary>
        private static readonly IReadOnlyList<NavigationGuard> Guards = new NavigationGuard[]
        {
            (path, _) => path == "/gated" ? NavigationResult.Stop : NavigationResult.Allow,
        };

        /// <summary>The message a stopped page shows, with a link to the open address.</summary>
        private static RenderFragment Stopped => builder =>
        {
            builder.OpenElement(0, "div");
            builder.AddAttribute(1, "class", "md-container");
            builder.OpenElement(2, "p");
            builder.AddAttribute(3, "id", "site-gate");
            builder.AddAttribute(4, "class", "md-text");
            builder.AddContent(5, "This page is gated. ");
            builder.OpenElement(6, "a");
            builder.AddAttribute(7, "href", "#/gated?open=1");
            builder.AddContent(8, "Open the gate");
            builder.CloseElement();
            builder.CloseElement();
            builder.CloseElement();
        };
    }
}
