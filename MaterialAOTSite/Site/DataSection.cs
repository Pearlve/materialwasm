using System.Collections.Generic;
using MaterialWasm;

namespace MaterialSite;

internal static class DataSection
{
    public static DomNode Create()
    {
        var section = new Section("data", "md-doc-page");
        var container = Container.Create();
        container.Add(Ui.SectionHead(
            "Data display",
            "Tables that fit in the system.",
            "A scrollable Material table with pill statuses, a working pagination control, and the lists and cards that hold the rest of your content."));

        var grid = Dom.Div("md-form-grid");
        grid.Add(Inventory());
        grid.Add(AtAGlance());
        container.Add(grid);
        container.Add(SortableTable());
        container.Add(GridViews());
        container.Add(PinnedGrid());
        container.Add(GroupedGrid());
        container.Add(TreeTableView());
        container.Add(VirtualTableView());
        container.Add(RowDetailsGrid());
        container.Add(Charts());
        section.Add(container);
        return section.Root;
    }

    private static DomNode GridViews()
    {
        var card = new Card(CardVariant.Outlined);
        card.Title("Saved views and resized columns");
        card.Subtitle("Save the filter, row count and page · drag a column edge");

        var grid = new DataGrid(3, "Name", "Region", "Status")
            .ResizableColumns()
            .ColumnWidth(0, 160);
        grid.AddRow("api-1", "eu-west-1", "Healthy");
        grid.AddRow("api-2", "us-east-1", "Healthy");
        grid.AddRow("worker-1", "eu-west-1", "Restarting");
        grid.AddRow("worker-2", "us-east-1", "Healthy");
        grid.AddRow("db-1", "eu-west-1", "Healthy");
        grid.AddRow("db-2", "us-east-1", "Healthy");
        grid.SaveView("Healthy view");
        grid.Root.SetAttr("data-demo", "main-grid");

        var status = Dom.Span("md-text-xs md-muted", "Saved view: Healthy view.");
        var actions = Dom.Div("md-row");
        actions.Add(new Button("Save view", ButtonVariant.Outlined, () =>
        {
            grid.SaveView("Healthy view");
            status.SetText("Saved views: " + (grid.SavedViews.Count == 0 ? "none" : grid.SavedViews[0]) + ".");
        }).Root);
        actions.Add(new Button("Apply view", ButtonVariant.Outlined, () =>
        {
            status.SetText(grid.ApplyView("Healthy view") ? "Applied view: Healthy view." : "No saved view yet.");
        }).Root);
        actions.Add(new Button("Delete view", ButtonVariant.Text, () =>
        {
            status.SetText(grid.DeleteView("Healthy view") ? "Deleted view: Healthy view." : "No saved view yet.");
        }).Root);

        card.Body(grid.Root);
        card.Body(actions);
        card.Body(status);
        return card.Root;
    }

    private static DomNode PinnedGrid()
    {
        var card = new Card(CardVariant.Outlined);
        card.Title("Pinned columns and CSV export");
        card.Subtitle("The first and last columns stay in view · export the rows as CSV");

        var grid = new DataGrid(10, "Name", "Region", "Status", "Owner", "Updated")
            .PinColumns(1, 1, 150)
            .Exportable()
            .ExportFileName("pinned-demo.csv");
        grid.AddRow("api-1", "eu-west-1", "Healthy", "Ada", "09:12");
        grid.AddRow("api-2", "us-east-1", "Healthy", "Ben", "09:14");
        grid.AddRow("worker-1", "eu-west-1", "Restarting", "Cara", "09:18");
        grid.AddRow("db-1", "eu-west-1", "Healthy", "Dan", "09:21");
        grid.Root.SetAttr("data-demo", "pinned-grid");

        var box = Dom.Div();
        box.Style("max-width", "380px");
        box.Add(grid.Root);
        card.Body(box);
        return card.Root;
    }

    private static DomNode GroupedGrid()
    {
        var card = new Card(CardVariant.Outlined);
        card.Title("Grouped rows and summaries");
        card.Subtitle("Click a group header to close its rows · each group ends with a summary row");

        var grid = new DataGrid(0, "Region", "Service", "Requests", "Errors")
            .GroupBy(0)
            .Summarize(2, SummaryKind.Sum)
            .Summarize(3, SummaryKind.Sum);
        grid.AddRow("eu-west-1", "api-1", "120", "2");
        grid.AddRow("us-east-1", "api-2", "140", "0");
        grid.AddRow("eu-west-1", "worker-1", "80", "1");
        grid.AddRow("ap-south-1", "db-1", "90", "1");
        grid.AddRow("us-east-1", "worker-2", "60", "3");
        grid.Root.SetAttr("data-demo", "grouped-grid");
        card.Body(grid.Root);
        return card.Root;
    }

    private static DomNode TreeTableView()
    {
        var card = new Card(CardVariant.Outlined);
        card.Title("Tree table");
        card.Subtitle("Expand and collapse grouped rows");

        var tree = new TreeTable("Name", "Kind", "Size");
        var src = tree.Add("src", "folder", "—");
        var components = src.Add("Components", "folder", "—");
        components.Add("Button.cs", "file", "18 KB");
        components.Add("DataGrid.cs", "file", "26 KB");
        src.Add("Program.cs", "file", "2 KB");
        tree.Add("README.md", "file", "4 KB");
        components.Expanded(false);
        tree.OnSelect(row => Ui.Notify("Selected " + row.Cells[0] + "."));

        card.Body(tree.Root);
        return card.Root;
    }

    private static DomNode VirtualTableView()
    {
        var card = new Card(CardVariant.Outlined);
        card.Title("Virtual table");
        card.Subtitle("500 rows · only the visible rows are in the page");

        var table = new VirtualTable(
            new[] { "Name", "Region", "Status" },
            500,
            index => new[]
            {
                "api-" + Numbers.Digits(index + 1),
                index % 2 == 0 ? "eu-west-1" : "us-east-1",
                index % 5 == 0 ? "Restarting" : "Healthy",
            },
            "220px",
            40,
            row => Ui.Notify("Row " + Numbers.Digits(row + 1) + "."));
        card.Body(table.Root);
        return card.Root;
    }

    private static DomNode RowDetailsGrid()
    {
        var card = new Card(CardVariant.Outlined);
        card.Title("Data grid row details");
        card.Subtitle("Click a chevron to open the detail row under a record");

        var grid = new DataGrid(0, "Name", "Region", "Status")
            .Details(values => new DescriptionList()
                .Add("Region", values[1])
                .Add("Status", values[2]).Root);
        grid.AddRow("api-1", "eu-west-1", "Healthy");
        grid.AddRow("worker-1", "eu-west-1", "Restarting");
        grid.Root.SetAttr("data-demo", "details-grid");
        card.Body(grid.Root);
        return card.Root;
    }

    private static DomNode Charts()
    {
        var card = new Card(CardVariant.Outlined);
        card.Title("Charts");
        card.Subtitle("Scatter, donut, live updates, series and value tips");

        var scatter = new Chart(4, 9, 6, 14, 11, 17).Variant(ChartVariant.Scatter).Label("Latency").Height(130);
        var donut = new Chart(38, 27, 20, 15).Variant(ChartVariant.Donut).Label("Traffic").Height(150);
        var live = new Chart(12, 18, 9, 26, 22, 31).Label("Live requests").Height(120);
        var series = new Chart().Label("Orders and refunds").Height(130)
            .AddSeries("Orders", 12, 18, 9, 26)
            .AddSeries("Refunds", 4, 9, 3, 11);
        series.Root.SetAttr("data-demo", "series-chart");
        var step = 0;
        var add = new Button("Add live point", ButtonVariant.Text, () =>
        {
            live.Push(10 + (step % 5) * 4, 8);
            step++;
        });

        var stack = Dom.Div("md-stack");
        stack.Add(scatter.Root);
        stack.Add(donut.Root);
        stack.Add(live.Root);
        stack.Add(series.Root);
        stack.Add(add.Root);
        card.Body(stack);
        return card.Root;
    }

    private static DomNode Inventory()
    {
        var card = new Card(CardVariant.Outlined);
        card.Title("Component inventory");
        card.Subtitle("Stable surface · v1.0");

        var table = new Table("Component", "Layer", "Status", "Since");
        table.AddRow(Dom.Span(string.Empty, "Button"), Dom.Span("md-muted", "Actions"), Ui.Pill("Stable", "md-pill--success"), Dom.Span("md-mono", "0.1"));
        table.AddRow(Dom.Span(string.Empty, "Text field"), Dom.Span("md-muted", "Inputs"), Ui.Pill("Stable", "md-pill--success"), Dom.Span("md-mono", "0.1"));
        table.AddRow(Dom.Span(string.Empty, "Dialog"), Dom.Span("md-muted", "Overlay"), Ui.Pill("Stable", "md-pill--success"), Dom.Span("md-mono", "0.2"));
        table.AddRow(Dom.Span(string.Empty, "Tabs"), Dom.Span("md-muted", "Navigation"), Ui.Pill("Stable", "md-pill--success"), Dom.Span("md-mono", "0.3"));
        table.AddRow(Dom.Span(string.Empty, "Table"), Dom.Span("md-muted", "Data"), Ui.Pill("Stable", "md-pill--success"), Dom.Span("md-mono", "0.4"));
        table.AddRow(Dom.Span(string.Empty, "Tooltip"), Dom.Span("md-muted", "Overlay"), Ui.Pill("Beta", "md-pill--warning"), Dom.Span("md-mono", "0.5"));

        card.Body(table.Root);

        var footer = Dom.Div("md-row md-row--between");
        footer.Add(Dom.Span("md-text-xs md-muted", "Showing 6 of 26 controls"));
        footer.Add(new Pagination(5, 2, page => Ui.Notify("Inventory page " + page + ".")).Root);
        card.Body(footer);

        return card.Root;
    }

    private static DomNode SortableTable()
    {
        var card = new Card(CardVariant.Outlined);
        card.Title("Sortable table");
        card.Subtitle("Click a header to sort · tick rows to select");

        var table = new Table("Control", "Layer", "Since");
        var rows = new List<DomNode>
        {
            table.AddRow("Button", "Actions", "0.1"),
            table.AddRow("Text field", "Inputs", "0.1"),
            table.AddRow("Dialog", "Overlay", "0.2"),
            table.AddRow("Tabs", "Navigation", "0.3"),
            table.AddRow("Table", "Data", "0.4"),
            table.AddRow("Tooltip", "Overlay", "0.5"),
        };

        var status = Dom.Span("md-text-xs md-muted", "No rows selected");
        table.Selectable(count => status.SetText(count switch
        {
            0 => "No rows selected",
            1 => "1 row selected",
            _ => count + " rows selected",
        }));
        table.Sortable();

        card.Body(table.Root);
        card.Body(status);
        card.Body(new Button("Remove the last row", ButtonVariant.Text, () =>
        {
            if (rows.Count == 0) return;
            table.RemoveRow(rows[rows.Count - 1]);
            rows.RemoveAt(rows.Count - 1);
        }).Root);
        return card.Root;
    }

    private static DomNode AtAGlance()
    {
        var card = new Card(CardVariant.Filled);
        card.Root.Class("md-form-aside");
        card.Title("At a glance");

        var metrics = Dom.Div("md-stack");
        metrics.Add(Metric("123", "Material controls"));
        metrics.Add(Metric("124", "Inline icons"));
        metrics.Add(Metric("8", "Accent palettes"));
        metrics.Add(Metric("3", "Responsive breakpoints"));
        card.Body(metrics);

        card.Body(Divider.Create());

        var coverage = Dom.Div("md-row md-row--between");
        coverage.Add(Dom.Span("md-text-sm", "Gallery coverage"));
        coverage.Add(Dom.Span("md-text-xs md-muted", "92%"));
        card.Body(coverage);
        card.Body(new LinearProgress(92).Root);

        card.Body(new Alert(
            "Responsive by default",
            "The shell collapses to a drawer under 1080px, the showcase falls to one column, and form rows stack on phones.",
            AlertSeverity.Success).Root);

        return card.Root;
    }

    private static DomNode Metric(string value, string label)
    {
        var row = Dom.Div("md-row md-row--between");
        row.Add(Dom.Create("strong", "md-title-lg", value));
        row.Add(Dom.Span("md-text-sm md-muted", label));
        return row;
    }
}
