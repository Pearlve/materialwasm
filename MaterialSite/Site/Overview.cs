using MaterialWasm;

namespace MaterialSite;

internal static class Overview
{
    public static DomNode Create()
    {
        var section = new Section("overview", "md-hero");
        var grid = Container.Create("md-hero__grid");
        grid.Add(Copy());
        grid.Add(Visual());
        section.Add(grid);

        var features = Container.Create("md-hero__features");
        features.Add(FeatureGrid());
        section.Add(features);
        return section.Root;
    }

    private static DomNode Copy()
    {
        var copy = Dom.Div("md-hero__copy");

        var eyebrow = Dom.Span("md-eyebrow");
        eyebrow.Add(Icons.Create("auto_awesome"));
        eyebrow.Add(Dom.Span(string.Empty, "Material Design 3 · C# → WebAssembly"));
        copy.Add(eyebrow);

        var title = Dom.Create("h1", "md-display");
        title.SetHtml("Design like <span class=\"md-gradient\">Material</span>.<br>Build in C#.");
        copy.Add(title);

        copy.Add(Dom.Paragraph(
            "md-hero__lead",
#if MATERIAL_AOT
            "A complete Material 3 component library for C#, compiled ahead of time: buttons, fields, navigation, dialogs, data tables and theming. Compose it in C#, and ship a single wasm module."));
#else
            "A complete Material 3 component library for NetWasm: buttons, fields, navigation, dialogs, data tables and theming. Compose it in C#, render to the DOM, and ship a single wasm module."));
#endif

        var actions = Dom.Div("md-hero__actions");
        actions.Add(new Button("Explore components", ButtonVariant.Filled, () => Dom.ScrollTo("components"), "widgets").Large().Root);

        var docs = Dom.Create("a", "md-button md-button--outlined md-button--large");
        docs.SetAttr("href", "https://github.com/Pearlve/materialwasm")
            .SetAttr("target", "_blank")
            .SetAttr("rel", "noreferrer");
        docs.Add(Icons.Create("open_in_new", "md-icon md-button__icon"));
        docs.Add(Dom.Span("md-button__label",
#if MATERIAL_AOT
            "NuGet package"));
#else
            "NetWasm docs"));
#endif
        actions.Add(docs);
        copy.Add(actions);

        var stats = Dom.Div("md-hero__stats");
        stats.Add(Stat("26+", "Material controls"));
        stats.Add(Stat("2", "Color schemes"));
        stats.Add(Stat("5", "Accent palettes"));
        stats.Add(Stat("0", "JS frameworks"));
        copy.Add(stats);

        return copy;
    }

    private static DomNode Visual()
    {
        var visual = Dom.Div("md-hero__visual");
        var window = Dom.Div("md-window");

        var bar = Dom.Div("md-window__bar");
        bar.Add(Dom.Span("md-window__dot"));
        bar.Add(Dom.Span("md-window__dot"));
        bar.Add(Dom.Span("md-window__dot"));
        bar.Add(Dom.Span("md-window__title", "material-site · C#"));
        window.Add(bar);

        var body = Dom.Div("md-window__body");

        var top = Dom.Div("md-mini-bar");
        top.Add(new Avatar("MW").Root);
        top.Add(Dom.Span("md-mini-bar__title", "Project overview"));
        top.Add(Dom.Div("md-mini-bar__spacer"));
        var live = Dom.Span("md-mini-chip");
        live.Add(Icons.Create("check_circle"));
        live.Add(Dom.Span(string.Empty, "Live"));
        top.Add(live);
        body.Add(top);

        var health = Dom.Div("md-mini-card");
        var healthHead = Dom.Div("md-mini-card__head");
        healthHead.Add(Dom.Span("md-mini-card__title", "Material coverage"));
        healthHead.Add(Dom.Span("md-mini-card__hint", "92%"));
        health.Add(healthHead);
        health.Add(new LinearProgress(92).Root);
        var healthRow = Dom.Div("md-mini-row");
        healthRow.Add(Dom.Span("md-mini-row__label", "Actions, inputs, navigation"));
        healthRow.Add(Ui.Pill("Stable", "md-pill--success"));
        health.Add(healthRow);
        body.Add(health);

        var controls = Dom.Div("md-mini-card");
        var controlsHead = Dom.Div("md-mini-card__head");
        controlsHead.Add(Dom.Span("md-mini-card__title", "Runtime"));
        controlsHead.Add(Dom.Span("md-mini-card__hint", "wasm32"));
        controls.Add(controlsHead);

        var controlsRow = Dom.Div("md-mini-row");
        controlsRow.Add(new Switch("Auto-deploy", true).Root);
        controlsRow.Add(Dom.Div("md-grow"));
        controlsRow.Add(new Button("Publish", ButtonVariant.Filled, () => Ui.Notify("Published to a single .wasm module."), "rocket_launch").Small().Root);
        controls.Add(controlsRow);

        var chipRow = Dom.Div("md-row");
        chipRow.Add(new Chip("No JS framework", icon: "check", selected: true).Root);
        chipRow.Add(new Chip("C# 15", icon: "code").Root);
        controls.Add(chipRow);
        body.Add(controls);

        window.Add(body);
        visual.Add(window);
        return visual;
    }

    private static DomNode FeatureGrid()
    {
        var grid = Dom.Div("md-feature-grid");
        grid.Add(Feature(
            "code",
            "Composable C#",
            "Components are ordinary C# objects. Build a tree, attach handlers, and let the library own the DOM and subscriptions."));
        grid.Add(Feature(
            "palette",
            "Material 3 tokens",
            "Light and dark schemes, five accent palettes, and the full shape, elevation and type scales as --md-* custom properties."));
        grid.Add(Feature(
            "bolt",
            "One small wasm",
            "No virtual DOM, no JavaScript framework runtime. The page host exposes a few DOM functions and bundles them into the wasm build."));
        return grid;
    }

    private static DomNode Feature(string icon, string title, string body)
    {
        var feature = Dom.Div("md-feature");
        var iconBox = Dom.Div("md-feature__icon");
        iconBox.Add(Icons.Create(icon));
        feature.Add(iconBox);
        feature.Add(Dom.Span("md-feature__title", title));
        feature.Add(Dom.Paragraph("md-feature__body", body));
        return feature;
    }

    private static DomNode Stat(string value, string label)
    {
        var stat = Dom.Div("md-hero__stat");
        stat.Add(Dom.Create("strong", string.Empty, value));
        stat.Add(Dom.Span(string.Empty, label));
        return stat;
    }
}
