using System;
using MaterialWasm;
using System.Runtime.InteropServices.JavaScript;

namespace MaterialSite;

public static partial class App
{
    [JSExport("start")]
    public static void Start()
    {
        MaterialTheme.Apply(ThemeMode.Light, Accent.Violet);
        Ui.UseNotifier(new Snackbar("Welcome to MaterialWasm.", "Dismiss"));

        var drawer = Chrome.Drawer();
        var appBar = Chrome.AppBar(drawer);

        var site = Dom.Div("md-site");
        site.Add(appBar.Root);
        site.Add(drawer.Root);

        var main = Dom.Create("main", "md-main");
        site.Add(main);
        site.Add(Chrome.Footer());

        Dom.Mount("#app", site);

        // The bar and the drawer paint first. The sections arrive one per tick,
        // so the page is usable before the last section exists.
        var sections = new Func<DomNode>[]
        {
            Overview.Create,
            ComponentsSection.Create,
            FormsSection.Create,
            DataSection.Create,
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

    [JSExport("stop")]
    public static void Stop()
    {
    }
}
