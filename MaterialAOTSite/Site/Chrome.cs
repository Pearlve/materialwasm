using MaterialWasm;

namespace MaterialSite;

internal static class Chrome
{
    private const string ProjectUrl = "https://github.com/Pearlve/materialwasm";
    private const string BackendNote = "Built with NativeAOT-LLVM";
    private const string TargetPill = "browser-wasm";

    public static ThemeToggle? Toggle { get; private set; }

    public static TopAppBar AppBar(NavigationDrawer drawer)
    {
        var bar = new TopAppBar("MaterialWasm", drawer.Toggle);
        bar.Leading.Add(Mark());

        Nav("Overview", "./");
        Nav("Install", "install");
        Nav("Components", "components");
        Nav("Forms", "forms");
        Nav("Data", "data");
        Nav("Theming", "theming");
        Nav("Size", "size");
        Nav("Icons", "icons");

        var github = Dom.Create("a", "md-button md-button--outlined md-button--small md-app-bar__github");
        github.SetAttr("href", ProjectUrl)
              .SetAttr("target", "_blank")
              .SetAttr("rel", "noreferrer");
        github.Add(Icons.Create("code", "md-icon md-button__icon"));
        github.Add(Dom.Span("md-button__label", "GitHub"));
        bar.Actions.Add(github);

        var size = new Segmented(new[] { "Small", "Normal", "Large" }, (int)MaterialSize.Global, index =>
        {
            MaterialSize.SetGlobal((ControlSize)index);
            Dom.SetStorage("material-size", MaterialSize.Name(MaterialSize.Global));
        }).Size(ControlSize.Small);
        size.Root.Class("md-size-switcher").Aria("label", "Global control size").SetAttr("title", "Global control size");
        bar.AddAction(size.Root);

        Toggle = new ThemeToggle();
        bar.AddAction(Toggle.Button.Root);
        return bar;

        void Nav(string label, string href)
        {
            bar.Nav.Add(Dom.Link("md-app-bar__link", href, label));
        }
    }

    public static NavigationDrawer Drawer()
    {
        var drawer = new NavigationDrawer();
        drawer.Header.Add(Logo(true));
        drawer.Header.Add(Ui.Pill("v1.0 · Material 3", "md-pill--primary"));

        drawer.AddSection("Explore");
        PageItem("home", "Overview", "overview", "./", true);
        PageItem("download", "Installation", "install", "install");
        PageItem("widgets", "Components", "components", "components");
        PageItem("edit_note", "Forms", "forms", "forms");
        PageItem("table_chart", "Data display", "data", "data");
        PageItem("palette", "Theming", "theming", "theming");
        PageItem("tune", "Global size", "size", "size");
        PageItem("star", "Icons", "icons", "icons");

        // Every control, so one click jumps to its card and its code. The
        // search box in the header filters the list.
        var filter = Catalog.AddToDrawer(drawer);
        var search = new SearchBar("Search controls", query => filter(query));
        drawer.Header.Add(search.Root);

        drawer.AddSection("Resources");
        drawer.AddExternalItem("code", "MaterialWasm on GitHub", "https://github.com/Pearlve/materialwasm");
        drawer.AddExternalItem("code", "MaterialAOTWasm on NuGet", "https://www.nuget.org/packages/MaterialAOTWasm");

        var note = Dom.Div("md-stack");
        note.Add(Dom.Span("md-text-xs", BackendNote));
        note.Add(Dom.Span("md-text-xs md-muted", "C# → WebAssembly · no JS runtime"));
        drawer.Footer.Add(note);
        return drawer;

        void PageItem(string icon, string label, string targetId, string href, bool active = false)
        {
            var item = drawer.AddItem(icon, label, targetId, active);
            item.SetAttr("href", href);
        }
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
            "A Material Design 3 component library written in C#, compiled ahead of time. One wasm module, no JavaScript framework."));
        var pills = Dom.Div("md-row");
        pills.Add(Ui.Pill("C# 15", "md-pill--primary"));
        pills.Add(Ui.Pill(TargetPill));
        brand.Add(pills);
        grid.Add(brand);

        grid.Add(Column(
            "Explore",
            new[] { "Overview", "Installation", "Components", "Forms", "Data display", "Theming", "Global size", "Icons" },
            new[] { "./", "install", "components", "forms", "data", "theming", "size", "icons" }));

        grid.Add(Column(
            "Project",
            new[] { "MaterialWasm on GitHub", "MaterialAOTWasm on NuGet", "Ahead-of-time readme", "Roadmap", "Migration guide" },
            new[]
            {
                "https://github.com/Pearlve/materialwasm",
                "https://www.nuget.org/packages/MaterialAOTWasm",
                "https://github.com/Pearlve/materialwasm/tree/open-runtime/MaterialAOTWasm",
                "https://github.com/Pearlve/materialwasm/blob/open-runtime/ROADMAP.md",
                "https://github.com/Pearlve/materialwasm/blob/open-runtime/MIGRATIONS.md",
            },
            external: true));

        grid.Add(Column(
            "Built with",
            new[] { "Material 3 tokens", "Inline SVG icons", "Native dialog", "CSS color-mix" },
            new[] { "theming", "components", "components", "components" }));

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
        logo.SetAttr("href", "./");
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
