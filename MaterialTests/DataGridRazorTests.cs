using MaterialWasm;

namespace MaterialTests;

/// <summary>
/// The .razor data grid. A search or page change from code must paint the page
/// as a click does, so a call outside an event still shows the new rows.
/// </summary>
[Collection("session")]
public sealed class DataGridRazorTests
{
    [Fact]
    public void AProgrammaticSearchRepaintsTheGrid()
    {
        var grid = new MaterialTests.Razor.DataGrid
        {
            Headers = new[] { "Name", "Region" },
            Rows = new[]
            {
                new[] { "api-1", "eu-west-1" },
                new[] { "api-2", "us-east-1" },
                new[] { "worker-1", "eu-west-1" },
            },
            Filterable = true,
            PageSize = 10,
        };

        DomBackend.Created.Clear();
        new PageRenderer(grid).Mount("#app");

        var body = DomBackend.Created.Find(item => item.Tag == "tbody");
        Assert.NotNull(body);
        Assert.Equal(3, body!.Children.Count);

        // No event runs here, so only Search can ask for the paint.
        grid.Search("worker");

        var row = Assert.Single(body.Children);
        Assert.Equal("worker-1", row.Children[0].Text);
    }

    [Fact]
    public void AProgrammaticPageChangeRepaintsTheGrid()
    {
        var grid = new MaterialTests.Razor.DataGrid
        {
            Headers = new[] { "Name", "Region" },
            Rows = new[]
            {
                new[] { "api-1", "eu-west-1" },
                new[] { "api-2", "us-east-1" },
                new[] { "worker-1", "eu-west-1" },
            },
            PageSize = 2,
        };

        DomBackend.Created.Clear();
        new PageRenderer(grid).Mount("#app");

        var body = DomBackend.Created.Find(item => item.Tag == "tbody");
        Assert.NotNull(body);
        Assert.Equal(2, body!.Children.Count);

        // No event runs here, so only NextPage and PreviousPage can ask for the paint.
        grid.NextPage();

        var secondPage = Assert.Single(body.Children);
        Assert.Equal("worker-1", secondPage.Children[0].Text);

        grid.PreviousPage();

        Assert.Equal(2, body.Children.Count);
        Assert.Equal("api-1", body.Children[0].Children[0].Text);
    }

    [Fact]
    public void PageSizeSelectShowsThePageSizeAtTheStart()
    {
        var grid = new MaterialTests.Razor.DataGrid
        {
            Headers = new[] { "Name", "Region" },
            Rows = new[]
            {
                new[] { "api-1", "eu-west-1" },
                new[] { "api-2", "us-east-1" },
                new[] { "worker-1", "eu-west-1" },
            },
            PageSize = 3,
            PageSizes = new[] { 3, 5, 0 },
        };

        DomBackend.Created.Clear();
        new PageRenderer(grid).Mount("#app");

        var select = DomBackend.Created.Find(item => item.Tag == "select");
        Assert.NotNull(select);
        Assert.Equal("3", select!.Value);
    }

    [Fact]
    public void PinnedColumnsGetStylesAndExportSavesCsv()
    {
        var grid = new MaterialTests.Razor.DataGrid
        {
            Headers = new[] { "Name", "Region", "Status", "Owner" },
            Rows = new[]
            {
                new[] { "api-1", "eu-west-1", "Healthy", "Ada" },
                new[] { "api-2", "us-east-1", "Down", "Ben" },
            },
            PageSize = 1,
            PinnedLeading = 1,
            PinnedTrailing = 1,
            PinnedWidth = 150,
            Exportable = true,
            ExportFileName = "orders.csv",
        };

        DomBackend.Created.Clear();
        DomBackend.Saves.Clear();
        new PageRenderer(grid).Mount("#app");

        var table = DomBackend.Created.Find(item => item.Tag == "table");
        Assert.NotNull(table);
        Assert.True(table!.HasClass("md-table--pinned"));

        var headRow = table.Children.Find(child => child.Tag == "thead")!.Children[0];
        var first = headRow.Children[0];
        Assert.True(first.HasClass("md-table__pin-start"));
        Assert.Contains("inset-inline-start:0px", first.Attributes["style"]);
        Assert.Contains("width:150px", first.Attributes["style"]);

        var middle = headRow.Children[1];
        Assert.False(middle.HasClass("md-table__pin-start"));
        Assert.False(middle.HasClass("md-table__pin-end"));

        var last = headRow.Children[3];
        Assert.True(last.HasClass("md-table__pin-end"));
        Assert.True(last.HasClass("md-table__pin-end-first"));
        Assert.Contains("inset-inline-end:0px", last.Attributes["style"]);

        var body = table.Children.Find(child => child.Tag == "tbody")!;
        var row = body.Children[0];
        Assert.True(row.Children[0].HasClass("md-table__pin-start"));
        Assert.Contains("width:150px", row.Children[0].Attributes["style"]);
        Assert.True(row.Children[3].HasClass("md-table__pin-end"));

        var export = DomBackend.Created.Find(item => item.Tag == "button" && item.HasClass("md-datagrid__export"));
        Assert.NotNull(export);
        export!.Click();

        var saved = Assert.Single(DomBackend.Saves);
        Assert.Equal("orders.csv", saved.FileName);
        Assert.Equal("text/csv;charset=utf-8", saved.Mime);
        Assert.Equal("\uFEFFName,Region,Status,Owner\r\napi-1,eu-west-1,Healthy,Ada\r\napi-2,us-east-1,Down,Ben", saved.Text);
    }

    [Fact]
    public void GroupedRowsShowHeadersSummariesAndCollapse()
    {
        var grid = new MaterialTests.Razor.DataGrid
        {
            Headers = new[] { "Region", "Service", "Requests", "Errors" },
            Rows = new[]
            {
                new[] { "eu-west-1", "api-1", "120", "2" },
                new[] { "us-east-1", "api-2", "140", "0" },
                new[] { "eu-west-1", "worker-1", "80", "1" },
                new[] { "us-east-1", "worker-2", "60", "3" },
                new[] { "ap-south-1", "db-1", "90", "1" },
            },
            PageSize = 0,
            GroupBy = 0,
            Summaries = new[]
            {
                new GridSummary(2, SummaryKind.Sum),
                new GridSummary(3, SummaryKind.Sum),
            },
        };

        DomBackend.Created.Clear();
        new PageRenderer(grid).Mount("#app");

        var body = DomBackend.Created.Find(item => item.Tag == "tbody")!;
        Assert.Equal(11, body.Children.Count);

        Assert.True(body.Children[0].HasClass("md-table__group"));
        Assert.Equal("eu-west-1", Find(body.Children[0], "md-table__group-label")!.Text);
        Assert.Equal("2", Find(body.Children[0], "md-table__group-count")!.Text);
        Assert.Equal("api-1", body.Children[1].Children[1].Text);
        Assert.Equal("worker-1", body.Children[2].Children[1].Text);
        Assert.True(body.Children[3].HasClass("md-table__summary"));
        Assert.Equal("Sum: 200", body.Children[3].Children[2].Text);
        Assert.Equal("Sum: 3", body.Children[3].Children[3].Text);
        Assert.Equal("us-east-1", Find(body.Children[4], "md-table__group-label")!.Text);
        Assert.Equal("Sum: 200", body.Children[7].Children[2].Text);
        Assert.Equal("ap-south-1", Find(body.Children[8], "md-table__group-label")!.Text);
        Assert.Equal("Sum: 90", body.Children[10].Children[2].Text);

        var toggle = Find(body.Children[0], "md-table__group-toggle")!;
        Assert.Equal("true", toggle.Attributes["aria-expanded"]);
        Assert.Equal("Collapse group eu-west-1", toggle.Attributes["aria-label"]);

        toggle.Click();

        Assert.True(grid.IsGroupCollapsed("eu-west-1"));
        Assert.True(body.Children[1].Attributes.ContainsKey("hidden"));
        Assert.True(body.Children[2].Attributes.ContainsKey("hidden"));
        Assert.True(body.Children[3].Attributes.ContainsKey("hidden"));
        Assert.False(body.Children[4].Attributes.ContainsKey("hidden"));

        var closed = Find(body.Children[0], "md-table__group-toggle")!;
        Assert.Equal("false", closed.Attributes["aria-expanded"]);
        Assert.Equal("Expand group eu-west-1", closed.Attributes["aria-label"]);

        closed.Click();

        Assert.False(grid.IsGroupCollapsed("eu-west-1"));
        Assert.False(body.Children[1].Attributes.ContainsKey("hidden"));
        Assert.False(body.Children[2].Attributes.ContainsKey("hidden"));
        Assert.False(body.Children[3].Attributes.ContainsKey("hidden"));
        Assert.Equal("true", Find(body.Children[0], "md-table__group-toggle")!.Attributes["aria-expanded"]);
    }

    [Fact]
    public void GroupedGridPagesAndFiltersByGroup()
    {
        var grid = new MaterialTests.Razor.DataGrid
        {
            Headers = new[] { "Region", "Service", "Requests" },
            Rows = new[]
            {
                new[] { "eu-west-1", "api-1", "120" },
                new[] { "us-east-1", "api-2", "140" },
                new[] { "eu-west-1", "worker-1", "80" },
                new[] { "us-east-1", "worker-2", "60" },
            },
            PageSize = 0,
            GroupBy = 0,
            Summaries = new[] { new GridSummary(2, SummaryKind.Sum) },
        };

        DomBackend.Created.Clear();
        new PageRenderer(grid).Mount("#app");

        grid.Search("us");
        var body = DomBackend.Created.Find(item => item.Tag == "tbody")!;
        Assert.Equal(4, body.Children.Count);
        Assert.Equal("us-east-1", Find(body.Children[0], "md-table__group-label")!.Text);
        Assert.Equal("api-2", body.Children[1].Children[1].Text);
        Assert.Equal("worker-2", body.Children[2].Children[1].Text);
        Assert.Equal("Sum: 200", body.Children[3].Children[2].Text);
    }

    private static FakeElement? Find(FakeElement root, string className)
    {
        if (root.HasClass(className)) return root;
        foreach (var child in root.Children)
        {
            var found = Find(child, className);
            if (found is not null) return found;
        }
        return null;
    }

    [Fact]
    public void PinnedDetailsPutTheChevronBeforeThePinnedColumn()
    {
        var grid = new MaterialTests.Razor.DataGrid
        {
            Headers = new[] { "Name", "Status" },
            Rows = new[]
            {
                new[] { "api-1", "Healthy" },
            },
            Details = values => builder =>
            {
                builder.OpenElement(0, "span");
                builder.AddContent(1, values[0]);
                builder.CloseElement();
            },
            PinnedLeading = 1,
            PinnedWidth = 140,
        };

        DomBackend.Created.Clear();
        new PageRenderer(grid).Mount("#app");

        var table = DomBackend.Created.Find(item => item.Tag == "table");
        var headRow = table!.Children.Find(child => child.Tag == "thead")!.Children[0];
        Assert.True(headRow.Children[0].HasClass("md-table__pin-start"));
        Assert.False(headRow.Children[0].HasClass("md-table__pin-start-last"));
        Assert.Contains("width:44px", headRow.Children[0].Attributes["style"]);
        Assert.True(headRow.Children[1].HasClass("md-table__pin-start-last"));
        Assert.Contains("inset-inline-start:44px", headRow.Children[1].Attributes["style"]);
    }
}
