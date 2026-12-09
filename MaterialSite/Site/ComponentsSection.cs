using MaterialWasm;

namespace MaterialSite;

internal static class ComponentsSection
{
    public static DomNode Create()
    {
        var section = new Section("components");
        var container = Container.Create();
        container.Add(Ui.SectionHead(
            "Component gallery",
            "Every control a website needs.",
            "Each specimen below is live C#. Buttons respond, fields accept input, menus open, and dialogs trap focus with the native dialog element."));

        var grid = Dom.Div("md-showcase");
        grid.Add(Buttons());
        grid.Add(Fields());
        grid.Add(Selection());
        grid.Add(NavigationDemo());
        grid.Add(Feedback());
        grid.Add(Cards());
        grid.Add(Lists());
        container.Add(grid);
        section.Add(container);
        return section.Root;
    }

    private static DomNode Buttons()
    {
        var card = Ui.Specimen(
            "smart_button",
            "Buttons",
            "Five emphasis levels, icon buttons and an extended FAB, all with Material state layers and ripples.",
            wide: true);
        var demo = Ui.Demo(card);

        demo.Add(new Button("Filled").Root);
        demo.Add(new Button("Tonal", ButtonVariant.Tonal).Root);
        demo.Add(new Button("Outlined", ButtonVariant.Outlined).Root);
        demo.Add(new Button("Text", ButtonVariant.Text).Root);
        demo.Add(new Button("Elevated", ButtonVariant.Elevated).Root);
        demo.Add(new Button("Create", ButtonVariant.Filled, () => Ui.Notify("Filled button clicked."), "add").Root);
        demo.Add(new Button("Disabled", ButtonVariant.Filled).Disabled().Root);

        var icons = Dom.Div("md-row");
        icons.Add(new IconButton("favorite", "Favorite", () => Ui.Notify("Added to favorites.")).Root);
        icons.Add(new IconButton("share", "Share", null, IconButtonVariant.Tonal).Root);
        icons.Add(new IconButton("edit", "Edit", null, IconButtonVariant.Outlined).Root);
        icons.Add(new IconButton("delete", "Delete", null, IconButtonVariant.Filled).Root);
        icons.Add(new Fab("add", "New project", () => Ui.Notify("FAB clicked.")).Root);
        demo.Add(icons);

        return card.Root;
    }

    private static DomNode Fields()
    {
        var card = Ui.Specimen(
            "edit_note",
            "Text fields",
            "Outlined and filled fields with floating labels, supporting text, selects, search, textarea and file upload.",
            wide: true);
        var demo = Ui.Demo(card, stack: true);

        demo.Add(new TextField("Full name", "text", FieldVariant.Outlined, "We only use this for receipts", "person").Root);
        demo.Add(new TextField("Work email", "email", FieldVariant.Filled, "A valid address is required", "mail").Required().Root);

        var row = Dom.Div("md-form__row");
        row.Add(new SelectField("Topic", new[] { "Design system", "Marketing site", "Internal tool", "Something else" }).Root);
        row.Add(new TextField("Launch date", "date", FieldVariant.Outlined, null, "calendar_today").Root);
        demo.Add(row);

        demo.Add(new SearchBar("Search components").Root);
        demo.Add(new TextArea("Message", 3).Root);
        demo.Add(new FileField("Attach a brief", "application/pdf,image/*").Root);

        return card.Root;
    }

    private static DomNode Selection()
    {
        var card = Ui.Specimen(
            "checklist",
            "Selection",
            "Checkboxes, radio groups, switches, sliders, filter chips and a segmented control.");
        var demo = Ui.Demo(card, stack: true);

        demo.Add(new Checkbox("Email me about new components", true).Root);
        demo.Add(new Checkbox("Send a weekly digest").Root);
        demo.Add(Divider.Create());
        demo.Add(Dom.Span("md-label", "PLAN"));
        demo.Add(new RadioGroup("plan", new[] { "Starter", "Team", "Enterprise" }, "Team", value => Ui.Notify("Plan set to " + value + ".")).Root);
        demo.Add(Divider.Create());
        demo.Add(new Switch("Compact density", false, on => Ui.Notify(on ? "Compact density on." : "Compact density off.")).Root);
        demo.Add(new Slider("Corner radius", 0, 28, 16, null, "px").Root);

        var chips = new ChipSet();
        chips.Add(new Chip("Design", icon: "palette", selected: true, filter: true, onToggle: on => Ui.Notify("Design " + (on ? "selected." : "cleared."))));
        chips.Add(new Chip("Forms", icon: "edit_note", filter: true, onToggle: on => Ui.Notify("Forms " + (on ? "selected." : "cleared."))));
        chips.Add(new Chip("Data", icon: "table_chart", filter: true, onToggle: on => Ui.Notify("Data " + (on ? "selected." : "cleared."))));
        chips.Add(new Chip("Removable", icon: "label", removable: true, onRemove: () => Ui.Notify("Chip removed.")));
        demo.Add(chips.Root);

        demo.Add(new Segmented(new[] { "Day", "Week", "Month" }, 1, index => Ui.Notify("View: " + new[] { "Day", "Week", "Month" }[index] + ".")).Root);

        return card.Root;
    }

    private static DomNode Feedback()
    {
        var card = Ui.Specimen(
            "notifications",
            "Feedback & overlays",
            "Dialogs, menus, snackbars, progress, badges, avatars, tooltips and inline alerts.",
            wide: true);
        var demo = Ui.Demo(card, stack: true);

        var dialog = new Dialog(
            "Ready to publish?",
            Dom.Paragraph(string.Empty, "Your Material 3 site builds to one wasm module with no framework runtime."),
            new DialogAction("Cancel"),
            new DialogAction("Publish", () => Ui.Notify("Build queued."), primary: true));

        var row = Dom.Div("md-row");
        row.Add(new Button("Open dialog", ButtonVariant.Tonal, dialog.Open, "open_in_new").Root);
        row.Add(new Button("Show snackbar", ButtonVariant.Outlined, () => Ui.Notify("Saved to your workspace."), "notifications").Root);

        var trigger = new Button("Open menu", ButtonVariant.Text, null, "more_vert").Root;
        var menu = new Menu(trigger);
        menu.AddItem("Duplicate", "content_copy", () => Ui.Notify("Duplicated."));
        menu.AddItem("Rename", "edit", () => Ui.Notify("Renamed."));
        menu.AddDivider();
        menu.AddItem("Delete", "delete", () => Ui.Notify("Moved to trash."));
        row.Add(menu.Root);
        demo.Add(row);

        var progressCard = Dom.Div("md-mini-card");
        var progressHead = Dom.Div("md-mini-card__head");
        progressHead.Add(Dom.Span("md-mini-card__title", "Upload progress"));
        progressHead.Add(Dom.Span("md-mini-card__hint", "64%"));
        progressCard.Add(progressHead);
        progressCard.Add(new LinearProgress(64).Root);
        demo.Add(progressCard);

        var statusRow = Dom.Div("md-row");
        statusRow.Add(new CircularProgress().Root);
        statusRow.Add(new Badge(new IconButton("notifications", "Notifications").Root, "3").Root);
        var tip = new IconButton("info", "What is this?");
        tip.Root.WithTooltip("Material tooltips are pure CSS.");
        statusRow.Add(tip.Root);
        statusRow.Add(new Avatar("AL").Root);
        statusRow.Add(Ui.Pill("Stable", "md-pill--success"));
        demo.Add(statusRow);

        demo.Add(new LinearProgress(0, indeterminate: true).Root);
        demo.Add(new Alert("Heads up", "Theme changes are applied instantly without a reload.", AlertSeverity.Info).Root);

        return card.Root;
    }

    private static DomNode NavigationDemo()
    {
        var card = Ui.Specimen(
            "tab",
            "Navigation",
            "Tabs, breadcrumbs, pagination, segmented buttons and accordions.");
        var demo = Ui.Demo(card, stack: true);

        var preview = Dom.Div("md-stack");
        preview.Add(Dom.Paragraph("md-text-sm", "A tab panel can hold any component tree, including another card or a form."));
        preview.Add(new Button("Action inside a tab", ButtonVariant.Tonal).Root);

        var code = Ui.CodeBlock(
            "<span class=\"k\">var</span> tabs = <span class=\"k\">new</span> <span class=\"t\">Tabs</span>(\n" +
            "    <span class=\"k\">new</span>[] { <span class=\"s\">\"Preview\"</span>, <span class=\"s\">\"C#\"</span> },\n" +
            "    <span class=\"k\">new</span> <span class=\"t\">DomNode</span>[] { preview, code });\n\n" +
            "page.Add(tabs.Root);");

        var tabs = new Tabs(new[] { "Preview", "C#" }, new DomNode[] { preview, code });
        demo.Add(tabs.Root);

        demo.Add(new Breadcrumbs(
            new[] { "Home", "Components", "Navigation" },
            new string?[] { "overview", "components", null }).Root);

        var row = Dom.Div("md-row md-row--between");
        row.Add(new Pagination(5, 2, page => Ui.Notify("Page " + page + " selected.")).Root);
        var periods = new[] { "Day", "Week", "Month" };
        row.Add(new Segmented(periods, 1, index => Ui.Notify("View: " + periods[index] + ".")).Root);
        demo.Add(row);

        demo.Add(new Accordion(
            "How is this built?",
            Dom.Paragraph(string.Empty, "Each component is a C# class that owns a DOM node and subscribes to events through a small JavaScript module."),
            open: true).Root);
        demo.Add(new Accordion(
            "Can I use my own tokens?",
            Dom.Paragraph(string.Empty, "Yes. Override the --md-* custom properties in CSS, or apply a theme through MaterialTheme.")).Root);

        return card.Root;
    }

    private static DomNode Cards()
    {
        var card = Ui.Specimen(
            "space_dashboard",
            "Cards",
            "Elevated, filled and outlined containers with content and actions.");
        var demo = Ui.Demo(card, stack: true);

        demo.Add(new Card(CardVariant.Elevated)
            .Title("Elevated")
            .Body("For content that should float above the page.")
            .Actions(new Button("Open", ButtonVariant.Text).Root)
            .Root);

        demo.Add(new Card(CardVariant.Filled)
            .Subtitle("Filled")
            .Title("A quieter surface")
            .Body("Useful for dense dashboards and grouped controls.")
            .Actions(new Button("Details", ButtonVariant.Text).Root)
            .Root);

        demo.Add(new Card(CardVariant.Outlined)
            .Title("Outlined")
            .Body("A hairline border keeps the layout calm on busy pages.")
            .Actions(new Button("Select", ButtonVariant.Text).Root)
            .Root);

        return card.Root;
    }

    private static DomNode Lists()
    {
        var card = Ui.Specimen(
            "list",
            "Lists",
            "Rows with supporting text, leading icons, trailing badges and C# click handlers.");
        var demo = Ui.Demo(card);

        var list = new MaterialList();
        list.Add(new ListItem(
            "Build pipeline",
            "Passed in 42 s · wasm32",
            "check_circle",
            Ui.Pill("Passed", "md-pill--success"),
            () => Ui.Notify("Build pipeline opened.")));
        list.Add(new ListItem(
            "Material theme",
            "Light scheme · violet accent",
            "palette",
            Ui.Pill("Active", "md-pill--primary"),
            () => Ui.Notify("Theme settings opened.")));
        list.Add(new ListItem(
            "Documentation",
            "NetWasm guide and API reference",
            "description",
            Icons.Create("open_in_new"),
            () => Ui.Notify("Documentation opened.")));
        demo.Add(list.Root);

        var avatars = Dom.Div("md-row");
        avatars.Add(new Avatar("AL").Root);
        avatars.Add(new Avatar("MW").Root);
        avatars.Add(new Avatar("JD").Root);
        avatars.Add(new Avatar(string.Empty, "person").Root);
        avatars.Add(Ui.Pill("+4 collaborators"));
        demo.Add(avatars);

        return card.Root;
    }
}
