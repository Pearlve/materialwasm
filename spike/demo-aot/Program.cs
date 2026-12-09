using MaterialWasm;

namespace MaterialSite;

public static class App
{
    /// <summary>
    /// The page loads the module, and the runtime calls this. There is no
    /// exported entry point: in this toolchain an export thunk cannot call a
    /// [UnmanagedCallersOnly] method, so the demo starts from Main.
    /// </summary>
    public static void Main()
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
}
