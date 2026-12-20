using MaterialWasm;

namespace Example;

public sealed class ButtonTests
{
    public ButtonTests() => TestDom.Reset();

    [Fact]
    public void AButtonRunsItsClickHandler()
    {
        var clicks = 0;
        var button = new Button("Save", ButtonVariant.Filled, () => clicks++).Root;

        TestDom.Element(button).Click();

        Assert.Equal(1, clicks);
        Assert.True(TestDom.Element(button).HasClass("md-button--filled"));
    }

    [Fact]
    public void ATextFieldReportsWhatTheUserTypes()
    {
        var typed = string.Empty;
        var field = new TextField("Email").OnInput(value => typed = value);

        var input = TestDom.Element(field.Input);
        input.Input("ada@example.com");

        Assert.Equal("ada@example.com", input.Value);
        Assert.Equal("ada@example.com", typed);
    }

    [Fact]
    public void ADataGridFiltersWithoutABrowser()
    {
        var grid = new DataGrid(2, "Name", "Region")
            .AddRow("api-1", "eu-west-1")
            .AddRow("api-2", "us-east-1")
            .AddRow("worker-1", "eu-west-1");

        grid.Search("eu-west");

        Assert.Equal(2, grid.Count);
        Assert.Equal(1, grid.PageCount);
    }
}
