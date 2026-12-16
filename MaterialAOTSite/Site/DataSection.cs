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
        section.Add(container);
        return section.Root;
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
        metrics.Add(Metric("119", "Material controls"));
        metrics.Add(Metric("122", "Inline icons"));
        metrics.Add(Metric("5", "Accent palettes"));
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
