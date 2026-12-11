using MaterialWasm;

namespace MaterialSite;

internal static class Chrome
{
    // The ahead-of-time build compiles this same file, but the page must not
    // name NetWasm: MaterialAOTSite sets MATERIAL_AOT.
#if MATERIAL_AOT
    private const string ProjectUrl = "https://github.com/Pearlve/materialwasm";
    private const string BackendNote = "Built with NativeAOT-LLVM";
    private const string TargetPill = "browser-wasm";
#else
    private const string ProjectUrl = "https://github.com/zion-sati/netwasm";
    private const string BackendNote = "Built with NetWasm";
    private const string TargetPill = "net10.0-netwasm";
#endif

    public static ThemeToggle? Toggle { get; private set; }

    public static TopAppBar AppBar(NavigationDrawer drawer)
    {
        var bar = new TopAppBar("MaterialWasm", drawer.Toggle);
        bar.Leading.Add(Mark());

        bar.AddNav("Overview", "overview");
        bar.AddNav("Components", "components");
        bar.AddNav("Forms", "forms");
        bar.AddNav("Data", "data");
        bar.AddNav("Theming", "theming");

        var github = Dom.Create("a", "md-button md-button--outlined md-button--small md-app-bar__github");
        github.SetAttr("href", ProjectUrl)
              .SetAttr("target", "_blank")
              .SetAttr("rel", "noreferrer");
        github.Add(Icons.Create("code", "md-icon md-button__icon"));
        github.Add(Dom.Span("md-button__label", "GitHub"));
        bar.Actions.Add(github);

        Toggle = new ThemeToggle();
        bar.AddAction(Toggle.Button.Root);
        return bar;
    }

    public static NavigationDrawer Drawer()
    {
        var drawer = new NavigationDrawer();
        drawer.Header.Add(Logo(true));
        drawer.Header.Add(Ui.Pill("v1.0 · Material 3", "md-pill--primary"));

        drawer.AddSection("Explore");
        drawer.AddItem("home", "Overview", "overview", true);
        drawer.AddItem("widgets", "Components", "components");
        drawer.AddItem("edit_note", "Forms", "forms");
        drawer.AddItem("table_chart", "Data display", "data");
        drawer.AddItem("palette", "Theming", "theming");

        // Every control, so one click jumps to its card and its code.
        Catalog.AddToDrawer(drawer);

        drawer.AddSection("Resources");
        drawer.AddExternalItem("code", "MaterialWasm on GitHub", "https://github.com/Pearlve/materialwasm");
#if MATERIAL_AOT
        drawer.AddExternalItem("code", "MaterialAOTWasm on NuGet", "https://www.nuget.org/packages/MaterialAOTWasm");
#else
        drawer.AddExternalItem("code", "NetWasm on GitHub", "https://github.com/zion-sati/netwasm");
        drawer.AddExternalItem("description", "NetWasm docs", "https://github.com/zion-sati/netwasm/blob/main/docs/README.md");
        drawer.AddExternalItem("extension", "NetWasm.UI", "https://github.com/matengo/NetWasm.UI");
#endif

        var note = Dom.Div("md-stack");
        note.Add(Dom.Span("md-text-xs", BackendNote));
        note.Add(Dom.Span("md-text-xs md-muted", "C# → WebAssembly · no JS runtime"));
        drawer.Footer.Add(note);
        return drawer;
    }

    public static DomNode Footer()
    {
        var footer = Dom.Create("footer", "md-footer");
        var container = Container.Create();
        var grid = Dom.Div("md-footer__grid");

        var brand = Dom.Div("md-footer__brand");
        brand.Add(Logo(false));
        brand.Add(Dom.Paragraph(
            string.Empty,
#if MATERIAL_AOT
            "A Material Design 3 component library written in C#, compiled ahead of time. One wasm module, no JavaScript framework."));
#else
            "A Material Design 3 component library written in C#, rendered through NetWasm's page host. One wasm module, no JavaScript framework."));
#endif
        var pills = Dom.Div("md-row");
        pills.Add(Ui.Pill("C# 15", "md-pill--primary"));
        pills.Add(Ui.Pill(TargetPill));
        brand.Add(pills);
        grid.Add(brand);

        grid.Add(Column(
            "Explore",
            new[] { "Overview", "Components", "Forms", "Data display", "Theming" },
            new[] { "#overview", "#components", "#forms", "#data", "#theming" }));

        grid.Add(Column(
            "Project",
#if MATERIAL_AOT
            new[] { "MaterialWasm on GitHub", "MaterialAOTWasm on NuGet", "Ahead-of-time readme" },
            new[]
            {
                "https://github.com/Pearlve/materialwasm",
                "https://www.nuget.org/packages/MaterialAOTWasm",
                "https://github.com/Pearlve/materialwasm/tree/open-runtime/MaterialAOTWasm",
            },
#else
            new[] { "MaterialWasm on GitHub", "NetWasm compiler", "NetWasm docs", "NetWasm.UI" },
            new[]
            {
                "https://github.com/Pearlve/materialwasm",
                "https://github.com/zion-sati/netwasm",
                "https://github.com/zion-sati/netwasm/blob/main/docs/README.md",
                "https://github.com/matengo/NetWasm.UI",
            },
#endif
            external: true));

        grid.Add(Column(
            "Built with",
            new[] { "Material 3 tokens", "Inline SVG icons", "Native dialog", "CSS color-mix" },
            new[] { "#theming", "#components", "#components", "#components" }));

        container.Add(grid);

        var bottom = Dom.Div("md-footer__bottom");
        bottom.Add(Dom.Span(string.Empty, "© 2026 MaterialWasm. Independent Material Design implementation."));
        bottom.Add(Dom.Span(string.Empty, BackendNote + " · C# → WebAssembly"));
        container.Add(bottom);

        footer.Add(container);
        return footer;
    }

    private static DomNode Mark()
    {
        var mark = Dom.Div("md-logo__mark");
        mark.Add(Icons.Create("layers"));
        return mark;
    }

    private static DomNode Logo(bool drawer)
    {
        var logo = Dom.Create("a", drawer ? "md-logo md-logo--drawer" : "md-logo");
        logo.SetAttr("href", "#overview");
        logo.Add(Mark());

        var text = Dom.Div("md-logo__text");
        text.Add(Dom.Span("md-logo__name", "MaterialWasm"));
        text.Add(Dom.Span("md-logo__tag", "C# UI kit"));
        logo.Add(text);
        return logo;
    }

    private static DomNode Column(string title, string[] labels, string[] hrefs, bool external = false)
    {
        var column = Dom.Div("md-footer__col");
        column.Add(Dom.Create("h4", string.Empty, title));

        for (var i = 0; i < labels.Length; i++)
        {
            var link = Dom.Link(string.Empty, hrefs[i], labels[i]);
            if (external)
            {
                link.SetAttr("target", "_blank").SetAttr("rel", "noreferrer");
            }
            column.Add(link);
        }

        return column;
    }
}
