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
