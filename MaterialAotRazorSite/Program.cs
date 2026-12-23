using System;
using System.Runtime.InteropServices;
using MaterialWasm;
#if MATERIAL_REAL_PATH
using System.Collections.Generic;
using Microsoft.AspNetCore.Components;
using Microsoft.AspNetCore.Components.Rendering;
using MaterialWasm.Real;
#endif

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

        // The demo has no API, so the page answers the sign-in itself. A real
        // app removes this and sets AuthApi.BaseUrl from its own settings.
        AuthApi.BaseUrl = "demo";
        AuthApi.UseCookie();
        AuthApi.Send = (request, done) =>
        {
            if (request.Url.EndsWith("/auth/login", StringComparison.Ordinal))
            {
                done(request.Body is not null && request.Body.Contains("ada@example.com")
                    ? new AuthAnswer { Status = 200, Body = "{\"id\":\"1\",\"name\":\"Ada Lovelace\",\"roles\":[\"Admin\"]}" }
                    : new AuthAnswer { Status = 401 });
                return;
            }

            if (request.Url.EndsWith("/auth/logout", StringComparison.Ordinal))
            {
                done(new AuthAnswer { Status = 204 });
                return;
            }

            done(new AuthAnswer { Status = 401 });
        };

#if MATERIAL_REAL_PATH
        // The real component model, with the renderer that applies the edits of
        // each batch. The router shows the site at "#/" and the accounts demo
        // at "#/accounts".
        new FrameRenderer(new SiteHost(), Dom.Div(), Args).Mount("#app");

        Console.WriteLine("[site] mounted the .razor control site on the real model");
#else
        new PageRenderer(new Site()).Mount("#app");

        Console.WriteLine("[site] mounted the .razor control site");
#endif
    }

#if MATERIAL_REAL_PATH
    /// <summary>The host component: the generated tables on the router.</summary>
    private sealed class SiteHost : ComponentBase
    {
        protected override void BuildRenderTree(RenderTreeBuilder builder)
        {
            builder.OpenComponent<Router>(0);
            builder.AddComponentParameter(1, nameof(Router.Routes), MaterialRouteTable.All);
            builder.AddComponentParameter(2, nameof(Router.Layouts), (Func<string?, RenderFragment, RenderFragment>)MaterialLayoutTable.Wrap);
            builder.CloseComponent();
        }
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
#endif
}
