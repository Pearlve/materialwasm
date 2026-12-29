using System.Collections.Generic;
using MaterialWasm;

namespace MaterialTests;

/// <summary>
/// The events that a control reports. The test back end keeps every handler, so
/// a test fires the same click, value or details change the page would.
/// </summary>
[Collection("session")]
public sealed class EventTests
{
    private static FakeElement Element(DomNode node) => (FakeElement)node.Handle;

    [Fact]
    public void ATreeRowReportsItsToggleAndItsSelect()
    {
        var opened = new List<bool>();
        TreeItem? picked = null;

        var tree = new TreeView();
        var row = tree.Add("MaterialWasm", "folder", true);
        row.Add("Components");
        row.OnToggle(state => opened.Add(state));
        tree.OnSelect(item => picked = item);

        // The first child of a row is its button.
        var button = Element(row.Root).Children[0];
        button.Click();
        button.Click();

        Assert.Equal(new[] { false, true }, opened);
        Assert.Same(row, picked);
    }

    [Fact]
    public void ATableReportsTheColumnItSorted()
    {
        var sorts = new List<(int Column, bool Ascending)>();
        var table = new Table("Name", "Owner")
            .Sortable()
            .OnSort((column, ascending) => sorts.Add((column, ascending)));
        table.AddRow("Site", "Pearlve");

        // The first header holds the sort button as its only child.
        var button = Element(table.Element).Children[0].Children[0].Children[0].Children[0];
        button.Click();
        button.Click();

        Assert.Equal(new[] { (0, true), (0, false) }, sorts);
    }

    [Fact]
    public void TheGridReportsItsPageAndItsSearch()
    {
        var pages = new List<int>();
        var searches = new List<string>();

        var grid = new DataGrid(2, "Name", "Owner")
            .AddRow("Site", "Pearlve")
            .AddRow("Docs", "Ada")
            .AddRow("Blog", "Sam")
            .OnPage(page => pages.Add(page))
            .OnSearch(text => searches.Add(text));

        grid.Next();
        grid.Search("  doc  ");

        Assert.Equal(new[] { 2 }, pages);
        Assert.Equal(new[] { "doc" }, searches);
    }

    [Fact]
    public void TheGridShowsTheRangeTheTotalAndTheRowsPerPage()
    {
        var chosen = new List<int>();
        var grid = new DataGrid(2, "Name")
            .AddRow("A")
            .AddRow("B")
            .AddRow("C")
            .OnPageSize(size => chosen.Add(size));

        // The root holds the table and then the footer: the count, the size
        // select and the two page buttons.
        var footer = Element(grid.Root).Children[1];
        var count = footer.Children[0];
        var select = footer.Children[1].Children[1];

        Assert.Equal(3, grid.Total);
        Assert.Equal("1–2 of 3 rows", count.Text);

        select.Input("3");

        Assert.Equal(3, grid.RowsPerPage);
        Assert.Equal(new[] { 3 }, chosen);
        Assert.Equal("1–3 of 3 rows", count.Text);
    }

    [Fact]
    public void TheWizardReportsStepBackAndCancel()
    {
        var steps = new List<int>();
        var backs = 0;
        var cancels = 0;

        var wizard = new Wizard(new[] { "One", "Two", "Three" })
            .Add(Dom.Paragraph("md-text", "First."))
            .Add(Dom.Paragraph("md-text", "Second."))
            .Add(Dom.Paragraph("md-text", "Third."))
            .OnStep(step => steps.Add(step))
            .OnBack(() => backs++)
            .OnCancel(() => cancels++);

        wizard.Next();
        wizard.GoTo(1);   // the step it is on reports nothing
        wizard.Back();
        wizard.Cancel();

        Assert.Equal(new[] { 1, 0 }, steps);
        Assert.Equal(1, backs);
        Assert.Equal(1, cancels);
    }

    [Fact]
    public void TheCarouselReportsOnlyANewSlide()
    {
        var changes = new List<int>();
        var carousel = new Carousel(new[] { Dom.Div(), Dom.Div(), Dom.Div() })
            .OnChange(index => changes.Add(index));

        carousel.Next();
        carousel.Select(1);   // the slide it is on reports nothing
        carousel.Select(2);

        Assert.Equal(new[] { 1, 2 }, changes);
    }

    [Fact]
    public void ASliderReportsTheValueItCommits()
    {
        var commits = new List<int>();
        var slider = new Slider("Volume", 0, 100, 10)
            .OnChange(value => commits.Add(value));

        Element(slider.Input).Input("55");

        Assert.Equal(new[] { 55 }, commits);
    }

    [Fact]
    public void TheDetailsControlsReportTheirState()
    {
        var accordionStates = new List<bool>();
        var cardStates = new List<bool>();

        var accordion = new Accordion("Shipping", Dom.Paragraph("md-text", "Two days."))
            .OnToggle(state => accordionStates.Add(state));
        var card = new ExpansionCard("Details", Dom.Paragraph("md-text", "Built here."))
            .OnToggle(state => cardStates.Add(state));

        // The details element reports its own change, so the test fires the
        // handler the page would get from the browser.
        Element(accordion.Root).Click();
        Element(accordion.Root).Click();
        Element(card.Root).Click();

        Assert.Equal(new[] { true, false }, accordionStates);
        Assert.Equal(new[] { true }, cardStates);
    }

    [Fact]
    public void ANavigationDrawerReportsEachChangeOfItsState()
    {
        var states = new List<bool>();
        var drawer = new NavigationDrawer().OnToggle(state => states.Add(state));

        drawer.Toggle();
        drawer.Toggle();

        // The drawer is shut again, so this call changes nothing and reports
        // nothing: a handler cannot loop by opening the drawer again.
        drawer.Close();

        drawer.Open();

        Assert.Equal(new[] { true, false, true }, states);
        Assert.True(drawer.IsOpen);

        // The drawer gives every part of its own markup to the path that asks.
        drawer.RemoveScrim();
    }

    [Fact]
    public void ANavigationReportTheDestinationItChose()
    {
        var railChosen = new List<string>();
        var barChosen = new List<string>();
        var responsiveChosen = new List<string>();

        var rail = new NavigationRail().OnSelect(id => railChosen.Add(id));
        var home = rail.AddItem("home", "Home", "overview");
        var parts = rail.AddItem("widgets", "Parts", "components");
        Element(home).Click();
        Element(parts).Click();

        var bar = new NavigationBar().OnSelect(id => barChosen.Add(id));
        Element(bar.AddItem("home", "Home", "overview")).Click();

        var nav = new ResponsiveNav().OnSelect(id => responsiveChosen.Add(id));
        nav.AddItem("home", "Home", "overview");
        Element(nav.Bar).Children[0].Click();

        Assert.Equal(new[] { "overview", "components" }, railChosen);
        Assert.Equal(new[] { "overview" }, barChosen);
        Assert.Equal(new[] { "overview" }, responsiveChosen);
    }

    [Fact]
    public void AToastReportsWhenItLeaves()
    {
        var dismissals = 0;
        var queue = new ToastQueue(1, 4000).OnDismiss(() => dismissals++);

        queue.Show("Saved.");

        // The toast's own button is the second child; its click dismisses.
        var toast = Element(queue.Root).Children[0];
        toast.Children[1].Click();

        Assert.Equal(1, dismissals);
    }

    [Fact]
    public void APlainTableReusesTheRowItRemoved()
    {
        var table = new Table("Name", "Owner");

        var first = table.AddRow("Site", "Pearlve");
        var second = table.AddRow("Docs", "Ada");

        var body = Element(table.Body);
        Assert.Equal(2, body.Children.Count);

        table.RemoveRow(first);
        Assert.Equal(1, body.Children.Count);

        // The row that left goes back to the pool, so the next row reuses it.
        var third = table.AddRow("Blog", "Sam");
        Assert.Same(Element(first), Element(third));

        // The reused row carries the new values, and the table shows the rows it has.
        Assert.Equal("Blog", Element(third).Children[0].Text);
        Assert.Equal("Sam", Element(third).Children[1].Text);
        Assert.Equal(2, body.Children.Count);
        Assert.Same(Element(second), body.Children[0]);
        Assert.Same(Element(third), body.Children[1]);
    }

    [Fact]
    public void APlainTableGrowsAndShrinksItsReusedRow()
    {
        var table = new Table("Name", "Owner");

        var wide = table.AddRow("Site", "Pearlve");
        table.RemoveRow(wide);

        // One cell instead of two: the reused row gives back its spare cell.
        var narrow = table.AddRow("Solo");
        Assert.Same(Element(wide), Element(narrow));
        Assert.Equal(1, Element(narrow).Children.Count);
        Assert.Equal("Solo", Element(narrow).Children[0].Text);

        // Three cells instead of one: the reused row takes on more.
        table.RemoveRow(narrow);
        var many = table.AddRow("A", "B", "C");
        Assert.Same(Element(narrow), Element(many));
        Assert.Equal(3, Element(many).Children.Count);
        Assert.Equal("C", Element(many).Children[2].Text);
    }
}
