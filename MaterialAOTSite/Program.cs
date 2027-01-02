using System;
using System.Runtime.InteropServices;
using MaterialWasm;
using MaterialThreads;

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
    private static void Start() => Env.Load(Render);

    private static void Render()
    {
        MaterialTheme.Apply(ThemeMode.Light, Accent.Violet);
        MaterialSize.SetGlobal(Dom.GetStorage("material-size"));
        Ui.UseNotifier(new Snackbar("Welcome to MaterialWasm.", "Dismiss"));
#if !DEBUG
        BackgroundWork.Start("aot");
#endif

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

        var drawer = Chrome.Drawer();
        var appBar = Chrome.AppBar(drawer);

        var site = Dom.Div("md-site");
        site.Add(appBar.Root);
        site.Add(drawer.Root);

        var main = Dom.Create("main", "md-main");
        site.Add(main);
        site.Add(Chrome.Footer());

        // The demo shows every control at once, so it asks for no sign-in. A real
        // app holds the page back with `new PageGate().Add(site)`, and the demo
        // answers that API in the page.
        Dom.Mount("#app", site);

        // The bar and the drawer paint first. The sections arrive one per tick,
        // so the page is usable before the last section exists.
        var sections = new Func<DomNode>[]
        {
            Overview.Create,
            InstallSection.Create,
            Catalog.CreateIndex,
            Catalog.Create,
            FormsSection.Create,
            DataSection.Create,
            ThemingSection.Create,
            SizeSection.Create,
            IconsSection.Create,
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
