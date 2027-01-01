using System;
using System.Collections.Generic;
using System.ComponentModel.DataAnnotations;
using System.Net.Http;
using System.Threading.Tasks;
using MaterialWasm;

namespace MaterialSite;

/// <summary>
/// The list of controls in the drawer, and one card per control group. Controls
/// that only work together share one card. A card has two tabs: the live group,
/// and the C# that makes it.
/// </summary>
internal static class Catalog
{
    internal sealed record Entry(
        string Id,
        string Icon,
        string Name,
        string Description,
        Func<DomNode> Preview,
        string Code);

    /// <summary>
    /// The build step of each card, by control id. A card fills this in when it
    /// is made, and a drawer click runs it, so a control builds before the card
    /// scrolls into view.
    /// </summary>
    private static readonly Dictionary<string, Action> Builders = new();

    /// <summary>
    /// The controls a drawer click asked for before their card existed. The
    /// batch that makes the card builds it, and goes to it.
    /// </summary>
    private static readonly HashSet<string> Pending = new();

    /// <summary>
    /// Builds the cards up to a control, now. A drawer click on a card that is
    /// not there yet calls it, so the page goes to the card at once.
    /// </summary>
    private static Action<string>? Flush;

    /// <summary>Adds one drawer item per control, under its own heading, and returns the filter of the search box.</summary>
    public static Action<string> AddToDrawer(NavigationDrawer drawer)
    {
        var heading = drawer.AddSection("Controls");
        var links = new List<(DomNode Item, string Name, string Id)>();

        foreach (var entry in Entries)
        {
            var item = drawer.AddItem(entry.Icon, entry.Name, "control-" + entry.Id);
            item.SetAttr("href", "components/" + entry.Id);
            var id = entry.Id;
            item.On("click", () =>
            {
                // The card may not exist yet: the page adds the cards in
                // batches. The batch builds this one when it arrives.
                if (Builders.TryGetValue(id, out var build))
                {
                    build();
                    return;
                }

                Pending.Add(id);
                Flush?.Invoke(id);
            });
            links.Add((item, entry.Name, entry.Id));
        }

        var empty = Dom.Create("span", "md-drawer__empty", "No controls match.");
        empty.SetAttr("hidden", string.Empty);
        drawer.Items.Add(empty);

        return query =>
        {
            var text = query.Trim();
            var shown = 0;
            foreach (var link in links)
            {
                var match = text.Length == 0
                    || link.Name.Contains(text, StringComparison.OrdinalIgnoreCase)
                    || link.Id.Contains(text, StringComparison.OrdinalIgnoreCase);
                link.Item.SetAttr("hidden", match ? null : string.Empty);
                if (match) shown++;
            }

            heading.SetAttr("hidden", shown == 0 ? string.Empty : null);
            empty.SetAttr("hidden", shown > 0 ? string.Empty : null);
        };
    }

    /// <summary>The control index: every control links to its own page.</summary>
    public static DomNode CreateIndex()
    {
        var section = new Section("components", "md-doc-page");
        var container = Container.Create();

        var head = Dom.Div("md-section-head");
        var label = Dom.Span("md-eyebrow");
        label.Add(Icons.Create("list"));
        label.Add(Dom.Span(string.Empty, "Component index"));
        head.Add(label);
        head.Add(Dom.Create("h2", "md-headline", "Every control has its own page"));
        head.Add(Dom.Paragraph(
            "md-lead",
            "Pick a control to open its live preview, its markup and its C# code. Use the search box in the drawer to find one faster."));
        container.Add(head);

        var grid = Dom.Div("md-index-grid");
        foreach (var entry in Entries)
        {
            var link = Dom.Create("a", "md-index-card");
            link.SetAttr("href", "components/" + entry.Id);
            var id = entry.Id;
            link.On("click", () =>
            {
                if (Builders.TryGetValue(id, out var build)) build();
            });
            link.Add(Icons.Create(entry.Icon, "md-icon md-index-card__icon"));
            var body = Dom.Div("md-index-card__body");
            body.Add(Dom.Span("md-index-card__name", entry.Name));
            body.Add(Dom.Span("md-index-card__desc", entry.Description));
            link.Add(body);
            grid.Add(link);
        }
        container.Add(grid);

        section.Add(container);
        return section.Root;
    }

    /// <summary>One page per control, with a preview tab and a code tab each.</summary>
    public static DomNode Create()
    {
        var pages = Dom.Div("md-doc-pages");

        // The pages arrive in small batches after the first paint, so the page
        // shows its overview and the drawer before the 105 control pages exist.
        // Dom.After is the same call in both back ends.
        var entries = Entries;
        var next = 0;

        void BuildOne()
        {
            var entry = entries[next++];
            var page = new Section("control-" + entry.Id, "md-doc-page md-doc-page--control");
            var container = Container.Create();
            container.Add(PageHead(entry));
            container.Add(Card(entry));
            page.Add(container);
            pages.Add(page.Root);

            // A click that came before this page: build it now, and go to it,
            // because the browser found no target at click time.
            if (Pending.Remove(entry.Id))
            {
                if (Builders.TryGetValue(entry.Id, out var build)) build();
            }
            else if (IsCurrentRoute("components/" + entry.Id) && Builders.TryGetValue(entry.Id, out var eager))
            {
                // A direct link to this control: build its preview now.
                eager();
            }
        }

        void Batch()
        {
            var end = Math.Min(next + 12, entries.Length);
            while (next < end) BuildOne();
            if (next < entries.Length) Dom.After(1, Batch);
        }

        // A click on a page that is not there yet builds the pages up to it.
        Flush = id =>
        {
            var target = Array.FindIndex(entries, e => e.Id == id);
            if (target < 0) return;
            while (next <= target && next < entries.Length) BuildOne();
        };

        Dom.After(1, Batch);
        return pages;
    }

    private static bool IsCurrentRoute(string route)
    {
        var path = Dom.CurrentPath();
        if (string.IsNullOrEmpty(path)) return false;
        path = path.TrimEnd('/');
        return path == route || path.EndsWith("/" + route, StringComparison.Ordinal);
    }

    private static DomNode PageHead(Entry entry)
    {
        var head = Dom.Div("md-doc-head");
        var back = Dom.Create("a", "md-doc-head__back", "All components");
        back.SetAttr("href", "components");
        head.Add(back);
        head.Add(Dom.Create("h1", "md-headline", entry.Name));
        head.Add(Dom.Paragraph("md-lead", entry.Description));
        return head;
    }

    private static DomNode Card(Entry entry)
    {
        var card = Ui.Specimen(entry.Icon, entry.Name, entry.Description, wide: true);
        card.Root.Class("md-catalog__card");

        // The preview waits for the first open. A page of 105 live groups
        // costs a lot of nodes and memory, and most cards are never opened.
        var slot = Dom.Div("md-stack");
        var waiting = Dom.Div("md-stack");
        waiting.Add(Dom.Paragraph("md-text-sm md-muted", "The preview builds when you open this card."));
        slot.Add(waiting);

        var built = false;
        void Build()
        {
            if (built) return;
            built = true;
            waiting.Detach();
            slot.Add(entry.Preview());
            var sizes = SizeSamples.Build(entry.Id);
            if (sizes is not null) slot.Add(sizes);
        }

        waiting.Add(new Button("Build the preview", ButtonVariant.Text, Build).Root);
        Builders[entry.Id] = Build;

        // The code text is a long string, and a copy of it costs more than the
        // tabs. It builds on the first look at the Code tab.
        var codeSlot = Dom.Div("md-stack");
        var codeBuilt = false;
        void BuildCode()
        {
            if (codeBuilt) return;
            codeBuilt = true;
            codeSlot.Add(Ui.Snippet(entry.Code));
        }

        var tabs = new Tabs(
            new[] { "Preview", "Code" },
            new DomNode[] { slot, codeSlot });
        tabs.OnSelect(index =>
        {
            if (index == 0) Build();
            else BuildCode();
        });

        card.Root.Add(tabs.Root);
        return card.Root;
    }

    /// <summary>The name of every control, so a page can list and filter them.</summary>
    internal static string[] Names
    {
        get
        {
            var entries = Entries;
            var names = new string[entries.Length];
            for (var i = 0; i < entries.Length; i++) names[i] = entries[i].Name;
            return names;
        }
    }

    private static Entry[] Entries => new[]
    {
        new Entry("accordion", "expand_more", "Accordion",
            "A titled section that opens and closes.",
            () => new Accordion("Shipping", Dom.Paragraph("md-text-sm", "Ships in two working days."), true).Root,
            @"var more = new Accordion(
    ""Shipping"", Dom.Paragraph(""md-text-sm"", ""Ships in two days.""), true);
page.Add(more.Root);"),

        new Entry("alert", "warning", "Alert",
            "A highlighted message inside the page.",
            () => new Alert("Saved", "Your changes are on the server.", AlertSeverity.Success).Root,
            @"var note = new Alert(
    ""Saved"", ""Your changes are on the server."", AlertSeverity.Success);
page.Add(note.Root);"),

        new Entry("anchor-bar", "link", "Anchor bar",
            "A short row of links to parts of one page.",
            () => new AnchorBar().Add("Buttons", "control-button").Add("Cards", "control-card").Root,
            @"var bar = new AnchorBar()
    .Add(""Buttons"", ""control-button"")
    .Add(""Cards"", ""control-card"");
page.Add(bar.Root);"),

        new Entry("app-shell", "space_dashboard", "App shell",
            "A top bar, an optional rail and the page content.",
            () => new AppShell(new TopAppBar("Console").Root, Dom.Paragraph("md-text-sm", "The content sits here.")).Root,
            @"var shell = new AppShell(new TopAppBar(""Console"").Root);
shell.Add(Dom.Paragraph(""md-text-sm"", ""The content sits here.""));
page.Add(shell.Root);"),

        new Entry("autocomplete", "search", "Autocomplete",
            "A text field that suggests options as the user types, with one pick or chips in multi mode.",
            () => AutocompletePreview(),
            @"var find = new Autocomplete(
    ""Find a component"", new[] { ""Button"", ""Card"", ""Dialog"" });
page.Add(find.Root);

var people = new[] { ""Ada"", ""Grace"", ""Linus"", ""Margaret"" };
var reviewers = new Autocomplete(""Reviewers"", people)
    .Multi(2)
    .SetValues(new[] { ""Ada"" })
    .OnSelectionChanged(values => Aot.Log(string.Join("", "", values)));
page.Add(reviewers.Root);"),

        new Entry("avatar", "person", "Avatar",
            "One or two letters, or an icon, for a person.",
            () => new Avatar("AL").Root,
            @"var avatar = new Avatar(""AL"");
page.Add(avatar.Root);"),

        new Entry("badge", "notifications", "Badge",
            "A small count on the corner of a control.",
            () => new Badge(new IconButton("notifications", "Notifications").Root, "3").Root,
            @"var bell = new Badge(
    new IconButton(""notifications"", ""Notifications"").Root, ""3"");
page.Add(bell.Root);"),

        new Entry("banner", "campaign", "Banner",
            "A full-width message at the top of a page.",
            () => new Banner("Update ready", "Reload to get the new build.", AlertSeverity.Info).Root,
            @"var banner = new Banner(
    ""Update ready"", ""Reload to get the new build."", AlertSeverity.Info);
page.Add(banner.Root);"),

        new Entry("bottom-app-bar", "web", "Bottom app bar",
            "A bar at the bottom edge with up to five actions.",
            () => new BottomAppBar()
                .AddAction("home", "Home", () => Ui.Notify("Home."), true)
                .AddAction("search", "Search", () => Ui.Notify("Search."))
                .Root,
            @"var bar = new BottomAppBar()
    .AddAction(""home"", ""Home"", null, true)
    .AddAction(""search"", ""Search"");
page.Add(bar.Root);"),

        new Entry("bottom-sheet", "expand_more", "Bottom sheet",
            "A panel that rises from the bottom edge for one decision.",
            () => BottomSheetPreview(),
            @"var sheet = new BottomSheet(
    ""Share this build"", content, new DialogAction(""Close""));
page.Add(sheet.Root);
sheet.Open();"),

        new Entry("breadcrumbs", "chevron_right", "Breadcrumbs",
            "The path back to the page that a visitor came from.",
            () => new Breadcrumbs(
                new[] { "Home", "Components", "Buttons" },
                new string?[] { "overview", "components", null }).Root,
            @"var path = new Breadcrumbs(
    new[] { ""Home"", ""Components"", ""Buttons"" },
    new string?[] { ""overview"", ""components"", null });
page.Add(path.Root);"),

        new Entry("button", "smart_button", "Button",
            "Five emphasis levels. A click calls the handler you give it.",
            () => new Button("Save", ButtonVariant.Filled, () => Ui.Notify("Saved.")).Root,
            @"var save = new Button(
    ""Save"", ButtonVariant.Filled, () => Ui.Notify(""Saved.""));
page.Add(save.Root);"),

        new Entry("button-group", "widgets", "Button group",
            "A row of buttons joined at the edges with one shared variant and size.",
            () => ButtonGroupPreview(),
            @"var group = new ButtonGroup(ButtonVariant.Outlined);
group.Add(""Save"", () => Ui.Notify(""Saved.""));
group.Add(""Publish"", () => Ui.Notify(""Published.""));
page.Add(group.Root);"),

        new Entry("calendar", "calendar_today", "Calendar",
            "A month grid for picking one day, with no time.",
            () => new Calendar(DateTime.Today, date => Ui.Notify("Picked " + date.ToString("d MMM"))).Root,
            @"var month = new Calendar(
    DateTime.Today, day => Aot.Log(day.ToString(""yyyy-MM-dd"")));
page.Add(month.Root);"),

        new Entry("calendar-scheduler", "schedule", "Calendar scheduler",
            "A full-size month scheduler for adding, editing and deleting events.",
            () => SchedulerPreview(),
            @"var scheduler = new CalendarScheduler(DateTime.Today)
    .SetEvents(new[]
    {
        new ScheduleEvent(""Design review"", DateTime.Today,
            new TimeSpan(10, 0, 0), new TimeSpan(11, 0, 0)),
    })
    .OnAdd(item => Aot.Log(""Added "" + item.Title))
    .OnEdit(item => Aot.Log(""Saved "" + item.Title))
    .OnDelete(item => Aot.Log(""Deleted "" + item.Title));
page.Add(scheduler.Root);"),

        new Entry("card", "space_dashboard", "Card",
            "A surface for one subject, with a title, a body and actions.",
            () => new Card(CardVariant.Outlined)
                .Title("Order #1042")
                .Body("Arrives on Friday.")
                .Root,
            @"var card = new Card(CardVariant.Outlined)
    .Title(""Order #1042"")
    .Body(""Arrives on Friday."");
page.Add(card.Root);"),

        new Entry("carousel", "image", "Carousel",
            "Slides with previous and next controls.",
            () => Carousel(),
            @"var slides = new DomNode[] { first.Root, second.Root };
var gallery = new Carousel(slides);
page.Add(gallery.Root);"),

        new Entry("checkbox", "done_all", "Checkbox",
            "One item that is on or off.",
            () => new Checkbox("Email me about new controls", true).Root,
            @"var news = new Checkbox(""Email me about new controls"", true);
page.Add(news.Root);"),

        new Entry("chip", "label", "Chip",
            "A small label. It can filter, and it can be removed.",
            () => new Chip("Design", icon: "palette", selected: true, filter: true).Root,
            @"var design = new Chip(
    ""Design"", icon: ""palette"", selected: true, filter: true,
    onToggle: on => Aot.Log(on));
page.Add(design.Root);"),

        new Entry("chip-set", "label", "Chip set",
            "A wrapping row of chips that keeps one active choice.",
            () => Chips(),
            @"var set = new ChipSet();
set.Add(new Chip(""Design"", filter: true));
set.Add(new Chip(""Code"", filter: true));
page.Add(set.Root);"),

        new Entry("circular-progress", "sync", "Circular progress",
            "A ring that shows that work is running.",
            () => new CircularProgress("Loading").Root,
            @"var ring = new CircularProgress(""Loading"");
page.Add(ring.Root);"),

        new Entry("cluster", "label", "Cluster",
            "A row that wraps its children on a narrow page.",
            () => Cluster(),
            @"var row = new Cluster(""8px"");
row.Add(save.Root);
row.Add(cancel.Root);
page.Add(row.Root);"),

        new Entry("collapse", "expand_more", "Collapse",
            "A panel that opens and closes with a slide.",
            () => CollapsePreview(),
            @"var panel = new Collapse(Dom.Paragraph(""md-text"", ""More details.""));
var toggle = new Button(""Show details"", ButtonVariant.Outlined, () => panel.Toggle());
page.Add(toggle.Root);
page.Add(panel.Root);"),

        new Entry("color-field", "palette", "Colour field",
            "A palette with one colour chosen, with a normal example and an error example.",
            () => ColorFieldPreview(),
            @"var accent = new ColorField(""Accent"", ""#6750a4"");
accent.OnChange(value => Aot.Log(value));
page.Add(accent.Root);

var invalid = new ColorField(""Required accent"", ""#6750a4"");
invalid.Error(""Pick an accent colour."");
page.Add(invalid.Root);"),

        new Entry("columns", "view_sidebar", "Columns",
            "Two or more equal columns that fold to one on a narrow page.",
            () => Columns(),
            @"var columns = new Columns(2);
columns.Add(first);
columns.Add(second);
page.Add(columns.Root);"),

        new Entry("command-palette", "terminal", "Command palette",
            "A searchable list of the actions of a page.",
            () => Palette(),
            @"var palette = new CommandPalette()
    .Add(""Open settings"", ""settings"", () => Aot.Log(""settings""))
    .Add(""New project"", ""add"", () => Aot.Log(""new""));
page.Add(palette.Root);
palette.Open();"),

        new Entry("confirm", "help", "Confirm",
            "A yes or no dialog for one action.",
            () => ConfirmPreview(),
            @"Confirm.Ask(
    ""Delete this file?"",
    ""The file leaves the server for good."",
    () => Aot.Log(""deleted""));"),

        new Entry("container", "dashboard", "Container",
            "A centred page width with a side margin.",
            () => ContainerPreview(),
            @"var page = Container.Create();
page.Add(content);
root.Add(page);"),

        new Entry("context-menu", "more_vert", "Context menu",
            "A menu on a right click of one node.",
            () => ContextMenuPreview(),
            @"var menu = new ContextMenu(target);
menu.AddItem(""Rename"", ""edit"", () => Aot.Log(""rename""));
page.Add(menu.Root);"),

        new Entry("copy-button", "content_copy", "Copy button",
            "A button that puts text on the clipboard.",
            () => new CopyButton("dotnet new mataot").Root,
            @"var copy = new CopyButton(""dotnet new mataot"");
page.Add(copy.Root);"),

        new Entry("data-grid", "table_chart", "Data grid",
            "A table that pages, searches and sorts its rows.",
            () => Grid2(),
            @"var grid = new DataGrid(5, ""Package"", ""Owner"")
    .AddRow(""materialwasm"", ""Ada"")
    .AddRow(""mataot"", ""Grace"");
page.Add(grid.Root);"),

        new Entry("date-picker", "today", "Date picker",
            "A docked month calendar. A click reports the day.",
            () => new DatePicker(DateTime.Today, date => Ui.Notify("Date " + date.ToString("d MMM yyyy"))).Root,
            @"var date = new DatePicker(
    DateTime.Today, day => Aot.Log(day.ToString(""yyyy-MM-dd"")));
page.Add(date.Root);"),

        new Entry("date-range-picker", "calendar_today", "Date range picker",
            "Two date fields for one span of time, with a normal example and an error example.",
            () => DateRangePickerPreview(),
            @"var range = new DateRangePicker(""From"", ""To"", span => Aot.Log(span.Days));
range.Span(new DateTime(2026, 12, 1), new DateTime(2026, 12, 12));
range.Supporting(""Two dates, in order."");
page.Add(range.Root);

var invalid = new DateRangePicker(""From"", ""To"");
invalid.Span(new DateTime(2026, 12, 12), new DateTime(2026, 12, 1));
invalid.Error(""The last date comes before the first."");
page.Add(invalid.Root);"),

        new Entry("description-list", "description", "Description list",
            "A label and a value, one pair per row.",
            () => Details(),
            @"var list = new DescriptionList()
    .Add(""Owner"", ""Ada Lovelace"")
    .Add(""Plan"", ""Team"");
page.Add(list.Root);"),

        new Entry("dialog", "chat", "Dialog and Dialog action",
            "A modal window with its action buttons. Dialog holds the content; each Dialog action adds one button.",
            () => DialogPreview(),
            @"var dialog = new Dialog(
    ""Ready to publish?"", content,
    new DialogAction(""Cancel""),
    new DialogAction(""Publish"", () => Aot.Log(""publish""), primary: true))
    .FixedHeader()
    .FixedFooter();
page.Add(dialog.Root);
dialog.Open();"),

        new Entry("divider", "remove", "Divider",
            "A thin line between two groups.",
            () => Divider.Create(),
            @"root.Add(Divider.Create());"),

        new Entry("empty-state", "inbox", "Empty state",
            "A short note for a place that holds nothing yet.",
            () => new EmptyState(
                "inbox",
                "No messages",
                "New mail arrives here.",
                new Button("Refresh", ButtonVariant.Text).Root).Root,
            @"var empty = new EmptyState(
    ""inbox"", ""No messages"", ""New mail arrives here."");
page.Add(empty.Root);"),

        new Entry("error-provider", "warning", "Error provider",
            "One error line per control that you name.",
            () => Errors(),
            @"var errors = new ErrorProvider();
page.Add(tags.Root);
page.Add(errors.Root);
errors.SetError(tags.Root, tags.Values.Length == 0 ? ""Add a tag."" : null);"),

        new Entry("expansion-card", "expand_more", "Expansion card",
            "A card that opens to show more content.",
            () => new ExpansionCard("Shipping", Dom.Paragraph("md-text-sm", "Ships in two working days."), true).Root,
            @"var card = new ExpansionCard(
    ""Shipping"", content, open: true);
page.Add(card.Root);"),

        new Entry("fab", "add", "Floating action button",
            "The main action of a page, with an optional label.",
            () => new Fab("add", "New project", () => Ui.Notify("New project.")).Root,
            @"var create = new Fab(
    ""add"", ""New project"", () => Ui.Notify(""New project.""));
page.Add(create.Root);"),

        new Entry("field", "label", "Field",
            "A label and a helper or error line around any control.",
            () => FieldPreview(),
            @"var field = new Field(""Notifications"", new Switch(""Email alerts"").Root,
                      ""You can change this later."");
page.Add(field.Root);"),

        new Entry("fieldset", "label", "Fieldset",
            "A group of related fields with a legend.",
            () => FieldsetPreview(),
            @"var group = new Fieldset(""Notifications"")
    .Add(new Switch(""Email alerts"", true).Root)
    .Add(new Switch(""Product news"").Root);
page.Add(group.Root);"),

        new Entry("file-field", "upload", "File field",
            "A field that takes one or more files. It can clear a file and play audio files.",
            () => new FileField("Voice note", "audio/*").Root,
            @"var files = new FileField(""Voice note"", ""audio/*"");
files.OnChange(names => Aot.Log(names.Length + "" files""));
page.Add(files.Root);"),

        new Entry("for-each", "list", "Keyed list",
            "One row per item. A filter or a sort keeps the rows that stay.",
            () => KeyedList(),
            @"var items = new Signal<string[]>(names);
var rows = Dom.Div(""md-list"");
var list = new ForEach<string>(rows, items,
    name => name,
    name => new ListItem(name).Root);
items.Set(picked);      // the rows that stay keep their nodes
page.Add(rows);"),

        new Entry("form-model", "sync_alt", "Form model",
            "Two-way binding between one model object and the fields, with data annotations as the rules.",
            () => Model(),
            @"var model = new FormModel<Profile>(new Profile())
    .ErrorsOn(errors)
    .Bind(name, m => m.Name, (m, value) => m.Name = value)
    .Bind(seats, m => m.Seats, (m, value) => m.Seats = value)
    .Annotations(m => m.Name, name.Input,
        new RequiredAttribute { ErrorMessage = ""Enter a name."" },
        new MinLengthAttribute(2) { ErrorMessage = ""Use two letters or more."" })
    .Annotations(m => m.Seats, seats.Input,
        new RangeAttribute(1, 50) { ErrorMessage = ""Seats must be 1 to 50."" });
form.OnSubmit(() => model.Validate());"),

        new Entry("grid", "grid_view", "Grid and Grid item",
            "A twelve-column grid and its cells. Grid holds the cells; each Grid item takes columns at each screen width, from xs to xxl. CSS applies the breakpoints when the layout width changes.",
            () => GridSpecimen(),
            @"var grid = new Grid(3);
grid.Add(new GridItem(first.Root).Xs(12).Sm(6).Md(4).Lg(3).Xl(2).Xxl(1));
grid.Add(new GridItem(second.Root).Xs(12).Sm(6).Md(4).Lg(3).Xl(2).Xxl(1));
page.Add(grid.Root);"),

        new Entry("hide", "visibility_off", "Hide",
            "Hides a node above or below one breakpoint. No JavaScript.",
            () => Hide.Below(Breakpoint.Medium, Dom.Paragraph("md-text-sm", "Hidden under 905px.")),
            @"page.Add(Hide.Below(Breakpoint.Medium, note));"),

        new Entry("icon-button", "touch_app", "Icon button",
            "A round button with an icon and a name for screen readers.",
            () => new IconButton("favorite", "Favorite", () => Ui.Notify("Added.")).Root,
            @"var like = new IconButton(
    ""favorite"", ""Favorite"", () => Ui.Notify(""Added.""));
page.Add(like.Root);"),

        new Entry("linear-progress", "insights", "Linear progress",
            "A bar that shows how much is done, or that work is running.",
            () => Progress(),
            @"var done = new LinearProgress(64);
page.Add(done.Root);

var waiting = new LinearProgress(0, indeterminate: true);
page.Add(waiting.Root);"),

        new Entry("masked-field", "phone", "Masked field",
            "A field that keeps text in one shape, such as a phone number.",
            () => new MaskedField("Phone", "(000) 000-0000").Root,
            @"var phone = new MaskedField(""Phone"", ""(000) 000-0000"");
page.Add(phone.Root);"),

        new Entry("material-form", "edit_note", "Form",
            "A form that groups fields and runs one submit handler.",
            () => Form(),
            @"var form = new MaterialForm()
    .Add(name.Root)
    .Add(new Button(""Send"").Submit().Root)
    .OnSubmit(() => Aot.Log(""sent""));
page.Add(form.Root);"),

        new Entry("material-list", "list", "List and List item",
            "Rows with a headline, a supporting line and an icon. A List holds List item rows; each row can be pressed.",
            () => List(),
            @"var list = new MaterialList();
list.Add(new ListItem(""Ada Lovelace"", ""Design"", ""person""));
list.Add(new ListItem(""Grace Hopper"", ""Data"", ""person""));
page.Add(list.Root);"),

        new Entry("menu", "menu", "Menu",
            "A list of actions under one trigger.",
            () => Menu(),
            @"var menu = new Menu(trigger.Root)
    .AddItem(""Rename"", ""edit"", () => Aot.Log(""rename""))
    .AddDivider()
    .AddItem(""Delete"", ""delete"", () => Aot.Log(""delete""));
page.Add(menu.Root);"),

        new Entry("motion", "auto_awesome", "Motion",
            "Fades a node in when it first appears.",
            () => Motion.FadeIn(new Button("Fades in", ButtonVariant.Tonal).Root),
            @"page.Add(Motion.FadeUp(card.Root, 40));"),

        new Entry("nav-menu", "menu", "Nav menu",
            "A vertical list of links, with optional groups that open and close.",
            () => NavMenuPreview(),
            @"var menu = new NavMenu(""Workspace"", ""menu"");
menu.Add(""home"", ""Overview"", ""overview"", true);
menu.Add(""widgets"", ""Components"", ""components"");
var settings = menu.AddGroup(""Settings"", ""settings"");
settings.Add(""person"", ""Profile"", ""profile"");
page.Add(menu.Root);"),

        new Entry("navigation-bar", "web", "Navigation bar",
            "The bottom bar of a phone layout, with three to five items.",
            () => NavigationBarPreview(),
            @"var bar = new NavigationBar();
bar.AddItem(""home"", ""Home"", ""overview"", true);
bar.AddItem(""search"", ""Search"", ""components"");
page.Add(bar.Root);"),

        new Entry("navigation-drawer", "menu", "Navigation drawer",
            "The side panel that holds the links of a site.",
            () => NavigationDrawerPreview(),
            @"var drawer = new NavigationDrawer();
drawer.AddSection(""Explore"");
drawer.AddItem(""home"", ""Overview"", ""overview"", true);
page.Add(drawer.Root);"),

        new Entry("navigation-rail", "view_sidebar", "Navigation rail",
            "A narrow strip of icons for medium widths.",
            () => NavigationRailPreview(),
            @"var rail = new NavigationRail();
rail.AddItem(""home"", ""Home"", ""overview"", true);
rail.AddItem(""search"", ""Search"", ""components"");
page.Add(rail.Root);"),

        new Entry("number-field", "functions", "Number field",
            "A field for one number, with a step and a limit.",
            () => new NumberField("Seats", 1, 20, 4).Root,
            @"var seats = new NumberField(""Seats"", 1, 20, 4);
seats.OnChange(value => Aot.Log(value));
page.Add(seats.Root);"),

        new Entry("otp-field", "verified", "One-time code field",
            "Boxes for a short code, one digit in each.",
            () => new OtpField().Root,
            @"var code = new OtpField();
code.OnComplete(text => Aot.Log(text));
page.Add(code.Root);"),

        new Entry("pagination", "more_vert", "Pagination",
            "Pages of a long list, with the current page marked.",
            () => new Pagination(5, 2, page => Ui.Notify("Page " + page)).Root,
            @"var pages = new Pagination(5, 2, page => Aot.Log(page));
page.Add(pages.Root);"),

        new Entry("paper", "article", "Paper",
            "A plain surface panel with padding for one group of content.",
            () => PaperPreview(),
            @"var paper = new Paper(PaperVariant.Outlined)
    .Add(Dom.Paragraph(""md-text"", ""Content""));
page.Add(paper.Root);"),

        new Entry("popover", "chat", "Popover",
            "A small panel that opens from one node.",
            () => new Popover(
                new Button("Show popover", ButtonVariant.Outlined).Root,
                Dom.Paragraph("md-text-sm", "The panel opens on a click and closes on Escape.")).Root,
            @"var pop = new Popover(trigger.Root, content);
page.Add(pop.Root);"),

        new Entry("progress-button", "sync", "Progress button",
            "A button that shows a spinner while its work runs.",
            () => new ProgressButton("Save", () => Ui.Notify("Saved.")).Root,
            @"var save = new ProgressButton(""Save"", () => Aot.Log(""work""));
page.Add(save.Root);"),

        new Entry("radio-group", "check_circle", "Radio group",
            "One choice out of a short list, with a normal example and an error example.",
            () => RadioGroupPreview(),
            @"var plan = new RadioGroup(
    ""plan"", new[] { ""Starter"", ""Team"", ""Enterprise"" }, ""Team"");
plan.Direction(StackDirection.Horizontal);
page.Add(plan.Root);

var invalid = new RadioGroup(
    ""plan-required"", new[] { ""Starter"", ""Team"", ""Enterprise"" }, ""Enterprise"");
invalid.Direction(StackDirection.Horizontal);
invalid.Error(""The Enterprise plan is not available."");
page.Add(invalid.Root);"),

        new Entry("range-slider", "tune", "Range slider",
            "Two handles for the low and the high end of a range, with a normal example and an error example.",
            () => RangeSliderPreview(),
            @"var price = new RangeSlider(""Price"", 0, 1000, 200, 800, null, "" kr"");
price.OnChange((low, high) => Aot.Log(low + ""-"" + high));
page.Add(price.Root);

var invalid = new RangeSlider(""Budget"", 0, 1000, 200, 800, null, "" kr"");
invalid.Error(""The range is too wide."");
page.Add(invalid.Root);"),

        new Entry("rating", "star", "Rating",
            "Five stars, with a hover preview, a normal example and an error example.",
            () => RatingPreview(),
            @"var stars = new Rating(3, 5, score => Aot.Log(score));
page.Add(stars.Root);

var invalid = new Rating(2, 5);
invalid.Error(""The rating could not be saved."");
page.Add(invalid.Root);"),

        new Entry("report-viewer", "article", "Report viewer",
            "An RDLC report drawn as pages in the page, with fields, aggregates, parameters, page headers and footers. No server and no report engine.",
            () => ReportPreview(),
            @"// wwwroot/Sales.rdlc, copied with the app in the csproj:
// <Content Include=""wwwroot\Sales.rdlc"" Link=""Sales.rdlc""
//          CopyToPublishDirectory=""PreserveNewest"" />

var viewer = new ReportViewer(string.Empty, ""Region"", ""Amount"")
    .Rows(new[] { ""North"", ""1200"" }, new[] { ""South"", ""800"" })
    .Parameter(""Title"", ""Quarterly sales"")
    .EmptyText(""Loading the report…"");
page.Add(viewer.Root);

var http = BrowserHttpHandler.CreateClient();
try
{
    viewer.SetDefinition(await http.GetStringAsync(""Sales.rdlc""));
}
catch (HttpRequestException)
{
    viewer.EmptyText(""Could not load Sales.rdlc."");
}"),

        new Entry("required-label", "label", "Required label",
            "A label with the star that marks a required control.",
            () => new RequiredLabel("Team size").Root,
            @"page.Add(new RequiredLabel(""Team size"").Root);"),

        new Entry("required-mark", "label", "Required mark",
            "The star on its own, with a word for screen readers.",
            () => new RequiredMark().Root,
            @"var label = Dom.Span(""md-required-label"", ""Delivery address"");
label.Add(new RequiredMark().Root);"),

        new Entry("responsive-nav", "menu_open", "Responsive nav",
            "A nav that folds into a menu button on a narrow page.",
            () => ResponsiveNavPreview(),
            @"var nav = new ResponsiveNav();
nav.AddItem(""home"", ""Overview"", ""overview"", true);
nav.AddItem(""search"", ""Components"", ""components"");
page.Add(nav.Root);"),

        new Entry("scroll-to-top", "arrow_upward", "Scroll to top",
            "A button that goes back to the top of the page.",
            () => ScrollToTopPreview(),
            @"page.Add(new ScrollToTop().Root);"),

        new Entry("search-bar", "search", "Search bar",
            "A field with a search icon and a round shape.",
            () => new SearchBar("Search components").Root,
            @"var search = new SearchBar(""Search components"");
search.OnInput(text => Aot.Log(text));
page.Add(search.Root);"),

        new Entry("section", "widgets", "Section",
            "A page part with an id, for a link or an anchor.",
            () => new Section("control-section-demo")
                .Add(Dom.Paragraph("md-text-sm", "A section holds the parts of one page."))
                .Root,
            @"var part = new Section(""forms"");
part.Add(form.Root);
root.Add(part.Root);"),

        new Entry("segmented", "dashboard", "Segmented button",
            "Two to five short choices in one row.",
            () => new Segmented(new[] { "Day", "Week", "Month" }, 1).Root,
            @"var view = new Segmented(
    new[] { ""Day"", ""Week"", ""Month"" }, 1,
    index => Aot.Log(index));
page.Add(view.Root);"),

        new Entry("select-field", "expand_more", "Select field",
            "A list of options with one choice, or several choices shown as chips.",
            () => SelectFieldPreview(),
            @"var plan = new SelectField(
    ""Plan"", new[] { ""Free"", ""Team"", ""Company"" }, ""Team"");
plan.OnChange(value => Aot.Log(value));
page.Add(plan.Root);

var envs = new SelectField(""Environments"", new[] { ""Development"", ""Staging"", ""Production"" })
    .Multi()
    .SetValues(new[] { ""Development"" })
    .OnSelectionChanged(values => Aot.Log(string.Join("", "", values)));
page.Add(envs.Root);"),

        new Entry("show", "visibility", "Show",
            "Shows a node above or below one breakpoint. No JavaScript.",
            () => Dom.Div("md-stack").Add(Show.Above(Breakpoint.Medium, Dom.Paragraph("md-text-sm", "Shown from 905px."))),
            @"page.Add(Show.Above(Breakpoint.Medium, note));"),

        new Entry("side-sheet", "view_sidebar", "Side sheet",
            "A panel that slides in from one side.",
            () => Sheet(),
            @"var sheet = new SideSheet(
    ""Filters"", body,
    new DialogAction(""Cancel""),
    new DialogAction(""Apply"", () => Ui.Notify(""Filters applied.""), primary: true))
    .Side(SheetSide.Start);
page.Add(sheet.Root);
sheet.Open();"),

        new Entry("skeleton", "hourglass_empty", "Skeleton",
            "A placeholder that shimmers while content loads.",
            () => SkeletonPreview(),
            @"page.Add(new Skeleton(SkeletonShape.Text, ""80%"").Root);
page.Add(new Skeleton(SkeletonShape.Circle).Root);"),

        new Entry("slider", "tune", "Slider",
            "A number in a range, with a readout, a normal example and an error example.",
            () => SliderPreview(),
            @"var radius = new Slider(""Corner radius"", 0, 28, 16, null, ""px"");
page.Add(radius.Root);

var invalid = new Slider(""Corner radius"", 0, 28, 28, null, ""px"");
invalid.Error(""The radius must be below 28 px."");
page.Add(invalid.Root);"),

        new Entry("snackbar", "campaign", "Snackbar",
            "A short message at the bottom of the page, with one action.",
            () => new Snackbar("Saved to your library.", "Dismiss", () => Ui.Notify("Dismissed.")).Root,
            @"var bar = new Snackbar(
    ""Saved to your library."", ""Dismiss"", () => Aot.Log(""dismissed""));
bar.Show();
page.Add(bar.Root);"),

        new Entry("spacer", "space_dashboard", "Spacer",
            "A gap that fills the free space in a row or a stack.",
            () => SpacerPreview(),
            @"var row = new Stack(StackDirection.Horizontal);
row.Add(first.Root);
row.Add(Spacer.Create());
row.Add(last.Root);
page.Add(row.Root);"),

        new Entry("speed-dial", "add", "Speed dial",
            "A FAB that opens a short list of actions.",
            () => new SpeedDial().Root,
            @"var dial = new SpeedDial();
dial.Add(""add"", ""New file"", () => Aot.Log(""new""));
page.Add(dial.Root);"),

        new Entry("split-button", "rocket_launch", "Split button",
            "A main action and a menu of more actions.",
            () => new SplitButton("Deploy", null, "rocket_launch").Root,
            @"var deploy = new SplitButton(""Deploy"", null, ""rocket_launch"");
page.Add(deploy.Root);"),

        new Entry("split-pane", "view_sidebar", "Split pane",
            "Two panes side by side that stack on a narrow page.",
            () => new SplitPane(
                new Card(CardVariant.Filled).Title("Start").Root,
                new Card(CardVariant.Outlined).Title("End").Root,
                0.4).Root,
            @"var split = new SplitPane(start.Root, end.Root, 0.4);
page.Add(split.Root);"),

        new Entry("stack", "layers", "Stack",
            "A group with one gap between its children.",
            () => Stack(),
            @"var stack = new Stack(StackDirection.Horizontal, ""10px"").Wrap();
stack.Add(save.Root);
stack.Add(cancel.Root);
page.Add(stack.Root);"),

        new Entry("stat", "trending_up", "Stat",
            "A big number with a label and a trend.",
            () => new Stat("Downloads", "12,404", "+8% this week", StatTone.Positive).Root,
            @"var stat = new Stat(
    ""Downloads"", ""12,404"", ""+8% this week"", StatTone.Positive);
page.Add(stat.Root);"),

        new Entry("stepper", "checklist", "Stepper",
            "The steps of one job, with the current step marked.",
            () => new Stepper(new[] { "Package", "Details", "Finish" }, 1).Root,
            @"var steps = new Stepper(
    new[] { ""Package"", ""Details"", ""Finish"" }, 1);
page.Add(steps.Root);"),

        new Entry("switch", "bolt", "Switch",
            "One setting that is on or off, with a normal example and an error example.",
            () => SwitchPreview(),
            @"var density = new Switch(
    ""Compact density"", false,
    on => Aot.Log(on ? ""on"" : ""off""));
page.Add(density.Root);

var alerts = new Switch(""Email alerts"", true);
alerts.Error(""This address cannot receive alerts."");
page.Add(alerts.Root);"),

        new Entry("table", "table_chart", "Table and Row details",
            "A table with a header row, rows of text or nodes, and a detail row under one row. At xs width each row stacks its cells one below the other; wider widths show a normal table.",
            () => RowDetailsPreview(),
            @"var table = new Table(""Package"", ""Owner"");
var row = table.AddRow(""materialwasm"", ""Ada"");
table.RowDetails(row,
    new DescriptionList().Add(""Licence"", ""MIT"").Root,
    expanded: true);
page.Add(table.Root);"),

        new Entry("table-of-contents", "list", "Table of contents",
            "A short list of the parts of one page.",
            () => new TableOfContents().Add("Buttons", "control-button").Add("Cards", "control-card").Root,
            @"var contents = new TableOfContents()
    .Add(""Buttons"", ""control-button"")
    .Add(""Cards"", ""control-card"");
page.Add(contents.Root);"),

        new Entry("tabs", "tab", "Tabs",
            "A tab bar with a slider and its panel view, with icons, badges and optional disabled tabs.",
            () => TabStrip(),
            @"var tabs = new Tabs(
    new[] { ""Overview"", ""Details"" },
    new DomNode[] { overview, details },
    icons: new string?[] { ""home"", ""info"" },
    badges: new string?[] { null, ""3"" })
    .Border();
page.Add(tabs.Root);"),

        new Entry("tag-input", "label", "Tag input",
            "A field that collects words as tags.",
            () => new TagInput("Add a skill").Root,
            @"var skills = new TagInput(""Add a skill"");
skills.OnChange(values => Aot.Log(values.Length + "" tags""));
page.Add(skills.Root);"),

        new Entry("text-area", "description", "Text area",
            "Several lines of text, with a size in rows.",
            () => new TextArea("Message", 3).Root,
            @"var message = new TextArea(""Message"", 3);
page.Add(message.Root);"),

        new Entry("text-field", "edit", "Text field",
            "One line of text, with a label, a helper line and a leading icon.",
            () => new TextField("Work email", TextFieldType.Email, FieldVariant.Outlined, "We reply within a day", "mail").Root,
            @"var email = new TextField(
    ""Work email"", TextFieldType.Email, FieldVariant.Outlined,
    ""We reply within a day"", ""mail"");
email.OnInput(text => Aot.Log(text));
page.Add(email.Root);"),

        new Entry("theme-toggle", "dark_mode", "Theme toggle",
            "A button that turns the light scheme into the dark one.",
            () => new ThemeToggle().Button.Root,
            @"var toggle = new ThemeToggle();
page.Add(toggle.Button.Root);"),

        new Entry("time-picker", "schedule", "Time picker",
            "A clock dial for an hour and a minute.",
            () => new TimePicker(10, 30, time => Ui.Notify("Time " + time.ToString(@"hh\:mm"))).Root,
            @"var time = new TimePicker(10, 30, value => Aot.Log(value));
page.Add(time.Root);"),

        new Entry("timeline", "insights", "Timeline",
            "Events in order, with a dot for each one.",
            () => Timeline(),
            @"var line = new Timeline()
    .Add(""Build started"", ""09:12"", null, ""build"", true)
    .Add(""Tests passed"", ""09:14"");
page.Add(line.Root);"),

        new Entry("toast-queue", "notifications", "Toast queue",
            "Short messages that stack at the bottom and leave by themselves.",
            () => Toasts(),
            @"var toasts = new ToastQueue(2, 3500);
toasts.Show(""Saved."");"),

        new Entry("tooltip", "info", "Tooltip",
            "A short note on hover and on keyboard focus.",
            () => new Tooltip(new Button("Hover me", ButtonVariant.Outlined).Root, "A tip on hover and on focus.").Root,
            @"var tip = new Tooltip(trigger.Root, ""A tip on hover and on focus."");
page.Add(tip.Root);"),

        new Entry("top-app-bar", "web", "Top app bar",
            "The title bar at the top of a page, with actions on the right.",
            () => new TopAppBar("Console").Root,
            @"var bar = new TopAppBar(""Console"");
bar.AddAction(new IconButton(""settings"", ""Settings"").Root);
page.Add(bar.Root);"),

        new Entry("tree-view", "account_tree", "Tree view and Tree item",
            "A tree of nodes that open and close. A Tree view holds Tree item nodes; each node can have children.",
            () => Tree(),
            @"var tree = new TreeView();
var folder = new TreeItem(""Components"", ""folder"", true);
folder.Add(""Button"", ""tab"");
tree.Add(folder);
page.Add(tree.Root);"),

        new Entry("typography", "edit_note", "Typography",
            "Text in one Material type style, for headings and body copy.",
            () => TypographyPreview(),
            @"page.Add(new Typography(""A title for a group"", TextStyle.TitleLarge).Root);
page.Add(new Typography(""Body text for the copy under it."").Root);"),

        new Entry("validation-provider", "rule", "Validation provider",
            "Rules for the fields of one form, shown on submit.",
            () => Rules(),
            @"var rules = new ValidationProvider(form)
    .Required(name, ""Enter your name."");
form.OnSubmit(() => rules.Validate());"),

        new Entry("virtual-list", "list", "Virtual list",
            "A long list that draws only the rows in view.",
            () => new VirtualList(200, "220px").Root,
            @"var list = new VirtualList(1000, ""360px"");
list.Add(0, row.Root);
page.Add(list.Root);"),

        new Entry("wizard", "stepping", "Wizard",
            "Pages of one job, one at a time, with Back and Next.",
            () => Wizard(),
            @"var wizard = new Wizard(new[] { ""Package"", ""Details"" })
    .Add(pageOne)
    .Add(pageTwo);
page.Add(wizard.Root);"),

        new Entry("async-job", "sync", "Async job",
            "A button starts a job with a timer, shows busy, then shows the result.",
            () => AsyncJob(),
            @"var note = Dom.Paragraph(""md-text"", ""Nothing started yet."");
var start = new Button(""Start the job"", ButtonVariant.Filled, () =>
{
    note.SetText(""Working..."");
    Dom.After(1200, () => note.SetText(""The job finished.""));
});
page.Add(start.Root);
page.Add(note);"),
    };

    // ---- Small previews that need more than one call ----------------------

    private static DomNode AsyncJob()
    {
        var box = Dom.Div("md-stack");
        var note = Dom.Paragraph("md-text-sm", "Nothing started yet.");
        box.Add(new Button("Start the job", ButtonVariant.Filled, () =>
        {
            note.SetText("Working...");
            Dom.After(1200, () => note.SetText("The job finished after 1.2 s."));
        }).Root);
        box.Add(note);
        return box;
    }

    private static DomNode TabStrip()
    {
        var first = Dom.Paragraph("md-text-sm", "The first panel.");
        var second = Dom.Paragraph("md-text-sm", "The second panel.");
        return new Tabs(new[] { "Overview", "Details" }, new DomNode[] { first, second },
                         icons: new string?[] { "home", "info" },
                         badges: new string?[] { null, "3" })
            .Border()
            .Root;
    }

    private static DomNode List()
    {
        var list = new MaterialList();
        list.Add(new ListItem("Ada Lovelace", "Design", "person"));
        list.Add(new ListItem("Grace Hopper", "Data", "person"));
        return list.Root;
    }

    private static DomNode GridSpecimen()
    {
        var grid = new Grid(3);
        grid.Add(new GridItem(new Card(CardVariant.Filled).Title("First cell").Root).Xs(12).Sm(6).Md(4).Lg(3).Xl(2).Xxl(1));
        grid.Add(new GridItem(new Card(CardVariant.Outlined).Title("Second cell").Root).Xs(12).Sm(6).Md(4).Lg(3).Xl(2).Xxl(1));
        return grid.Root;
    }

    private static DomNode Cluster()
    {
        var cluster = new Cluster("8px");
        cluster.Add(new Chip("Design", icon: "palette", filter: true).Root);
        cluster.Add(new Chip("Forms", icon: "edit_note", filter: true).Root);
        cluster.Add(new Button("Save", ButtonVariant.Text).Root);
        return cluster.Root;
    }

    private static DomNode RowDetailsPreview()
    {
        var table = new Table("Package", "Owner");
        var row = table.AddRow("materialwasm", "Ada");
        table.RowDetails(row, new DescriptionList().Add("Licence", "MIT").Root, expanded: true);
        return table.Root;
    }

    private static DomNode Columns()
    {
        var columns = new Columns(2, "12px");
        columns.Add(new Card(CardVariant.Filled).Title("One").Root);
        columns.Add(new Card(CardVariant.Outlined).Title("Two").Root);
        return columns.Root;
    }

    private static DomNode Stack()
    {
        var stack = new Stack(StackDirection.Horizontal, "10px").Wrap();
        stack.Add(new Button("Save", ButtonVariant.Filled).Root);
        stack.Add(new Button("Cancel", ButtonVariant.Text).Root);
        stack.Add(new Chip("Draft", null, true, true).Root);
        return stack.Root;
    }

    private static DomNode TypographyPreview()
    {
        var stack = new Stack(StackDirection.Vertical, "6px");
        stack.Add(new Typography("A title for a group", TextStyle.TitleLarge).Root);
        stack.Add(new Typography("Body text for the copy under it.").Root);
        stack.Add(new Typography("Section label", TextStyle.Label).Root);
        stack.Add(new Typography("A small note below.", TextStyle.Small).Root);
        return stack.Root;
    }

    private static DomNode PaperPreview()
    {
        var stack = new Stack(StackDirection.Vertical, "10px");
        stack.Add(new Paper(PaperVariant.Elevated).Add(Dom.Paragraph("md-text", "A raised panel for one group of content.")).Root);
        stack.Add(new Paper(PaperVariant.Outlined).Add(Dom.Paragraph("md-text", "An outlined panel.")).Root);
        return stack.Root;
    }

    private static DomNode SpacerPreview()
    {
        var row = new Stack(StackDirection.Horizontal, "10px");
        row.Add(new Button("Back", ButtonVariant.Text).Root);
        row.Add(Spacer.Create());
        row.Add(new Button("Save", ButtonVariant.Filled).Root);
        return row.Root;
    }

    private static DomNode CollapsePreview()
    {
        var panel = new Collapse(Dom.Paragraph("md-text", "The extra details show when the panel is open."));
        var state = Dom.Paragraph("md-text-sm md-muted", "Open: false");
        var toggle = new Button("Toggle details", ButtonVariant.Outlined, () =>
        {
            panel.Toggle();
            state.SetText("Open: " + (panel.IsOpen ? "true" : "false"));
        });

        var stack = new Stack(StackDirection.Vertical, "10px");
        stack.Add(toggle.Root);
        stack.Add(panel.Root);
        stack.Add(state);
        return stack.Root;
    }

    private static DomNode ScrollToTopPreview()
    {
        var holder = Dom.Div("md-scroll-top-demo");
        holder.Add(new ScrollToTop().Root);
        return holder;
    }

    private static DomNode ButtonGroupPreview()
    {
        var group = new ButtonGroup(ButtonVariant.Outlined);
        group.Add("Save", () => Ui.Notify("Saved."));
        group.Add("Preview", () => Ui.Notify("Preview opened."));
        group.Add("Publish", () => Ui.Notify("Published."));
        return group.Root;
    }

    private static DomNode ErrorExamples(DomNode normal, DomNode invalid)
    {
        var stack = new Stack(StackDirection.Vertical, "20px");
        stack.Add(normal);
        stack.Add(invalid);
        return stack.Root;
    }

    private static DomNode ColorFieldPreview() => ErrorExamples(
        new ColorField("Accent", "#6750a4", value => Ui.Notify("Accent: " + value)).Root,
        new ColorField("Required accent", "#6750a4").Error("Pick an accent colour.").Root);

    private static DomNode RadioGroupPreview() => ErrorExamples(
        new RadioGroup("plan", new[] { "Starter", "Team", "Enterprise" }, "Team")
            .Direction(StackDirection.Horizontal).Root,
        new RadioGroup("plan-required", new[] { "Starter", "Team", "Enterprise" }, "Enterprise")
            .Direction(StackDirection.Horizontal)
            .Error("The Enterprise plan is not available.").Root);

    private static DomNode RangeSliderPreview() => ErrorExamples(
        new RangeSlider("Price", 0, 1000, 200, 800, (low, high) => Ui.Notify(low + " to " + high), " kr").Root,
        new RangeSlider("Budget", 0, 1000, 200, 800, null, " kr")
            .Error("The range is too wide.").Root);

    private static DomNode RatingPreview() => ErrorExamples(
        new Rating(3, 5, score => Ui.Notify("Rated " + score)).Root,
        new Rating(2, 5).Error("The rating could not be saved.").Root);

    private static DomNode SliderPreview() => ErrorExamples(
        new Slider("Corner radius", 0, 28, 16, null, "px").Root,
        new Slider("Corner radius", 0, 28, 28, null, "px")
            .Error("The radius must be below 28 px.").Root);

    private static DomNode SwitchPreview() => ErrorExamples(
        new Switch("Compact density", false, on => Ui.Notify("Density " + (on ? "on" : "off"))).Root,
        new Switch("Email alerts", true).Error("This address cannot receive alerts.").Root);

    private static DomNode DateRangePickerPreview()
    {
        var range = new DateRangePicker("From", "To", span => Ui.Notify(span.Days + " days."))
            .Span(new DateTime(2026, 12, 1), new DateTime(2026, 12, 12))
            .Supporting("Two dates, in order.");
        var invalid = new DateRangePicker("From", "To")
            .Span(new DateTime(2026, 12, 12), new DateTime(2026, 12, 1))
            .Error("The last date comes before the first.");
        return ErrorExamples(range.Root, invalid.Root);
    }

    private static DomNode AutocompletePreview()
    {
        var stack = new Stack(StackDirection.Vertical, "16px");
        var people = new[] { "Ada", "Grace", "Linus", "Margaret" };
        stack.Add(new Autocomplete("Find a component", new[] { "Button", "Card", "Dialog" }).Root);
        stack.Add(new Autocomplete("Reviewers", people)
            .Multi(2)
            .SetValues(new[] { "Ada" })
            .Root);
        stack.Add(new Autocomplete("Disabled reviewers", people)
            .Multi(2)
            .SetValues(new[] { "Ada" })
            .Disabled()
            .Root);
        return stack.Root;
    }

    private static DomNode SelectFieldPreview()
    {
        var stack = new Stack(StackDirection.Vertical, "16px");
        stack.Add(new SelectField("Plan", new[] { "Free", "Team", "Company" }, "Team").Root);
        stack.Add(new SelectField("Environments", new[] { "Development", "Staging", "Production" })
            .Multi()
            .SetValues(new[] { "Development" })
            .Root);
        stack.Add(new SelectField("Required environments", new[] { "Development", "Staging", "Production" })
            .Multi()
            .Required()
            .Error("Choose at least one environment.")
            .Root);
        stack.Add(new SelectField("Disabled environments", new[] { "Development", "Staging", "Production" })
            .Multi()
            .SetValues(new[] { "Development" })
            .Disabled()
            .Root);
        return stack.Root;
    }

    private static DomNode FieldPreview()
    {
        var stack = new Stack(StackDirection.Vertical, "10px");
        stack.Add(new Field("Notifications", new Switch("Email alerts", true).Root, "You can change this later.").Root);
        stack.Add(new Field("Two-step login", new Switch("Use an authenticator app").Root, null, "Turn on email alerts first.").Root);
        return stack.Root;
    }

    private static DomNode FieldsetPreview()
    {
        return new Fieldset("Notifications")
            .Add(new Switch("Email alerts", true).Root)
            .Add(new Switch("Product news").Root)
            .Root;
    }

    private static DomNode ContainerPreview()
    {
        var container = Container.Create();
        container.Add(new Card(CardVariant.Outlined).Title("Inside a container").Root);
        return container;
    }

    private static DomNode Progress()
    {
        var stack = new Stack(StackDirection.Vertical, "10px");
        stack.Add(new LinearProgress(64).Root);
        stack.Add(new LinearProgress(0, indeterminate: true).Root);
        return stack.Root;
    }

    private static DomNode SchedulerPreview()
    {
        var today = DateTime.Today;
        var scheduler = new CalendarScheduler(today)
            .SetEvents(new[]
            {
                new ScheduleEvent("Design review", today,
                    new TimeSpan(10, 0, 0), new TimeSpan(11, 0, 0), "Review the release checklist."),
                new ScheduleEvent("Release build", today,
                    new TimeSpan(14, 0, 0), new TimeSpan(15, 30, 0)),
                new ScheduleEvent("Team lunch", today.AddDays(7),
                    new TimeSpan(12, 0, 0), new TimeSpan(13, 0, 0)),
            })
            .OnAdd(item => Ui.Notify("Added " + item.Title + "."))
            .OnEdit(item => Ui.Notify("Saved " + item.Title + "."))
            .OnDelete(item => Ui.Notify("Deleted " + item.Title + "."));
        return scheduler.Root;
    }

    private static DomNode SkeletonPreview()
    {
        var stack = new Stack(StackDirection.Vertical, "10px");
        stack.Add(new Skeleton(SkeletonShape.Text, "80%").Root);
        stack.Add(new Skeleton(SkeletonShape.Circle).Root);
        return stack.Root;
    }

    private static DomNode Details()
    {
        var list = new DescriptionList()
            .Add("Owner", "Ada Lovelace")
            .Add("Plan", "Team");
        return list.Root;
    }

    private static DomNode Chips()
    {
        var set = new ChipSet();
        set.Add(new Chip("Design", icon: "palette", filter: true));
        set.Add(new Chip("Code", icon: "code", filter: true));
        return set.Root;
    }

    private static DomNode KeyedList()
    {
        var all = new[] { "Kotlin", "Swift", "Rust", "Go" };
        var items = new Signal<string[]>(all);
        var box = Dom.Div();

        var list = new MaterialList();
        box.Add(list.Root);
        _ = new ForEach<string>(list.Root, items, name => name, name => new ListItem(name).Root);

        var actions = Dom.Div("md-row");
        actions.Add(new Button("Filter", ButtonVariant.Text, () => items.Set(new[] { "Kotlin", "Rust" })).Root);
        actions.Add(new Button("Reverse", ButtonVariant.Text, () => items.Set(Reversed(items.Value))).Root);
        box.Add(actions);

        return box;
    }

    private static string[] Reversed(string[] items)
    {
        var copy = new string[items.Length];
        for (var i = 0; i < items.Length; i++) copy[i] = items[items.Length - 1 - i];
        return copy;
    }

    private static DomNode Grid2()
    {
        return new DataGrid(5, "Package", "Owner")
            .AddRow("materialwasm", "Ada")
            .AddRow("mataot", "Grace")
            .Root;
    }

    private static DomNode Timeline()
    {
        return new Timeline()
            .Add("Build started", "09:12", null, "build", true)
            .Add("Tests passed", "09:14")
            .Root;
    }

    private static DomNode Tree()
    {
        var tree = new TreeView();
        var folder = new TreeItem("Components", "folder", true);
        folder.Add("Button", "tab");
        folder.Add("Card", "space_dashboard");
        tree.Add(folder);
        return tree.Root;
    }

    private static DomNode Carousel()
    {
        var slides = new DomNode[]
        {
            new Card(CardVariant.Filled).Title("Slide one").Root,
            new Card(CardVariant.Outlined).Title("Slide two").Root,
        };
        return new Carousel(slides).Root;
    }

    private static DomNode Wizard()
    {
        var wizard = new Wizard(new[] { "Package", "Details" }, () => Ui.Notify("Wizard done."));
        wizard.Add(Dom.Paragraph("md-text-sm", "The first page of the wizard."));
        wizard.Add(Dom.Paragraph("md-text-sm", "The second page of the wizard."));
        return wizard.Root;
    }

    private static DomNode NavigationRailPreview()
    {
        var rail = new NavigationRail();
        rail.AddItem("home", "Home", "overview", true);
        rail.AddItem("search", "Search", "components");
        rail.AddItem("palette", "Theme", "theming");
        return rail.Root;
    }

    private static DomNode NavigationBarPreview()
    {
        var bar = new NavigationBar();
        bar.AddItem("home", "Home", "overview", true);
        bar.AddItem("search", "Search", "components");
        bar.AddItem("palette", "Theme", "theming");
        return bar.Root;
    }

    private static DomNode NavigationDrawerPreview()
    {
        // A real drawer is fixed and puts a scrim on the page. Here it sits in
        // the card, so the scrim leaves and the position is static.
        var drawer = new NavigationDrawer().RemoveScrim();
        drawer.Root.Style("position", "static")
            .Style("width", "240px")
            .Style("height", "260px")
            .Style("border", "1px solid var(--md-outline-variant)")
            .Style("border-radius", "var(--md-shape-md)");
        drawer.AddSection("Explore");
        drawer.AddItem("home", "Overview", "overview", true);
        drawer.AddItem("widgets", "Components", "components");
        return drawer.Root;
    }

    private static DomNode NavMenuPreview()
    {
        var menu = new NavMenu("Workspace", "menu");
        menu.Add("home", "Overview", "overview", true);
        menu.Add("widgets", "Components", "components");
        var settings = menu.AddGroup("Settings", "settings");
        settings.Add("person", "Profile", "profile");
        settings.Add("notifications", "Alerts", "alerts");

        var holder = Dom.Div();
        holder.Style("width", "240px");
        holder.Add(menu.Root);
        return holder;
    }

    private static DomNode ResponsiveNavPreview()
    {
        var nav = new ResponsiveNav();
        nav.AddItem("home", "Overview", "overview", true);
        nav.AddItem("search", "Components", "components");
        return nav.Root;
    }

    private static DomNode Menu()
    {
        var trigger = Dom.Create("button", "md-button md-button--outlined");
        trigger.SetAttr("type", "button");
        trigger.Add(Dom.Span("md-button__label", "Open menu"));

        var menu = new Menu(trigger);
        menu.AddItem("Rename", "edit", () => Ui.Notify("Renamed."));
        menu.AddDivider();
        menu.AddItem("Delete", "delete", () => Ui.Notify("Deleted."));
        return menu.Root;
    }

    private static DomNode ContextMenuPreview()
    {
        var target = Dom.Create("button", "md-button md-button--outlined");
        target.SetAttr("type", "button");
        target.Add(Dom.Span("md-button__label", "Right-click me"));

        var menu = new ContextMenu(target);
        menu.AddItem("Rename", "edit", () => Ui.Notify("Renamed."));
        menu.AddItem("Delete", "delete", () => Ui.Notify("Deleted."));

        // The menu itself lives on the body, so the card holds the target.
        var holder = Dom.Div("md-stack");
        holder.Add(target);
        holder.Add(Dom.Span("md-text-xs md-muted", "Right-click the button."));
        return holder;
    }

    private static DomNode ReportPreview()
    {
        var stack = Dom.Div("md-stack");
        stack.Add(Dom.Paragraph("md-text", "The demo loads Sales.rdlc from wwwroot with HttpClient and gives the text to SetDefinition. Columns are the field names, Rows are the data rows and Parameters are the parameter values. A PageHeader and PageFooter in the report XML draw on each page. Globals!PageNumber and Globals!TotalPages give the page number and the page count. PrintOnFirstPage and PrintOnLastPage hide a header or footer on the first or last page."));
        var viewer = new ReportViewer(string.Empty, "Region", "Amount")
            .Rows(new[] { "North", "1200" }, new[] { "South", "800" }, new[] { "East", "1450" })
            .Parameter("Title", "Quarterly sales")
            .EmptyText("Loading the report…");
        stack.Add(viewer.Root);
        _ = LoadReport(viewer);
        return stack;
    }

    private static readonly HttpClient Http = BrowserHttpHandler.CreateClient();

    private static async Task LoadReport(ReportViewer viewer)
    {
        try
        {
            var body = await Http.GetStringAsync("Sales.rdlc");
            if (body.Length > 0) viewer.SetDefinition(body);
            else viewer.EmptyText("Could not load Sales.rdlc.");
        }
        catch (HttpRequestException)
        {
            viewer.EmptyText("Could not load Sales.rdlc.");
        }
    }

    private static DomNode DialogPreview()
    {
        var dialog = new Dialog(
            "Ready to publish?",
            Dom.Paragraph(string.Empty, "The page builds to one wasm module."),
            new DialogAction("Cancel"),
            new DialogAction("Publish", () => Ui.Notify("Build queued."), primary: true));

        var body = Dom.Div("md-stack");
        for (var i = 1; i <= 28; i++)
        {
            body.Add(Dom.Paragraph("md-text", "Clause " + Numbers.Digits(i) + ": This dialog keeps its title and actions in view while the text scrolls."));
        }
        var fixedDialog = new Dialog(
            "Fixed header and footer",
            body,
            new DialogAction("Close", null, true))
            .FixedHeader()
            .FixedFooter();

        var holder = Dom.Div("md-stack");
        holder.Add(new Button("Open dialog", ButtonVariant.Tonal, dialog.Open).Root);
        holder.Add(new Button("Open fixed dialog", ButtonVariant.Outlined, fixedDialog.Open).Root);
        holder.Add(new Button("Open service dialog", ButtonVariant.Outlined, () =>
        {
            _ = DialogHost.Show("Ready to publish?", "This dialog comes from DialogHost.Show.", new[]
            {
                new DialogHost.Action("Cancel"),
                new DialogHost.Action("Publish", async () =>
                {
                    await Task.Delay(300);
                    Ui.Notify("Build queued.");
                }, primary: true),
            });
        }).Root);
        holder.Add(new Button("Open held service dialog", ButtonVariant.Outlined, () =>
        {
            _ = DialogHost.Show("Held service dialog", "Escape and outside clicks keep this dialog open.", "Dismiss",
                fixedHeader: true, fixedFooter: true, size: ControlSize.Large,
                closeOnEscape: false, closeOnOutsideClick: false);
        }).Root);
        holder.Add(dialog.Root);
        holder.Add(fixedDialog.Root);
        return holder;
    }

    private static DomNode ConfirmPreview()
    {
        var holder = Dom.Div("md-stack");
        holder.Add(new Button("Delete a file", ButtonVariant.Outlined, () =>
            Confirm.Ask(
                "Delete this file?",
                "The file leaves the server for good.",
                () => Ui.Notify("Deleted."))).Root);
        return holder;
    }

    private static DomNode BottomSheetPreview()
    {
        var sheet = new BottomSheet(
            "Share this build",
            Dom.Paragraph(string.Empty, "The sheet rises from the bottom edge."),
            new DialogAction("Cancel"),
            new DialogAction("Share", () => Ui.Notify("Shared."), primary: true));

        var holder = Dom.Div("md-stack");
        holder.Add(new Button("Open bottom sheet", ButtonVariant.Outlined, sheet.Open).Root);
        return holder;
    }

    private static DomNode Sheet()
    {
        var sheet = new SideSheet(
            "Filters",
            Dom.Paragraph(string.Empty, "The panel slides in from the side."),
            new DialogAction("Cancel"),
            new DialogAction("Apply", () => Ui.Notify("Filters applied."), primary: true))
            .Side(SheetSide.Start);

        var holder = Dom.Div("md-stack");
        holder.Add(new Button("Open side sheet", ButtonVariant.Outlined, sheet.Open).Root);
        return holder;
    }

    private static DomNode Palette()
    {
        var palette = new CommandPalette()
            .Add("Open settings", "settings", () => Ui.Notify("Settings."))
            .Add("New project", "add", () => Ui.Notify("New project."));

        var holder = Dom.Div("md-stack");
        holder.Add(new Button("Open the palette", ButtonVariant.Tonal, () => palette.Open()).Root);
        return holder;
    }

    private static DomNode Toasts()
    {
        var toasts = new ToastQueue(2, 3500);
        var holder = Dom.Div("md-stack");
        holder.Add(new Button("Show a toast", ButtonVariant.Outlined, () => toasts.Show("Saved.")).Root);
        return holder;
    }

    private static DomNode Errors()
    {
        var skills = new TagInput("Add a skill");
        var errors = new ErrorProvider();

        var group = Dom.Div("md-field-group");
        group.Add(new RequiredLabel("Skills").Root);
        group.Add(skills.Root);
        group.Add(errors.Root);
        group.Add(new Button("Check skills", ButtonVariant.Text, () =>
            errors.SetError(skills.Root, skills.Values.Length == 0 ? "Add at least one skill." : null)).Root);
        return group;
    }

    private static DomNode Form()
    {
        var form = new MaterialForm().NoValidate();
        var name = new TextField("Your name").Required();
        form.Add(name.Root);
        form.Add(new Button("Send", ButtonVariant.Filled).Submit().Root);
        form.OnSubmit(() => Ui.Notify("Sent for " + name.Value + "."));
        return form.Root;
    }

    private static DomNode Rules()
    {
        var form = new MaterialForm().NoValidate();
        var name = new TextField("Your name").Required();
        var rules = new ValidationProvider(form);
        rules.Required(name, "Enter your name.");

        form.Add(name.Root);
        form.Add(new Button("Check the field", ButtonVariant.Filled).Submit().Root);
        form.OnSubmit(() =>
        {
            if (rules.Validate()) Ui.Notify("The field is fine.");
        });
        return form.Root;
    }

    private sealed class Profile
    {
        public string Name = "Ada Lovelace";
        public double Seats = 3;
    }

    private static DomNode Model()
    {
        var name = new TextField("Your name").Required();
        var seats = new NumberField("Seats", 1, 50, 3);
        var summary = Dom.Div("md-text-sm");
        var errors = new ErrorProvider();
        var form = new MaterialForm().NoValidate();

        var model = new FormModel<Profile>(new Profile())
            .ErrorsOn(errors)
            .Bind(name, m => m.Name, (m, value) => m.Name = value)
            .Bind(seats, m => m.Seats, (m, value) => m.Seats = value)
            .Annotations(m => m.Name, name.Input,
                new RequiredAttribute { ErrorMessage = "Enter your name." },
                new MinLengthAttribute(2) { ErrorMessage = "Use two letters or more." })
            .Annotations(m => m.Seats, seats.Input,
                new RangeAttribute(1, 50) { ErrorMessage = "Seats must be 1 to 50." })
            .OnChange(m => summary.SetText("Model name: " + m.Name + ", seats: " + (int)m.Seats));

        summary.SetText("Model name: " + model.Value.Name + ", seats: " + (int)model.Value.Seats);

        form.Add(name.Root);
        form.Add(seats.Root);
        form.Add(summary);
        form.Add(errors.Root);
        form.Add(new Button("Check the model", ButtonVariant.Filled).Submit().Root);
        form.OnSubmit(() =>
        {
            if (model.Validate()) Ui.Notify("The model is fine.");
        });
        return form.Root;
    }
}
