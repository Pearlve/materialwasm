using System.Collections.Generic;
using System.Linq;
using MaterialWasm;

namespace MaterialTests;

/// <summary>
/// Grouped rows of the C# data grid: group headers, summary rows and the
/// collapse and expand of one group.
/// </summary>
[Collection("session")]
public sealed class DataGridGroupTests
{
    private static FakeElement Body(DataGrid grid)
    {
        var table = (FakeElement)grid.Element.Handle;
        return table.Children.Find(child => child.Tag == "tbody")!;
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

    private static string[] Cells(FakeElement row) =>
        row.Children.Where(cell => cell.Tag == "td").Select(cell => cell.Text).ToArray();

    // The grid pools its rows and hides the spare ones, so a count of the rows
    // on screen leaves the hidden nodes out.
    private static List<FakeElement> Shown(DataGrid grid) =>
        Body(grid).Children.Where(row => !row.Attributes.ContainsKey("hidden")).ToList();

    private static DataGrid GroupedGrid()
    {
        var grid = new DataGrid(0, "Region", "Service", "Requests", "Errors")
            .GroupBy(0)
            .Summarize(2, SummaryKind.Sum)
            .Summarize(3, SummaryKind.Sum);
        grid.AddRow("eu-west-1", "api-1", "120", "2");
        grid.AddRow("us-east-1", "api-2", "140", "0");
        grid.AddRow("eu-west-1", "worker-1", "80", "1");
        grid.AddRow("us-east-1", "worker-2", "60", "3");
        grid.AddRow("ap-south-1", "db-1", "90", "1");
        return grid;
    }

    [Fact]
    public void GroupsRowsAndShowsSummaryRows()
    {
        var grid = GroupedGrid();
        Assert.Equal(0, grid.GroupColumn);
        Assert.Equal(2, grid.Summaries.Count);

        var rows = Body(grid).Children;
        Assert.Equal(11, rows.Count);

        // The first group holds its two rows in order, then its summary row.
        Assert.True(rows[0].HasClass("md-table__group"));
        Assert.Equal("eu-west-1", Find(rows[0], "md-table__group-label")!.Text);
        Assert.Equal("2", Find(rows[0], "md-table__group-count")!.Text);
        Assert.Equal("api-1", rows[1].Children[1].Text);
        Assert.Equal("worker-1", rows[2].Children[1].Text);
        Assert.True(rows[3].HasClass("md-table__summary"));
        Assert.Equal(new[] { "", "", "Sum: 200", "Sum: 3" }, Cells(rows[3]));

        Assert.Equal("us-east-1", Find(rows[4], "md-table__group-label")!.Text);
        Assert.Equal("api-2", rows[5].Children[1].Text);
        Assert.Equal("worker-2", rows[6].Children[1].Text);
        Assert.Equal(new[] { "", "", "Sum: 200", "Sum: 3" }, Cells(rows[7]));

        Assert.Equal("ap-south-1", Find(rows[8], "md-table__group-label")!.Text);
        Assert.Equal("db-1", rows[9].Children[1].Text);
        Assert.Equal(new[] { "", "", "Sum: 90", "Sum: 1" }, Cells(rows[10]));
    }

    [Fact]
    public void AGroupHeaderCollapsesAndExpandsItsRows()
    {
        var grid = GroupedGrid();
        var body = Body(grid);
        var toggle = Find(body.Children[0], "md-table__group-toggle")!;
        Assert.Equal("true", toggle.Attributes["aria-expanded"]);
        Assert.Equal("Collapse group eu-west-1", toggle.Attributes["aria-label"]);

        toggle.Click();

        Assert.True(grid.IsGroupCollapsed("eu-west-1"));
        Assert.False(grid.IsGroupCollapsed("us-east-1"));
        Assert.True(body.Children[1].Attributes.ContainsKey("hidden"));
        Assert.True(body.Children[2].Attributes.ContainsKey("hidden"));
        Assert.True(body.Children[3].Attributes.ContainsKey("hidden"));
        Assert.False(body.Children[4].Attributes.ContainsKey("hidden"));

        // The header stays in view with its new state.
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
    public void CollapseAndExpandWorkFromCode()
    {
        var grid = GroupedGrid();
        var body = Body(grid);

        grid.CollapseGroup("ap-south-1");
        Assert.True(grid.IsGroupCollapsed("ap-south-1"));
        Assert.True(body.Children[9].Attributes.ContainsKey("hidden"));
        Assert.False(body.Children[1].Attributes.ContainsKey("hidden"));

        grid.ExpandGroup("ap-south-1");
        Assert.False(grid.IsGroupCollapsed("ap-south-1"));
        Assert.False(body.Children[9].Attributes.ContainsKey("hidden"));

        grid.ToggleGroup("us-east-1");
        Assert.True(grid.IsGroupCollapsed("us-east-1"));
        grid.ToggleGroup("us-east-1");
        Assert.False(grid.IsGroupCollapsed("us-east-1"));
    }

    [Fact]
    public void SummariesFollowTheFilteredRows()
    {
        var grid = GroupedGrid();
        grid.Search("us");
        var rows = Shown(grid);

        // Only the us-east-1 group passes the filter.
        Assert.Equal(4, rows.Count);
        Assert.Equal("us-east-1", Find(rows[0], "md-table__group-label")!.Text);
        Assert.Equal("api-2", rows[1].Children[1].Text);
        Assert.Equal("worker-2", rows[2].Children[1].Text);
        Assert.Equal(new[] { "", "", "Sum: 200", "Sum: 3" }, Cells(rows[3]));
    }

    [Fact]
    public void SummariesSupportEveryAggregate()
    {
        static string SummaryText(SummaryKind kind)
        {
            var grid = new DataGrid(0, "Group", "Value")
                .GroupBy(0)
                .Summarize(1, kind)
                .AddRow("a", "10")
                .AddRow("a", "20")
                .AddRow("a", "30");
            var rows = Body(grid).Children;
            return rows[rows.Count - 1].Children[1].Text;
        }

        Assert.Equal("Count: 3", SummaryText(SummaryKind.Count));
        Assert.Equal("Sum: 60", SummaryText(SummaryKind.Sum));
        Assert.Equal("Avg: 20", SummaryText(SummaryKind.Average));
        Assert.Equal("Min: 10", SummaryText(SummaryKind.Min));
        Assert.Equal("Max: 30", SummaryText(SummaryKind.Max));
    }

    [Fact]
    public void UngroupReturnsTheFlatRows()
    {
        var grid = GroupedGrid();
        grid.ClearSummaries();
        grid.GroupBy(-1);

        Assert.Equal(-1, grid.GroupColumn);
        Assert.Empty(grid.Summaries);
        var rows = Body(grid).Children;
        Assert.Equal(5, rows.Count);
        Assert.DoesNotContain(rows, row => row.HasClass("md-table__group"));
        Assert.DoesNotContain(rows, row => row.HasClass("md-table__summary"));
    }

    [Fact]
    public void AGroupThatCrossesAPageEdgeShowsItsHeaderOnBothPages()
    {
        var grid = new DataGrid(2, "Region", "Service")
            .GroupBy(0)
            .AddRow("eu-west-1", "api-1")
            .AddRow("eu-west-1", "worker-1")
            .AddRow("us-east-1", "api-2");

        var firstPage = Shown(grid);
        Assert.True(firstPage[0].HasClass("md-table__group"));
        Assert.Equal("2", Find(firstPage[0], "md-table__group-count")!.Text);
        Assert.Equal(3, firstPage.Count);

        grid.Next();
        var secondPage = Shown(grid);
        Assert.Equal(2, secondPage.Count);
        Assert.True(secondPage[0].HasClass("md-table__group"));
        Assert.Equal("us-east-1", Find(secondPage[0], "md-table__group-label")!.Text);
        Assert.Equal("api-2", secondPage[1].Children[1].Text);
    }
}
