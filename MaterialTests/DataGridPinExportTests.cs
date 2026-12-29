using System.Collections.Generic;
using MaterialWasm;

namespace MaterialTests;

public sealed class CsvTests
{
    [Fact]
    public void QuotesCommasQuotesAndLineBreaks()
    {
        var text = Csv.Build(
            new[] { "Name", "Note" },
            new[]
            {
                new[] { "Ada", "a,b" },
                new[] { "Bob", "say \"hi\"" },
                new[] { "Cara", "line1\nline2" },
            });

        Assert.Equal(
            "Name,Note\r\nAda,\"a,b\"\r\nBob,\"say \"\"hi\"\"\"\r\nCara,\"line1\nline2\"",
            text);
    }

    [Fact]
    public void GuardsFormulaCellsUnlessTurnedOff()
    {
        var headers = new[] { "A", "B" };
        var rows = new[] { new[] { "=1+1", "+1" } };

        Assert.Equal("A,B\r\n'=1+1,'+1", Csv.Build(headers, rows));
        Assert.Equal("A,B\r\n=1+1,+1", Csv.Build(headers, rows, guardFormulas: false));
    }

    [Fact]
    public void PadsShortRowsAndKeepsExtraColumns()
    {
        var headers = new[] { "A", "B" };
        var rows = new[] { new[] { "1", "2", "3" }, new[] { "4" } };

        Assert.Equal("A,B,\r\n1,2,3\r\n4,,", Csv.Build(headers, rows));
    }
}

[Collection("session")]
public sealed class DataGridPinExportTests
{
    private static FakeElement Element(DomNode node) => (FakeElement)node.Handle;

    private static FakeElement Part(FakeElement parent, string tag) =>
        parent.Children.Find(child => child.Tag == tag)!;

    [Fact]
    public void TheGridPinsColumnsAndClearsThem()
    {
        var grid = new DataGrid(10, "Name", "Region", "Status", "Owner")
            .AddRow("api-1", "eu-west-1", "Healthy", "Ada")
            .ColumnWidth(1, 150)
            .PinColumns(2, 1, 120);

        var table = Element(grid.Element);
        Assert.True(table.HasClass("md-table--pinned"));

        var headRow = Part(table, "thead").Children[0];
        var first = headRow.Children[0];
        Assert.True(first.HasClass("md-table__pin-start"));
        Assert.False(first.HasClass("md-table__pin-start-last"));
        Assert.Equal("120px", first.Styles["width"]);
        Assert.Equal("0px", first.Styles["inset-inline-start"]);

        var second = headRow.Children[1];
        Assert.True(second.HasClass("md-table__pin-start"));
        Assert.True(second.HasClass("md-table__pin-start-last"));
        Assert.Equal("150px", second.Styles["width"]);
        Assert.Equal("120px", second.Styles["inset-inline-start"]);

        var middle = headRow.Children[2];
        Assert.False(middle.HasClass("md-table__pin-start"));
        Assert.False(middle.HasClass("md-table__pin-end"));

        var last = headRow.Children[3];
        Assert.True(last.HasClass("md-table__pin-end"));
        Assert.True(last.HasClass("md-table__pin-end-first"));
        Assert.Equal("120px", last.Styles["width"]);
        Assert.Equal("0px", last.Styles["inset-inline-end"]);

        var row = Part(table, "tbody").Children[0];
        Assert.True(row.Children[0].HasClass("md-table__pin-start"));
        Assert.Equal("0px", row.Children[0].Styles["inset-inline-start"]);
        Assert.True(row.Children[3].HasClass("md-table__pin-end"));
        Assert.Equal("0px", row.Children[3].Styles["inset-inline-end"]);

        grid.PinColumns(0, 0);
        Assert.False(table.HasClass("md-table--pinned"));
        Assert.False(first.HasClass("md-table__pin-start"));
        Assert.Equal(string.Empty, first.Styles["width"]);
    }

    [Fact]
    public void PinnedDetailsKeepTheChevronColumnFirst()
    {
        var grid = new DataGrid(10, "Name", "Status")
            .Details(values => Dom.Span("md-text", values[0]))
            .AddRow("api-1", "Healthy")
            .PinColumns(1, 0, 140);

        var table = Element(grid.Element);
        var headRow = Part(table, "thead").Children[0];
        var expanderHead = headRow.Children[0];
        Assert.True(expanderHead.HasClass("md-table__pin-start"));
        Assert.False(expanderHead.HasClass("md-table__pin-start-last"));
        Assert.Equal("44px", expanderHead.Styles["width"]);

        var firstData = headRow.Children[1];
        Assert.True(firstData.HasClass("md-table__pin-start"));
        Assert.True(firstData.HasClass("md-table__pin-start-last"));
        Assert.Equal("44px", firstData.Styles["inset-inline-start"]);

        var row = Part(table, "tbody").Children[0];
        Assert.True(row.Children[0].HasClass("md-table__pin-start"));
        Assert.Equal("44px", row.Children[0].Styles["width"]);
    }

    [Fact]
    public void TheGridExportsFilteredRowsAndShowsItsButton()
    {
        DomBackend.Saves.Clear();
        var grid = new DataGrid(2, "Name", "Note")
            .AddRow("Ada", "ok")
            .AddRow("Bob", "no")
            .AddRow("Cara", "ok")
            .AddRow("Dan", "ok")
            .Exportable()
            .ExportFileName("orders.csv");

        grid.Search("ok");
        Assert.Equal("Name,Note\r\nAda,ok\r\nCara,ok\r\nDan,ok", grid.ToCsv());

        var footer = Element(grid.Root).Children[1];
        var button = footer.Children.Find(child => child.HasClass("md-datagrid__export"));
        Assert.NotNull(button);
        button!.Click();

        var saved = Assert.Single(DomBackend.Saves);
        Assert.Equal("orders.csv", saved.FileName);
        Assert.Equal("text/csv;charset=utf-8", saved.Mime);
        Assert.Equal("\uFEFFName,Note\r\nAda,ok\r\nCara,ok\r\nDan,ok", saved.Text);

        Assert.True(grid.ExportCsv("direct.csv"));
        Assert.Equal("direct.csv", DomBackend.Saves[1].FileName);
    }
}
