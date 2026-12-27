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
}
