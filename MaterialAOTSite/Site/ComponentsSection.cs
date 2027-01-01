using System;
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
        var cards = new[]
        {
            Buttons(),
            Sizes(),
            LayoutSpecimen(),
            AppShellSpecimen(),
            InputExtras(),
            OverlaysDemo(),
            DataViewsDemo(),
            GridDemo(),
            NavKitDemo(),
            Step8Demo(),
            ParitySpecimen(),
            Fields(),
            Pickers(),
            Signals(),
            FilteredList(),
            EnvironmentDemo(),
            Validation(),
            ModelForm(),
            Selection(),
            NavigationDemo(),
            Feedback(),
            Banners(),
            Cards(),
            Lists(),
            LoadingStates(),
            ResponsiveNav(),
            BottomAppBars(),
            Overlays(),
            SideSheets(),
            AuthDemo(),
        };

        for (var i = 0; i < cards.Length; i++)
        {
            grid.Add(Motion.FadeUp(cards[i], Math.Min(i, 6) * 40));
        }

        container.Add(grid);

        // One card per control, with a preview tab and a code tab.
        container.Add(Catalog.Create());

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

    private static DomNode Step8Demo()
    {
        var card = Ui.Specimen(
            "build",
            "Mask, range, colour, progress, commands and split",
            "A phone field with a pattern, a two handle price range, a colour row, a button with a spinner, a command search, and two panes with a divider.",
            wide: true);
        var demo = Ui.Demo(card, stack: true);

        demo.Add(new MaskedField("Phone", "(###) ###-####", value => Ui.Notify("Phone: " + value)).Root);
        demo.Add(new RangeSlider("Price", 0, 1000, 200, 800, (low, high) => Ui.Notify(low + " to " + high), " kr").Root);
        demo.Add(new ColorField("Accent colour", "#6750a4", value => Ui.Notify("Colour: " + value)).Root);

        var progress = new ProgressButton("Save", () => Ui.Notify("Saved."));
        var row = new Cluster("8px");
        row.Add(progress.Root);
        row.Add(new Button("Start a slow job", ButtonVariant.Tonal, () => progress.Busy(true)).Root);
        row.Add(new Button("Finish it", ButtonVariant.Text, () => progress.Busy(false)).Root);
        demo.Add(row.Root);

        var palette = new CommandPalette()
            .Add("Go to the overview", "home", () => Dom.ScrollTo("overview"))
            .Add("Go to the components", "widgets", () => Dom.ScrollTo("components"))
            .Add("Go to the forms", "edit", () => Dom.ScrollTo("forms"))
            .Add("Show a toast", "notifications", () => Ui.Notify("From the palette."));
        demo.Add(new Button("Search commands", ButtonVariant.Outlined, () => palette.Open(), "search").Root);

        var split = new SplitPane(
            Dom.Paragraph("md-text", "The first pane takes 40% of the width."),
            Dom.Paragraph("md-text", "The second pane takes the rest. Under 900px the panes stack."),
            0.4);
        demo.Add(split.Root);

        return card.Root;
    }

    private static DomNode NavKitDemo()
    {
        var card = Ui.Specimen(
            "explore",
            "Responsive nav, contents, anchors and a wizard",
            "One link list that turns from a rail into a bottom bar at 905px, a contents list, a sticky anchor row, and a three step wizard.",
            wide: true);
        var demo = Ui.Demo(card, stack: true);

        var nav = new ResponsiveNav()
            .AddItem("home", "Home", "components", true)
            .AddItem("widgets", "Parts", "forms")
            .AddItem("palette", "Theme", "theming");
        demo.Add(nav.Root);

        var anchors = new AnchorBar();
        anchors.Add("Overview", "overview").Add("Parts", "components").Add("Forms", "forms");
        demo.Add(anchors.Root);

        var columns = new Columns(2, "16px");

        var contents = new TableOfContents()
            .Add("Buttons", "components")
            .Add("Fields", "forms")
            .Add("Theme", "theming")
            .SetActive("forms");
        columns.Add(contents.Root);

        columns.Add(new Wizard(new[] { "Package", "Details", "Finish" }, () => Ui.Notify("Wizard done."))
            .Add(Dom.Paragraph("md-text", "Step 1: choose a package name."))
            .Add(Dom.Paragraph("md-text", "Step 2: add the details."))
            .Add(Dom.Paragraph("md-text", "Step 3: review and finish."))
            .Root);

        demo.Add(columns.Root);
        return card.Root;
    }

    private static DomNode GridDemo()
    {
        var card = Ui.Specimen(
            "article",
            "Data grid and long list",
            "A table with a filter, pages and a detail row under each row, and a list of 300 rows in a fixed height box. Both are C# only and keep the nodes they make.",
            wide: true);
        var demo = Ui.Demo(card, stack: true);

        var grid = new DataGrid(5, "Package", "Owner", "State");
        var owners = new[] { "Pearlve", "Ada", "Grace", "Linus" };
        var states = new[] { "Live", "Draft", "Review" };
        for (var i = 0; i < 12; i++) grid.AddRow("Package " + (i + 1), owners[i % 4], states[i % 3]);

        grid.Details(values => new DescriptionList()
            .Add("Package", values[0])
            .Add("Owner", values[1])
            .Add("State", values[2])
            .Root);

        grid.SelectableRows(values => Ui.Notify(values is null ? "Selection cleared." : "Selected " + values[0] + "."));
        grid.OnRowDoubleClick(values => Ui.Notify("Opened " + values[0] + "."));

        demo.Add(new TextField("Filter the grid", leadingIcon: "search")
            .OnInput(text => grid.Search(text))
            .Root);
        demo.Add(grid.Root);

        var sizes = new Cluster("8px");
        sizes.Add(new Button("Small", ButtonVariant.Text, () => grid.Size(ControlSize.Small)).Root);
        sizes.Add(new Button("Normal", ButtonVariant.Text, () => grid.Size(ControlSize.Normal)).Root);
        sizes.Add(new Button("Large", ButtonVariant.Text, () => grid.Size(ControlSize.Large)).Root);
        sizes.Add(new Button("40px rows", ButtonVariant.Text, () => grid.RowHeight(40)).Root);
        sizes.Add(new Button("Auto rows", ButtonVariant.Text, () => grid.RowHeight(0)).Root);
        demo.Add(sizes.Root);

        var table = new Table("Feature", "Type", "Default").Sortable();
        var first = table.AddRow("Row details", "bool", "false");
        table.RowDetails(first, new DescriptionList()
            .Add("Opens", "A detail row under the row")
            .Add("Toggle", "The chevron in the first column")
            .Root);
        table.AddRow("Sortable", "bool", "false");
        table.AddRow("Selectable", "bool", "false");
        table.OnRowDoubleClick(row => Ui.Notify("Row double-clicked."));
        table.SelectableRows(row => Ui.Notify(row is null ? "Row cleared." : "Row chosen."));
        demo.Add(table.Root);

        demo.Add(new Button("Remove the first row", ButtonVariant.Text, () => table.RemoveRow(first)).Root);

        demo.Add(new VirtualList(300, "260px",
            index => new ListItem("Row " + (index + 1), "Item " + (index + 1) + " of 300", "description").Root).Root);

        return card.Root;
    }

    private static DomNode DataViewsDemo()
    {
        var card = Ui.Specimen(
            "account_tree",
            "Tree, stat, description list, calendar and scheduler",
            "Nested rows that open, a big number with a trend, label and value pairs, a month grid, and a full scheduler for events.",
            wide: true);
        var demo = Ui.Demo(card, stack: true);

        var row = new Cluster("24px");
        row.Add(new Stat("Downloads", "12,404", "+8% this week", StatTone.Positive).Root);
        row.Add(new Stat("Open issues", "17", "-3 this week", StatTone.Positive).Root);
        row.Add(new Stat("Build time", "41 s", "+2 s", StatTone.Negative).Root);
        demo.Add(row.Root);

        var tree = new TreeView();
        var site = tree.Add("MaterialWasm", "folder", true);
        site.Add("Components");
        var siteFolder = site.Add("Site", "folder");
        siteFolder.Add("Chrome.cs");
        siteFolder.Add("Overview.cs");
        tree.Add("Templates", "folder");
        demo.Add(tree.Root);

        var details = new DescriptionList()
            .Add("Package", "MaterialAOTWasm 0.4.2")
            .Add("Runtime", "NativeAOT-LLVM, wasm32")
            .Add("Module", "2.1 MB, one file");
        demo.Add(details.Root);

        var calendar = new Calendar(DateTime.Today, day => Ui.Notify("Picked " + day.Day));
        demo.Add(calendar.Root);

        var scheduler = new CalendarScheduler(DateTime.Today)
            .SetEvents(new[]
            {
                new ScheduleEvent("Design review", DateTime.Today,
                    new TimeSpan(10, 0, 0), new TimeSpan(11, 0, 0), "Review the release checklist."),
                new ScheduleEvent("Release build", DateTime.Today,
                    new TimeSpan(14, 0, 0), new TimeSpan(15, 30, 0)),
            })
            .OnAdd(item => Ui.Notify("Added " + item.Title + "."))
            .OnEdit(item => Ui.Notify("Saved " + item.Title + "."))
            .OnDelete(item => Ui.Notify("Deleted " + item.Title + "."));
        demo.Add(scheduler.Root);

        return card.Root;
    }

    private static DomNode OverlaysDemo()
    {
        var card = Ui.Specimen(
            "layers",
            "Tooltip, popover, toast and confirm",
            "A tip on hover, a panel under a button, toasts that wait their turn, and a yes or no dialog from one call.",
            wide: true);
        var demo = Ui.Demo(card);

        var tip = new Button("Hover me", ButtonVariant.Tonal);
        _ = new Tooltip(tip.Root, "A tip on hover and on focus.");
        demo.Add(tip.Root);

        var popover = new Popover(
            new Button("Open panel", ButtonVariant.Outlined).Root,
            Dom.Paragraph("md-text", "A panel under the button. Escape or a click outside closes it."));
        demo.Add(popover.Root);
        demo.Add(new Button("Remove the panel", ButtonVariant.Text, () =>
        {
            popover.Remove();
            Ui.Notify("The panel and its trigger left the page.");
        }).Root);

        // Detach keeps the handlers, so the panel works again when it goes back.
        demo.Add(new Button("Detach the panel", ButtonVariant.Text, () => popover.Root.Detach()).Root);
        demo.Add(new Button("Put the panel back", ButtonVariant.Text, () =>
        {
            demo.Add(popover.Root);
            Ui.Notify("The panel is back with its handlers.");
        }).Root);

        var toasts = new ToastQueue(2, 3500);
        var count = 0;
        demo.Add(new Button("Show toast", ButtonVariant.Filled, () => toasts.Show("Toast " + ++count)).Root);
        demo.Add(new Button("Queue four", ButtonVariant.Text, () =>
        {
            for (var i = 0; i < 4; i++) toasts.Show("Queued " + ++count);
        }).Root);

        demo.Add(new Button("Delete item", ButtonVariant.Outlined, () => Confirm.Ask(
            "Delete item?",
            "This cannot be undone.",
            () => Ui.Notify("Deleted."),
            "Delete")).Root);

        return card.Root;
    }

    private static DomNode ParitySpecimen()
    {
        var card = Ui.Specimen(
            "widgets",
            "Marks, pictures, charts and layers",
            "Ten controls that the .razor library had first: a marked search result, a framed picture, a box that can be a link, a text link, a row of avatars, a bar of actions, three charts, a colour picker, a date range and an overlay.",
            wide: true);
        var demo = Ui.Demo(card, stack: true);

        demo.Add(new Highlighter("The Material 3 design system", "design").Root);

        var media = new Cluster("12px");
        media.Add(new Image(
            "data:image/svg+xml,%3Csvg xmlns='http://www.w3.org/2000/svg' width='160' height='96'%3E%3Crect width='160' height='96' fill='%236750a4'/%3E%3C/svg%3E",
            "A purple block").Width("160px").Height("96px").Radius(ImageRadius.Large).Root);

        var group = new AvatarGroup().Max(3).Count(12);
        group.Add(new Avatar("AL").Root);
        group.Add(new Avatar("BK").Root);
        group.Add(new Avatar("CD").Root);
        media.Add(group.Root);
        demo.Add(media.Root);

        demo.Add(new Element("#components").Class("md-pill").Text("A box that is a link").Root);

        var links = new Cluster("16px");
        links.Add(new Link("A text link", "#components").Root);
        links.Add(new Link("A link that opens a new tab", "https://learn.microsoft.com").External().Root);
        links.Add(new Link("A link that goes nowhere", "#soon").Disabled().Root);
        demo.Add(links.Root);

        var bar = new ToolBar("Project actions");
        bar.AddStart(new IconButton("menu", "Menu").Root);
        bar.Text("api-1 · eu-west-1");
        bar.AddEnd(new Button("Refresh", ButtonVariant.Text, () => Ui.Notify("Refreshed.")).Root);
        demo.Add(bar.Root);

        var charts = new Cluster("12px");
        charts.Add(new Chart(12, 18, 9, 26, 22, 31, 24).Label("Requests").Root);
        charts.Add(new Chart(new[] { 2d, 5d, 1d, 0d, 4d, 6d })
            .Variant(ChartVariant.Bar).ShowGrid(false).Height(120).Label("Errors").Root);
        charts.Add(new Chart(7).Variant(ChartVariant.Area).Color("#6750a4").Label("Memory").Root);
        demo.Add(charts.Root);

        demo.Add(new ColorPicker("Accent", "#6750a4", value => Ui.Notify("Accent: " + value)).Root);

        demo.Add(new DateRangePicker("From", "To", range => Ui.Notify(range.Days + " days."))
            .Span(new DateTime(2026, 12, 1), new DateTime(2026, 12, 12))
            .Supporting("Two dates, in order.")
            .Root);

        var layer = new Overlay(Dom.Paragraph("md-text", "A layer above the page. A click on the dim closes it."))
            .ZIndex(180)
            .OnClose(() => Ui.Notify("The overlay closed."));
        demo.Add(new Button("Show the overlay", ButtonVariant.Tonal, () => layer.Open()).Root);

        return card.Root;
    }

    private static DomNode InputExtras()
    {
        var card = Ui.Specimen(
            "tag",
            "Numbers, tags, copy and multi-select",
            "A number field with a limit, a tag input, a copy button, and an autocomplete that turns picks into chips or takes its list from a function.",
            wide: true);
        var demo = Ui.Demo(card, stack: true);

        demo.Add(new NumberField("Seats", 1, 20, 3, 1, value => Ui.Notify("Seats: " + value)).Root);
        demo.Add(new TagInput("Labels", 5, tags => Ui.Notify("Tags: " + string.Join(", ", tags)), new[] { "Design" }).Root);

        var people = new[] { "Ada", "Grace", "Linus", "Margaret" };
        demo.Add(new Autocomplete("Reviewers", people, value => Ui.Notify("Reviewers: " + value)).Multi(2).Root);

        var cities = new[] { "Oslo", "Oulu", "Oulu region", "Bergen" };
        demo.Add(new Autocomplete("City", cities)
            .Source(text => Array.FindAll(cities, c => c.StartsWith(text, StringComparison.OrdinalIgnoreCase)))
            .Root);

        var row = new Cluster("8px");
        row.Add(new CopyButton("dotnet add package MaterialAOTWasm", "Copy the install command",
                               () => Ui.Notify("Copied.")).Root);
        row.Add(new Chip("Copies the install command", null, false, true).Root);
        demo.Add(row.Root);

        return card.Root;
    }

    private static DomNode AppShellSpecimen()
    {
        var card = Ui.Specimen(
            "view_quilt",
            "App shell and breakpoints",
            "A top bar, a navigation rail and the main area, from three calls. The rail hides under 1080px. Show and Hide swap the two chips at 905px, with CSS only.",
            wide: true);
        var demo = Ui.Demo(card);

        var rail = new NavigationRail();
        rail.AddItem("home", "Home", "components", true);
        rail.AddItem("widgets", "Parts", "forms");
        rail.AddItem("palette", "Theme", "theming");

        var shell = new AppShell(new TopAppBar("Console").Root).Demo().Rail(rail);
        shell.Add(Show.Above(Breakpoint.Medium, new Chip("Wide page", null, true, true).Root));
        shell.Add(Show.Below(Breakpoint.Medium, new Chip("Narrow page", null, true, true).Root));
        shell.Add(new Card(CardVariant.Outlined)
            .Title("Main area")
            .Body("The rail hides on a narrow page. This area keeps the full width.")
            .Root);
        demo.Add(shell.Root);

        return card.Root;
    }

    private static DomNode AuthDemo()
    {
        var card = Ui.Specimen(
            "lock",
            "Sign in, and the rules that follow",
            "A session holds the person and the roles, one view shows a part to an Admin and another to a guest, and the card sends the form to the API. The demo answers in the page; a real app sets the address of its API.",
            wide: true);
        var demo = Ui.Demo(card, stack: true);

        // The page answers the sign-in itself, as Program.cs sets it.
        var signIn = new SignInCard("Sign in", "Sign in").Note("ada@example.com, with any password.");

        // Your own controls go in the slot under the fields, so a second way in
        // needs no screen of its own. A whole screen of your own goes in
        // PageGate.Login.
        signIn.Extras.Add(new Button("Use a passkey", ButtonVariant.Outlined, () => Aot.Log("passkey")).Root);

        var admin = new Card(CardVariant.Filled)
            .Title("The admin panel")
            .Body("Only a person with the Admin role sees this card.")
            .Root;

        var guest = new Card(CardVariant.Outlined)
            .Title("A guest sees this")
            .Body("Sign in as ada@example.com to swap this card for the other one.")
            .Root;

        var view = new AuthorizeView().Roles("Admin").Add(admin).NotAuthorized(guest);

        demo.Add(signIn.Root);
        demo.Add(view.Root);
        demo.Add(new Button("Sign out", ButtonVariant.Text, () => Session.SignOut()).Root);

        return card.Root;
    }

    private static DomNode LayoutSpecimen()
    {
        var card = Ui.Specimen(
            "grid_view",
            "Grid, stack and columns",
            "A twelve-column flex grid, equal columns and a wrapping stack. The grid cells set their columns at each screen width, with no media query in your code.",
            wide: true);
        var demo = Ui.Demo(card, stack: true);

        var grid = new Grid(3);
        grid.Add(new GridItem(new Card(CardVariant.Filled).Title("4 columns").Root).Xs(4));
        grid.Add(new GridItem(new Card(CardVariant.Filled).Title("8 columns").Root).Xs(8));
        demo.Add(grid.Root);

        var columns = new Columns(3, "12px");
        columns.Add(new Card(CardVariant.Outlined).Title("One").Root);
        columns.Add(new Card(CardVariant.Outlined).Title("Two").Root);
        columns.Add(new Card(CardVariant.Outlined).Title("Three").Root);
        demo.Add(columns.Root);

                var stack = new Stack(StackDirection.Horizontal, "10px").Wrap();
        stack.Add(new Button("Save", ButtonVariant.Filled).Root);
        stack.Add(new Button("Cancel", ButtonVariant.Text).Root);
        stack.Add(new Chip("Draft", null, true, true).Root);
        demo.Add(stack.Root);

        // Three cards that take different widths at every breakpoint. The
        // width belongs to the cell, so no media query is needed in C#.
        var responsive = new Grid(3);
        responsive.Add(new GridItem(new Card(CardVariant.Outlined).Title("One").Root)
            .Xs(12).Sm(6).Md(4).Lg(3).Xl(2).Xxl(1));
        responsive.Add(new GridItem(new Card(CardVariant.Outlined).Title("Two").Root)
            .Xs(12).Sm(6).Md(4).Lg(3).Xl(2).Xxl(1));
        responsive.Add(new GridItem(new Card(CardVariant.Outlined).Title("Three").Root)
            .Xs(12).Sm(6).Md(4).Lg(3).Xl(2).Xxl(1));
        demo.Add(responsive.Root);

        var centered = new Grid(3, Justify.Center);
        centered.Add(new GridItem(new Card(CardVariant.Filled).Title("Centered").Root).Xs(4));
        centered.Add(new GridItem(new Card(CardVariant.Filled).Title("Centered").Root).Xs(4));
        demo.Add(centered.Root);

        return card.Root;
}

    private static DomNode Sizes()
    {
        var card = Ui.Specimen(
            "tune",
            "Control sizes",
            "Small, normal or large. Every control scales its height, padding, icon and text together, so mixed sizes still line up.",
            wide: true);
        var demo = Ui.Demo(card, stack: true);

        var buttons = Dom.Div("md-row");
        buttons.Add(new Button("Small", ButtonVariant.Filled).Small().Root);
        buttons.Add(new Button("Normal", ButtonVariant.Filled).Root);
        buttons.Add(new Button("Large", ButtonVariant.Filled).Large().Root);
        buttons.Add(new IconButton("favorite", "Favorite small").Small().Root);
        buttons.Add(new IconButton("favorite", "Favorite normal").Root);
        buttons.Add(new IconButton("favorite", "Favorite large").Large().Root);
        demo.Add(buttons);

        var fields = Dom.Div("md-form__row");
        fields.Add(new TextField("Small field", leadingIcon: "person").Size(ControlSize.Small).Root);
        fields.Add(new TextField("Large field", leadingIcon: "person").Size(ControlSize.Large).Root);
        demo.Add(fields);

        var checks = Dom.Div("md-row");
        checks.Add(new Checkbox("Small", true).Size(ControlSize.Small).Root);
        checks.Add(new Checkbox("Normal", true).Root);
        checks.Add(new Checkbox("Large", true).Size(ControlSize.Large).Root);
        checks.Add(new Switch("Small", true).Size(ControlSize.Small).Root);
        checks.Add(new Switch("Large", true).Size(ControlSize.Large).Root);
        demo.Add(checks);

        var chips = new ChipSet();
        chips.Add(new Chip("Small", icon: "label", filter: true).Size(ControlSize.Small));
        chips.Add(new Chip("Normal", icon: "label", filter: true));
        chips.Add(new Chip("Large", icon: "label", filter: true).Size(ControlSize.Large));
        demo.Add(chips.Root);

        var controls = Dom.Div("md-row");
        controls.Add(new Segmented(new[] { "S", "M" }, 0).Size(ControlSize.Small).Root);
        controls.Add(new Segmented(new[] { "S", "M", "L" }, 1).Size(ControlSize.Large).Root);
        demo.Add(controls);

        var actions = Dom.Div("md-row");
        actions.Add(new Fab("add", "Small").Small().Root);
        actions.Add(new Fab("add", "Large").Large().Root);
        actions.Add(new SplitButton("Small", null, "rocket_launch").Size(ControlSize.Small).Root);
        actions.Add(new SplitButton("Large", null, "rocket_launch").Size(ControlSize.Large).Root);
        demo.Add(actions);

        var areas = Dom.Div("md-form__row").Style("align-items", "start");
        areas.Add(new SelectField("Small select", new[] { "One", "Two" }, "One").Size(ControlSize.Small).Root);
        areas.Add(new SelectField("Large select", new[] { "One", "Two" }, "One").Size(ControlSize.Large).Root);
        demo.Add(areas);

        demo.Add(new SearchBar("Small search").Size(ControlSize.Small).Root);
        demo.Add(new SearchBar("Large search").Size(ControlSize.Large).Root);

        var notes = Dom.Div("md-form__row").Style("align-items", "start");
        notes.Add(new TextArea("Small note", 2).Size(ControlSize.Small).Root);
        notes.Add(new TextArea("Large note", 2).Size(ControlSize.Large).Root);
        demo.Add(notes);

        var uploads = Dom.Div("md-form__row").Style("align-items", "start");
        uploads.Add(new FileField("Small upload", "image/*").Size(ControlSize.Small).Root);
        uploads.Add(new FileField("Large audio upload", "audio/*").Size(ControlSize.Large).Root);
        demo.Add(uploads);

        var tabsRow = Dom.Div("md-row");
        tabsRow.Add(new Tabs(
            new[] { "One", "Two" },
            new DomNode[] { Dom.Span(string.Empty, "Small panel"), Dom.Span(string.Empty, "Two") })
            .Size(ControlSize.Small).Root);
        tabsRow.Add(new Tabs(
            new[] { "One", "Two" },
            new DomNode[] { Dom.Span(string.Empty, "Large panel"), Dom.Span(string.Empty, "Two") })
            .Size(ControlSize.Large).Root);
        demo.Add(tabsRow);

        var pages = Dom.Div("md-row");
        pages.Add(new Pagination(3, 1).Size(ControlSize.Small).Root);
        pages.Add(new Pagination(3, 1).Size(ControlSize.Large).Root);
        demo.Add(pages);

        return card.Root;
    }

    private static DomNode Fields()
    {
        var card = Ui.Specimen(
            "edit_note",
            "Text fields",
            "Outlined and filled fields with floating labels, supporting text, selects, search, textarea, file upload and a one-time code.",
            wide: true);
        var demo = Ui.Demo(card, stack: true);

        demo.Add(new TextField("Full name", TextFieldType.Text, FieldVariant.Outlined, "We only use this for receipts", "person").Root);
        demo.Add(new TextField("Work email", TextFieldType.Email, FieldVariant.Filled, "A valid address is required", "mail").Required().Root);

        var row = Dom.Div("md-form__row");
        row.Add(new SelectField("Topic", new[] { "Design system", "Marketing site", "Internal tool", "Something else" }).Root);
        row.Add(new TextField("Launch date", TextFieldType.Date, FieldVariant.Outlined, null, "calendar_today").Root);
        demo.Add(row);

        demo.Add(new SearchBar("Search components").Root);
        demo.Add(new TextArea("Message", 3).Root);
        demo.Add(new FileField("Attach a brief or voice note", "application/pdf,image/*,audio/*").Root);

        // Typing, Backspace and a paste all run in C# through the DOM layer.
        demo.Add(new OtpField(
            "Verification code",
            6,
            null,
            code => Ui.Notify("Code " + code + " entered."),
            "Six digits from the authenticator app. Paste works too.").Root);

        return card.Root;
    }

    private static DomNode Pickers()
    {
        var card = Ui.Specimen(
            "today",
            "Pickers, suggestions & rating",
            "A month calendar, a clock dial, a field that suggests options as you type, and a star rating with a hover preview.",
            wide: true);
        var demo = Ui.Demo(card, stack: true);

        var row = Dom.Div("md-form__row").Style("align-items", "start");
        row.Add(new DatePicker(DateTime.Today, date => Ui.Notify("Date set to " + date.ToString("d MMMM yyyy") + ".")).Root);
        row.Add(new TimePicker(10, 30, time => Ui.Notify("Time set to " + time.ToString(@"hh\:mm") + ".")).Root);
        demo.Add(row);

        demo.Add(new Autocomplete(
            "Find a component",
            new[] { "Autocomplete", "Button", "Carousel", "DatePicker", "Dialog", "Switch", "TimePicker" },
            value => Ui.Notify("Picked " + value + ".")).Root);

        var rating = Dom.Div("md-row");
        rating.Add(new Rating(3, 5, score => Ui.Notify("Rated " + score + " of 5.")).Root);
        rating.Add(Dom.Span("md-text-sm", "Hover to preview, click to set."));
        demo.Add(rating);

        return card.Root;
    }

    private static DomNode FilteredList()
    {
        var card = Ui.Specimen(
            "list",
            "Filtered list",
            "Type to filter every control name. The list starts empty, so the page stays light, and a row that stays keeps its node.",
            wide: true);
        var demo = Ui.Demo(card, stack: true);

        var all = Catalog.Names;
        var query = new Signal<string>(string.Empty);
        var items = new Signal<string[]>(Array.Empty<string>());

        var shown = Dom.Span("md-text-sm md-muted");
        var summary = shown.Computed(() => string.IsNullOrWhiteSpace(query.Value)
            ? "Type a name to filter " + all.Length + " controls."
            : items.Value.Length + " of " + all.Length + " controls");
        Binding.Text(summary, shown);

        var field = new TextField("Filter", leadingIcon: "search");
        field.Input.OnValue("input", text =>
        {
            query.Set(text);
            items.Set(Matches(all, text));
        });

        var list = new MaterialList();
        _ = new ForEach<string>(list.Root, items, name => name, name => new ListItem(name).Root);

        demo.Add(field.Root);
        demo.Add(shown);
        demo.Add(list.Root);
        return card.Root;
    }

    /// <summary>The names that hold the text. No text means no rows.</summary>
    private static string[] Matches(string[] names, string query)
    {
        if (string.IsNullOrWhiteSpace(query)) return Array.Empty<string>();
        query = query.Trim();

        var count = 0;
        for (var i = 0; i < names.Length; i++)
            if (names[i].IndexOf(query, StringComparison.OrdinalIgnoreCase) >= 0) count++;

        var found = new string[count];
        var at = 0;
        for (var i = 0; i < names.Length; i++)
            if (names[i].IndexOf(query, StringComparison.OrdinalIgnoreCase) >= 0) found[at++] = names[i];

        return found;
    }

    private static DomNode Signals()
    {
        var card = Ui.Specimen(
            "bolt",
            "Signals & binding",
            "A signal holds one value. Text, style and visibility follow it, and a field, switch, slider or rating can write back to it.",
            wide: true);
        var demo = Ui.Demo(card, stack: true);

        var count = new Signal<int>(2);

        var counter = Dom.Div("md-signal-row");
        var value = Dom.Span("md-signal-value");
        var doubleText = Dom.Span("md-text-sm md-muted");
        // The value is made on the node that shows it, so the node owns it.
        var doubled = doubleText.Computed(() => count.Value * 2);
        Binding.Text(count, value, number => number.ToString());
        Binding.Text(doubled, doubleText, number => "doubled: " + number);
        counter.Add(new IconButton("remove", "Decrease", () => count.Update(number => number - 1)).Root);
        counter.Add(value);
        counter.Add(new IconButton("add", "Increase", () => count.Update(number => number + 1)).Root);
        counter.Add(doubleText);
        demo.Add(counter);

        var name = new Signal<string>("Ada");
        var field = new TextField("Your name", leadingIcon: "person");
        Binding.Bind(name, field);
        var greeting = Dom.Paragraph("md-text-sm", string.Empty);
        Binding.Text(name, greeting, text => "Hello, " + (text.Trim().Length == 0 ? "stranger" : text) + ".");
        demo.Add(field.Root);
        demo.Add(greeting);

        var radius = new Signal<int>(16);
        var slider = new Slider("Card radius", 0, 28, 16, null, "px");
        Binding.Bind(radius, slider);
        var preview = new Card(CardVariant.Outlined).Title("Bound card").Body("The corner radius follows the slider above.");
        Binding.Style(radius, preview.Root, "border-radius", number => number + "px");
        demo.Add(slider.Root);
        demo.Add(preview.Root);

        var plan = new Signal<string>("Team");
        var score = new Signal<int>(3);
        var summaryText = Dom.Span("md-text-sm md-muted");
        var summary = summaryText.Computed(() => "Plan " + plan.Value + " · rated " + score.Value + " of 5");
        var bound = Dom.Div("md-form__row");
        var select = new SelectField("Plan", new[] { "Starter", "Team", "Enterprise" }, "Team");
        var rating = new Rating(3);
        Binding.Bind(plan, select);
        Binding.Bind(score, rating);
        bound.Add(select.Root);
        bound.Add(rating.Root);
        demo.Add(bound);
        Binding.Text(summary, summaryText, text => text);
        demo.Add(summaryText);

        var showNote = new Signal<bool>(false);
        var toggle = new Switch("Show the note", false);
        Binding.Bind(showNote, toggle);
        var note = new Alert("Bound visibility", "This alert is visible because the switch is on.", AlertSeverity.Success);
        Binding.Show(showNote, note.Root);
        demo.Add(toggle.Root);
        demo.Add(note.Root);

        return card.Root;
    }

    private static DomNode Validation()
    {
        var card = Ui.Specimen(
            "rule",
            "Required fields & errors",
            "Required labels carry a star. The validation provider checks every field on submit, marks the field, and clears the message as you type. The error provider does the same for a control that keeps no error text of its own.",
            wide: true);
        var demo = Ui.Demo(card, stack: true);

        var broken = new TextField("Work email", TextFieldType.Email, FieldVariant.Outlined, "We reply within one business day", "mail").Required();
        broken.Error("Enter a valid email address.");
        demo.Add(broken.Root);

        // A control that makes no label and no error text of its own.
        var skills = new TagInput("Add a skill");
        var skillErrors = new ErrorProvider();
        var skillGroup = Dom.Div("md-field-group");
        skillGroup.Add(new RequiredLabel("Skills").Root);
        skillGroup.Add(skills.Root);
        skillGroup.Add(skillErrors.Root);
        skillGroup.Add(new Button("Check skills", ButtonVariant.Text, () =>
        {
            skillErrors.SetError(
                skills.Root,
                skills.Values.Length == 0 ? "Add at least one skill." : null);
        }).Root);
        demo.Add(skillGroup);

        var form = new MaterialForm();
        var name = new TextField("Your name").Required();
        var email = new TextField("Work email", TextFieldType.Email, leadingIcon: "mail").Required();
        var topic = new SelectField("What do you need?", new[] { "A design system", "A marketing site", "An internal tool" }).Required();

        var errors = new ValidationProvider(form);
        errors.Required(name, "Enter your name.");
        errors.Email(email);
        errors.Required(topic);

        var row = Dom.Div("md-form__row");
        row.Add(name.Root);
        row.Add(email.Root);
        form.Add(row);
        form.Add(topic.Root);

        var actions = Dom.Div("md-form__actions");
        actions.Add(new Button("Check fields", ButtonVariant.Filled, null, "check").Submit().Root);
        actions.Add(new Button("Clear errors", ButtonVariant.Text, errors.Clear).Root);

        // A message that comes from outside the rules, such as a server answer.
        actions.Add(new Button("Simulate a server error", ButtonVariant.Text, () =>
        {
            form.SetError(email.Input, "This email is already registered.");
            Ui.Notify("The server sent a custom error.");
        }).Root);

        // Typing clears the message of the server, like the messages of the rules.
        email.OnInput(_ => form.SetError(email.Input, null));

        form.Add(actions);

        form.OnSubmit(() =>
        {
            if (errors.Validate()) Ui.Notify("All fields look good.");
        });

        demo.Add(form.Root);
        return card.Root;
    }

    private static DomNode EnvironmentDemo()
    {
        var card = Ui.Specimen(
            "public",
            "Environment",
            "The demo's app-owned Env helper reads appsettings.json with HttpClient and the .NET JSON configuration provider, then appsettings.Development.json or appsettings.Production.json overrides it for one mode. A local host counts as development; any other host counts as production. The controls package does not include Env.",
            wide: true);
        var demo = Ui.Demo(card, stack: true);

        var lines = new Stack(StackDirection.Vertical, "4px");
        var mode = Dom.Create("span", "md-text-sm", "");
        var dev = Dom.Create("span", "md-text-sm", "");
        var api = Dom.Create("span", "md-text-sm", "");
        var app = Dom.Create("span", "md-text-sm", "");
        var experiments = Dom.Create("span", "md-text-sm", "");
        lines.Add(mode).Add(dev).Add(api).Add(app).Add(experiments);

        void Read()
        {
            mode.SetText("Mode: " + Env.Mode);
            dev.SetText("Is development: " + (Env.IsDevelopment ? "yes" : "no"));
            api.SetText("API_URL: " + Env.Get("API_URL", "(not set)"));
            app.SetText("APP_NAME: " + Env.Get("APP_NAME", "(not set)"));
            experiments.SetText(
                "SHOW_EXPERIMENTS: " + Env.GetBool("SHOW_EXPERIMENTS") +
                " \u00b7 timeout " + Env.GetInt("REQUEST_TIMEOUT_SECONDS") + "s");
        }

        Read();
        demo.Add(lines.Root);
        demo.Add(new Button("Read again", ButtonVariant.Text, Read, "refresh").Root);

        return card.Root;
    }

    /// <summary>One object that four controls read and write.</summary>
    private sealed class Profile
    {
        public string Name = "Ada Lovelace";

        public string Plan = "Team";

        public int Seats = 5;

        public bool News = true;
    }

    private static string Describe(Profile profile) =>
        (string.IsNullOrWhiteSpace(profile.Name) ? "(no name)" : profile.Name) +
        " \u00b7 " + profile.Plan + " \u00b7 " + profile.Seats +
        (profile.Seats == 1 ? " seat" : " seats") +
        (profile.News ? " \u00b7 news on" : " \u00b7 news off");

    private static DomNode ModelForm()
    {
        var card = Ui.Specimen(
            "sync_alt",
            "A form on a model",
            "One model object behind four controls. Each control reads the model and writes it back as you type. Submit checks the rules and the error provider lists what is wrong.",
            wide: true);
        var demo = Ui.Demo(card, stack: true);

        var name = new TextField("Your name").Required();
        var plan = new SelectField("Plan", new[] { "Free", "Team", "Company" }).Required();
        var seats = new Slider("Seats", 1, 20, 5);
        var news = new Switch("Product news", true);

        var summary = Dom.Div("md-text-sm");
        var errors = new ErrorProvider();

        // The fields carry the browser's own required flag. Turn that off so the
        // C# rules report the messages instead of the native bubbles.
        var form = new MaterialForm().NoValidate();

        var model = new FormModel<Profile>(new Profile())
            .ErrorsOn(errors)
            .Bind(name, m => m.Name, (m, value) => m.Name = value)
            .Bind(plan, m => m.Plan, (m, value) => m.Plan = value)
            .Bind(seats, m => m.Seats, (m, value) => m.Seats = value)
            .Bind(news, m => m.News, (m, value) => m.News = value)
            .Rule(
                m => string.IsNullOrWhiteSpace(m.Name)
                    ? "Enter your name."
                    : m.Name.Trim().Length < 2 ? "Use at least two letters." : null,
                name.Input)
            .Rule(m => string.IsNullOrWhiteSpace(m.Plan) ? "Choose a plan." : null, plan.Select)
            .OnChange(m => summary.SetText(Describe(m)));

        summary.SetText(Describe(model.Value));

        var row = Dom.Div("md-form__row");
        row.Add(name.Root);
        row.Add(plan.Root);
        form.Add(row);
        form.Add(seats.Root);
        form.Add(news.Root);
        form.Add(summary);
        form.Add(errors.Root);

        var actions = Dom.Div("md-form__actions");
        actions.Add(new Button("Save the model", ButtonVariant.Filled, null, "check").Submit().Root);
        actions.Add(new Button("Reset", ButtonVariant.Text, () =>
        {
            model.SetModel(new Profile());
            model.ClearErrors();
            summary.SetText(Describe(model.Value));
        }).Root);

        // The model can show a message from outside its rules too.
        actions.Add(new Button("Server error", ButtonVariant.Text, () =>
            model.SetError(name.Input, "This name is taken.")).Root);

        form.Add(actions);

        form.OnSubmit(() =>
        {
            if (model.Validate())
            {
                Ui.Notify("Saved " + model.Read().Name + " on the " + model.Value.Plan + " plan.");
                return;
            }

            Ui.Notify("Fix the fields in the list, then submit again.");
        });

        demo.Add(form.Root);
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
        demo.Add(new RadioGroup("plan", new[] { "Starter", "Team", "Enterprise" }, "Team", value => Ui.Notify("Plan set to " + value + "."))
            .Direction(StackDirection.Horizontal).Root);
        demo.Add(Divider.Create());
        demo.Add(new Switch("Compact density", false, on => Ui.Notify(on ? "Compact density on." : "Compact density off.")).Root);
        demo.Add(new Slider("Corner radius", 0, 28, 16, null, "px").Root);

        var chips = new ChipSet();
        chips.Add(new Chip("Design", icon: "palette", selected: true, filter: true, onToggle: on => Ui.Notify("Design " + (on ? "selected." : "cleared."))));
        chips.Add(new Chip("Forms", icon: "edit_note", filter: true, onToggle: on => Ui.Notify("Forms " + (on ? "selected." : "cleared."))));
        chips.Add(new Chip("Data", icon: "table_chart", filter: true, onToggle: on => Ui.Notify("Data " + (on ? "selected." : "cleared."))));
        // The chip needs its own handle to leave the page, so it is built first.
        Chip? removable = null;
        removable = new Chip("Removable", icon: "label", removable: true, onRemove: () =>
        {
            removable?.Remove();
            Ui.Notify("Chip removed.");
        });
        chips.Add(removable!);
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
        row.Add(new Button("Remove the menu", ButtonVariant.Text, () =>
        {
            menu.Remove();
            Ui.Notify("The menu and its trigger left the page.");
        }).Root);
        demo.Add(row);

        // A snackbar made for one message can leave the page again, and so can a
        // drawer scrim.
        var temp = new Snackbar("This snackbar comes off the page.", "Remove", null);
        var cleanup = Dom.Div("md-row");
        cleanup.Add(new Button("Show a snackbar", ButtonVariant.Outlined, () => temp.Show(60000)).Root);
        cleanup.Add(new Button("Remove the snackbar", ButtonVariant.Text, () => temp.Remove()).Root);
        cleanup.Add(new Button("Drop a drawer scrim", ButtonVariant.Text, () =>
        {
            var drawer = new NavigationDrawer();
            drawer.RemoveScrim();
            Ui.Notify("A drawer scrim was made and removed.");
        }).Root);
        demo.Add(cleanup);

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
        var notes = Dom.Paragraph("md-text-sm", "The third panel. Its tab is disabled.");

        var code = Ui.CodeBlock(
            "<span class=\"k\">var</span> tabs = <span class=\"k\">new</span> <span class=\"t\">Tabs</span>(\n" +
            "    <span class=\"k\">new</span>[] { <span class=\"s\">\"Preview\"</span>, <span class=\"s\">\"C#\"</span>, <span class=\"s\">\"Notes\"</span> },\n" +
            "    <span class=\"k\">new</span> <span class=\"t\">DomNode</span>[] { preview, code, notes },\n" +
            "    icons: <span class=\"k\">new</span> <span class=\"k\">string</span>?[] { <span class=\"s\">\"home\"</span>, <span class=\"s\">\"code\"</span>, <span class=\"s\">\"info\"</span> },\n" +
            "    badges: <span class=\"k\">new</span> <span class=\"k\">string</span>?[] { <span class=\"k\">null</span>, <span class=\"s\">\"3\"</span>, <span class=\"k\">null</span> },\n" +
            "    disabled: <span class=\"k\">new</span> <span class=\"k\">bool</span>[] { <span class=\"k\">false</span>, <span class=\"k\">false</span>, <span class=\"k\">true</span> })\n" +
            "    .<span class=\"t\">Border</span>().<span class=\"t\">Scrollable</span>();\n\n" +
            "page.Add(tabs.Root);");

        var tabs = new Tabs(
            new[] { "Preview", "C#", "Notes" },
            new DomNode[] { preview, code, notes },
            icons: new string?[] { "home", "code", "info" },
            badges: new string?[] { null, "3", null },
            disabled: new bool[] { false, false, true })
            .Border()
            .Scrollable();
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

    private static DomNode Banners()
    {
        var card = Ui.Specimen(
            "campaign",
            "Banner",
            "A full-width message that stays in the page flow, with one action and a dismiss control.",
            wide: true);
        var demo = Ui.Demo(card, stack: true);

        demo.Add(new Banner(
            "Trial ends in 3 days",
            "Add a payment method to keep the workspace and its build history.",
            AlertSeverity.Warning)
            .Action("Add payment", () => Ui.Notify("Payment settings opened."))
            .Dismiss(() => Ui.Notify("Banner dismissed."))
            .Root);

        demo.Add(new Banner(
            "Deploy finished",
            "The site is live at pearlve.github.io/materialwasm.",
            AlertSeverity.Success)
            .Action("Open site", () => Ui.Notify("Site opened."))
            .Root);

        return card.Root;
    }

    private static DomNode LoadingStates()
    {
        var card = Ui.Specimen(
            "schedule",
            "Loading, empty and timeline",
            "Shimmering placeholders, a centered empty state, and a vertical timeline for progress that has history.");
        var demo = Ui.Demo(card, stack: true);

        var skeletonCard = Dom.Div("md-mini-card");
        var head = Dom.Div("md-skeleton-row");
        head.Add(new Skeleton(SkeletonShape.Circle).Root);
        var headLines = Dom.Div("md-stack");
        headLines.Add(new Skeleton(SkeletonShape.Text, "70%").Root);
        headLines.Add(new Skeleton(SkeletonShape.Text, "45%").Root);
        head.Add(headLines);
        skeletonCard.Add(head);
        skeletonCard.Add(Skeleton.Paragraph(2));
        skeletonCard.Add(new Skeleton(SkeletonShape.Rect, null, "82px").Root);
        demo.Add(skeletonCard);

        demo.Add(new EmptyState(
            "folder",
            "No projects yet",
            "Projects you create appear here. Start from a template or import an existing repository.",
            new Button("New project", ButtonVariant.Tonal, () => Ui.Notify("New project dialog would open here."), "add").Root).Root);

        var timeline = new Timeline();
        timeline.Add("Brief approved", "09:12", "Scope and budget signed off by the client.", done: true);
        timeline.Add("Design tokens", "11:40", "Light, dark and eight accent palettes generated.", done: true);
        timeline.Add("Component build", "Now", "Navigation, sheets and loading states are wired to the DOM.", icon: "sync");
        demo.Add(timeline.Root);

        return card.Root;
    }

    private static DomNode ResponsiveNav()
    {
        var card = Ui.Specimen(
            "grid_view",
            "Navigation rail & bar",
            "Two compact navigation patterns: a vertical rail for medium widths and a bottom bar for phones.");
        var demo = Ui.Demo(card, stack: true);

        var rail = new NavigationRail();
        rail.AddItem("home", "Home", "overview", true);
        rail.AddItem("widgets", "Components", "components");
        rail.AddItem("table_chart", "Data", "data");
        rail.AddItem("palette", "Theme", "theming");

        var shell = Dom.Div("md-rail-demo");
        shell.Add(rail.Root);
        var preview = Dom.Div("md-stack");
        preview.Add(Dom.Span("md-label", "RAIL PATTERN"));
        preview.Add(new Alert(
            "Icons stay put",
            "The rail keeps one column of icon and label targets and moves the selection with a click.",
            AlertSeverity.Info).Root);
        shell.Add(preview);
        demo.Add(shell);

        var bar = new NavigationBar();
        bar.AddItem("home", "Home", "overview", true);
        bar.AddItem("widgets", "Components", "components");
        bar.AddItem("edit_note", "Forms", "forms");
        bar.AddItem("palette", "Theme", "theming");
        demo.Add(bar.Root);

        return card.Root;
    }

    private static DomNode BottomAppBars()
    {
        var card = Ui.Specimen(
            "menu",
            "Bottom app bar",
            "A bar of icon actions at the bottom edge, with a slot for a FAB.",
            wide: true);
        var demo = Ui.Demo(card, stack: true);

        var bar = new BottomAppBar();
        bar.AddAction("home", "Home", () => Ui.Notify("Home."), selected: true);
        bar.AddAction("search", "Search", () => Ui.Notify("Search."));
        bar.AddAction("notifications", "Alerts", () => Ui.Notify("Alerts."));
        var fab = new Fab("add", null, () => Ui.Notify("New item."));
        fab.Root.Aria("label", "New item");
        bar.Fab(fab);
        demo.Add(bar.Root);

        var actions = new BottomAppBar();
        actions.AddAction("edit", "Edit", () => Ui.Notify("Edit."));
        actions.AddAction("share", "Share", () => Ui.Notify("Share."));
        actions.AddAction("delete", "Delete", () => Ui.Notify("Delete."));
        demo.Add(actions.Root);

        return card.Root;
    }

    private static DomNode SideSheets()
    {
        var card = Ui.Specimen(
            "view_sidebar",
            "Side sheet",
            "A panel that slides in from the edge, on the native dialog element. Escape and a backdrop click close it.",
            wide: true);
        var demo = Ui.Demo(card, stack: true);

        var body = Dom.Div("md-stack");
        body.Add(Dom.Paragraph("md-text-sm md-muted", "Settings stay next to the page instead of covering it."));
        body.Add(new TextField("Project name", TextFieldType.Text, FieldVariant.Outlined, null, "folder").Root);
        body.Add(new SelectField("Visibility", new[] { "Private", "Team", "Public" }, "Team").Root);
        body.Add(new Switch("Email on deploy", true).Root);

        var end = new SideSheet(
            "Project settings",
            body,
            new DialogAction("Close"),
            new DialogAction("Save", () => Ui.Notify("Settings saved."), primary: true));

        var startBody = () =>
        {
            var body = Dom.Div("md-stack");
            body.Add(Dom.Paragraph("md-text-sm md-muted", "This sheet is made on each open, so a closed sheet leaves no nodes. The other one stays on the page."));
            body.Add(new Checkbox("Published only", true).Root);
            body.Add(new Checkbox("Owned by me").Root);
            return body;
        };

        // A sheet that removes itself on close is made again for each open.
        var openStart = new Button("Open from the start", ButtonVariant.Outlined, null, "view_sidebar");
        openStart.Root.On("click", () =>
        {
            var sheet = new SideSheet(
                "Filters",
                startBody(),
                new DialogAction("Reset"),
                new DialogAction("Apply", () => Ui.Notify("Filters applied."), primary: true))
                .Side(SheetSide.Start);
            sheet.OnClose(() => sheet.Remove());
            sheet.Open();
        });

        var row = Dom.Div("md-row");
        row.Add(new Button("Open from the end", ButtonVariant.Tonal, end.Open, "view_sidebar").Root);
        row.Add(openStart.Root);
        demo.Add(row);

        return card.Root;
    }

    private static DomNode Overlays()
    {
        var card = Ui.Specimen(
            "touch_app",
            "Sheets, carousel & split actions",
            "A bottom sheet on the native dialog element, a single-slide carousel with dots, and a split button that joins a menu to its primary action.",
            wide: true);
        var demo = Ui.Demo(card, stack: true);

        // A sheet that removes itself on close is made again for each open.
        var openSheet = new Button("Open bottom sheet", ButtonVariant.Tonal, null, "arrow_upward");
        openSheet.Root.On("click", () =>
        {
            var sheet = new BottomSheet(
                "Share this build",
                Dom.Paragraph(string.Empty, "The sheet rises from the bottom edge. Escape and a backdrop click close it, like any other dialog."),
                new DialogAction("Cancel"),
                new DialogAction("Copy link", () => Ui.Notify("Link copied."), primary: true));
            sheet.OnClose(() => sheet.Remove());
            sheet.Open();
        });

        var row = Dom.Div("md-row");
        row.Add(openSheet.Root);

        var split = new SplitButton("Publish", () => Ui.Notify("Published to the staging URL."), "rocket_launch");
        split.AddItem("Publish to preview", "visibility", () => Ui.Notify("Published to preview."));
        split.AddItem("Publish and notify", "notifications", () => Ui.Notify("Published and the team was notified."));
        split.AddDivider();
        split.AddItem("Schedule release", "schedule", () => Ui.Notify("Release scheduled."));
        row.Add(split.Root);
        demo.Add(row);

        var slides = new[]
        {
            Slide("Compose, do not configure", "Each component is a C# object with a root node and event handlers.", "linear-gradient(135deg, #6750a4, #9a4058)"),
            Slide("Tokens do the styling", "One CSS token sheet drives both schemes and all eight accents.", "linear-gradient(135deg, #0061a4, #006c4c)"),
            Slide("One wasm artifact", "No virtual DOM and no JavaScript framework at runtime.", "linear-gradient(135deg, #8b5000, #6750a4)"),
        };
        demo.Add(new Carousel(slides).Root);

        var dialStage = Dom.Div("md-dial-stage");
        dialStage.Add(Dom.Span("md-dial-stage__hint", "Speed dial: tap the pencil"));
        var dial = new SpeedDial("edit", "Quick actions");
        dial.AddAction("edit", "Edit", () => Ui.Notify("Edit selected."));
        dial.AddAction("share", "Share", () => Ui.Notify("Shared."));
        dial.AddAction("delete", "Delete", () => Ui.Notify("Deleted."));
        dialStage.Add(dial.Root);
        demo.Add(dialStage);

        var area = Dom.Div("md-ctx-area");
        area.Add(Icons.Create("touch_app", "md-icon"));
        area.Add(Dom.Span(string.Empty, "Right-click this panel for a context menu"));
        var context = new ContextMenu(area);
        context.AddItem("Open in new tab", "open_in_new", () => Ui.Notify("Opened in a new tab."));
        context.AddItem("Copy link", "content_copy", () => Ui.Notify("Link copied."));
        context.AddDivider();
        context.AddItem("Delete", "delete", () => Ui.Notify("Deleted."));
        demo.Add(area);

        var ctxRow = Dom.Div("md-row");
        ctxRow.Add(new Button("Remove the context menu", ButtonVariant.Text, () =>
        {
            context.Remove();
            Ui.Notify("The context menu left the page.");
        }).Root);
        demo.Add(ctxRow);

        return card.Root;
    }

    private static DomNode Slide(string title, string body, string gradient)
    {
        var slide = Dom.Div("md-carousel__slide-content");
        slide.Style("background-image", gradient);
        slide.Add(Dom.Span("md-carousel__slide-title", title));
        slide.Add(Dom.Paragraph("md-carousel__slide-text", body));
        return slide;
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
            "Ahead-of-time guide and API reference",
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
