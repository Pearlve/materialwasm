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
        main.Add(Overview.Create());
        main.Add(ComponentsSection.Create());
        main.Add(FormsSection.Create());
        main.Add(DataSection.Create());
        main.Add(ThemingSection.Create());
        site.Add(main);
        site.Add(Chrome.Footer());

        Dom.Mount("#app", site);
    }

    [JSExport("stop")]
    public static void Stop()
    {
    }
}
