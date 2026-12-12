using System;
using System.Runtime.InteropServices;
using MaterialWasm;

namespace MaterialSite;

public static unsafe class App
{
    /// <summary>
    /// The runtime calls this on load. It hands the page a pointer to
    /// <see cref="Start"/>, so the page calls C# through
    /// <c>Module.onMaterialStart</c>.
    /// </summary>
    public static void Main()
    {
        Aot.SetStart(&Start);
        Console.WriteLine("[demo] Main ran. The page starts through Module.onMaterialStart.");
    }

    [UnmanagedCallersOnly]
    private static void Start()
    {
        MaterialTheme.Apply(ThemeMode.Light, Accent.Violet);
        Ui.UseNotifier(new Snackbar("Welcome to MaterialWasm.", "Dismiss"));

        // The demo has no API, so the page answers the sign-in itself. A real
        // app removes this and sets AuthApi.BaseUrl, or API_URL in the settings.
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

        var drawer = Chrome.Drawer();
        var appBar = Chrome.AppBar(drawer);

        var site = Dom.Div("md-site");
        site.Add(appBar.Root);
        site.Add(drawer.Root);

        var main = Dom.Create("main", "md-main");
        site.Add(main);
        site.Add(Chrome.Footer());

        // The gate shows the page only to a person who signed in. The demo
        // answers the sign-in in the page, so ada@example.com opens it.
        var gate = new PageGate().Note("Try ada@example.com with any password.");
        gate.Add(site);
        gate.Check();

        Dom.Mount("#app", gate.Root);

        // The bar and the drawer paint first. The sections arrive one per tick,
        // so the page is usable before the last section exists.
        var sections = new Func<DomNode>[]
        {
            Overview.Create,
            ComponentsSection.Create,
            FormsSection.Create,
            DataSection.Create,
            HttpSample.Create,
            ThemingSection.Create,
        };
        var next = 0;

        void Next()
        {
            if (next >= sections.Length) return;
            main.Add(sections[next++]());
            Dom.After(1, Next);
        }

        Dom.After(1, Next);
    }
}
