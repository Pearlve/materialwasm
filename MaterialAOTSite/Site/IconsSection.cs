using MaterialWasm;

namespace MaterialSite;

internal static class IconsSection
{
    public static DomNode Create()
    {
        var section = new Section("icons", "md-doc-page");
        var container = Container.Create();
        container.Add(Ui.SectionHead(
            "11 · Icons",
            "Icons",
            "Every icon the library carries. Pass a name to Icons.Svg or Icons.Create."));

        var grid = Dom.Div("md-icon-grid");
        foreach (var name in Icons.Names)
        {
            var tile = Dom.Div("md-icon-tile");
            tile.Add(Icons.Create(name));
            tile.Add(Dom.Span("md-icon-tile__name", name));
            grid.Add(tile);
        }

        container.Add(grid);
        section.Add(container);
        return section.Root;
    }
}
