using System.Runtime.InteropServices;
using MaterialWasm;

namespace MaterialSite;

public static unsafe class App
{
    /// <summary>
    /// The runtime calls this on load. It hands the page a pointer to
    /// <see cref="Start"/>, so the page calls C# the same way the NetWasm
    /// build does: <c>Module.md_start()</c>.
    /// </summary>
    public static void Main()
    {
        DomBackend.SetStart(&Start);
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
        main.Add(Overview.Create());
        main.Add(ComponentsSection.Create());
        main.Add(FormsSection.Create());
        main.Add(DataSection.Create());
        main.Add(HttpSample.Create());
        main.Add(ThemingSection.Create());
        site.Add(main);
        site.Add(Chrome.Footer());

        Dom.Mount("#app", site);
    }
}
