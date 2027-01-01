using System;
using System.Collections.Generic;
using MaterialWasm;

namespace MaterialTests;

/// <summary>
/// The nine controls that the C# path took from the `.razor` library. Each test
/// reads the markup the control builds, because that markup is what the
/// stylesheet of the two paths covers.
/// </summary>
[Collection("session")]
public sealed class ControlParityTests
{
    private static FakeElement Element(DomNode node) => (FakeElement)node.Handle;

    /// <summary>Counts the parts of a markup text, so a test can count the bars of a chart.</summary>
    private static int Parts(string text, string part)
    {
        var count = 0;
        var at = 0;

        while (true)
        {
            var found = text.IndexOf(part, at, StringComparison.Ordinal);
            if (found < 0) return count;

            count++;
            at = found + part.Length;
        }
    }

    [Fact]
    public void AHighlighterMarksEveryMatchOfTheTerm()
    {
        var text = Element(new Highlighter("Design and design", "design").Root);

        Assert.Equal(3, text.Children.Count);
        Assert.Equal("mark", text.Children[0].Tag);
        Assert.Equal("Design", text.Children[0].Text);
        Assert.Equal(" and ", text.Children[1].Text);
        Assert.Equal("mark", text.Children[2].Tag);

        // With the same case only, the first word stops being a match.
        var strict = Element(new Highlighter("Design and design", "design").CaseSensitive(true).Root);

        Assert.Equal(2, strict.Children.Count);
        Assert.Equal("span", strict.Children[0].Tag);
        Assert.Equal("mark", strict.Children[1].Tag);
    }

    [Fact]
    public void AnImageSetsItsAddressItsAltAndItsShape()
    {
        var image = new Image("cover.png", "A cover")
            .Width("160px")
            .Height("96px")
            .Radius(ImageRadius.Large)
            .Fit(ImageFit.Contain)
            .Loading(ImageLoading.Eager);
        var element = Element(image.Root);

        Assert.Equal("img", element.Tag);
        Assert.Equal("cover.png", element.Attributes["src"]);
        Assert.Equal("A cover", element.Attributes["alt"]);
        Assert.Equal("eager", element.Attributes["loading"]);
        Assert.Equal("160px", element.Styles["width"]);
        Assert.Equal("96px", element.Styles["height"]);
        Assert.True(element.HasClass("md-image--large"));
        Assert.True(element.HasClass("md-image--contain"));

        // A new radius takes the old class off, so one class stands at a time.
        image.Radius(ImageRadius.Circle);

        Assert.True(element.HasClass("md-image--circle"));
        Assert.False(element.HasClass("md-image--large"));

        image.Fit(ImageFit.Cover).Loading(ImageLoading.Lazy);

        Assert.False(element.HasClass("md-image--contain"));
        Assert.Equal("lazy", element.Attributes["loading"]);
    }

    [Fact]
    public void AnElementIsABoxOrALink()
    {
        var box = Element(new Element().Class("md-pill").Text("A box").Root);

        Assert.Equal("div", box.Tag);
        Assert.True(box.HasClass("md-pill"));
        Assert.Single(box.Children);
        Assert.Equal("A box", box.Children[0].Text);

        var link = Element(new Element("#data").Target("_blank").Class("md-pill md-tall").Root);

        Assert.Equal("a", link.Tag);
        Assert.Equal("#data", link.Attributes["href"]);
        Assert.Equal("_blank", link.Attributes["target"]);
        Assert.True(link.HasClass("md-pill"));
        Assert.True(link.HasClass("md-tall"));

        // A new class takes the classes of the last call off, one token each.
        var later = new Element("#data").Class("md-pill");
        later.Class("md-tall");

        Assert.True(Element(later.Root).HasClass("md-tall"));
        Assert.False(Element(later.Root).HasClass("md-pill"));
    }

    [Fact]
    public void ALinkIsATextLink()
    {
        var link = Element(new Link("Docs", "#docs").Root);

        Assert.Equal("a", link.Tag);
        Assert.Equal("#docs", link.Attributes["href"]);
        Assert.Equal("Docs", link.Text);
        Assert.True(link.HasClass("md-link"));

        // A link that opens a new tab keeps the new page from the old one.
        var outside = new Link("Docs", "https://example.com").External();
        var element = Element(outside.Root);

        Assert.Equal("_blank", element.Attributes["target"]);
        Assert.Equal("noopener noreferrer", element.Attributes["rel"]);

        // A plain link draws its line on hover only.
        outside.Underline(false);

        Assert.True(element.HasClass("md-link--plain"));

        // A disabled link has no address, and takes it back when it works again.
        outside.Disabled();

        Assert.False(element.Attributes.ContainsKey("href"));
        Assert.True(element.HasClass("md-link--disabled"));
        Assert.Equal("true", element.Attributes["aria-disabled"]);

        outside.Disabled(false);

        Assert.Equal("https://example.com", element.Attributes["href"]);
        Assert.False(element.Attributes.ContainsKey("aria-disabled"));
    }

    [Fact]
    public void AnAvatarGroupCountsThePeopleBeyondTheLimit()
    {
        var group = new AvatarGroup().Max(2).Count(5);
        group.Add(new Avatar("AL").Root);
        group.Add(new Avatar("BK").Root);

        var row = Element(group.Root);

        Assert.Equal(3, row.Children.Count);
        Assert.Equal("AL", row.Children[0].Text);
        Assert.Equal("BK", row.Children[1].Text);
        Assert.Equal("+3", row.Children[2].Text);

        // The count stays at the end when the page raises it.
        group.Count(9);

        Assert.Equal("+7", row.Children[2].Text);

        // No count when every person has an avatar.
        group.Count(2);

        Assert.Equal(2, row.Children.Count);
        Assert.Equal("BK", row.Children[1].Text);
    }

    [Fact]
    public void AToolBarKeepsItsStartItsMiddleAndItsEndInOrder()
    {
        var bar = new ToolBar("Project actions");
        bar.AddEnd(Dom.Span("md-text", "End"));
        bar.Text("api-1");
        bar.AddStart(Dom.Span("md-text", "Start"));

        var root = Element(bar.Root);

        Assert.Equal("toolbar", root.Attributes["role"]);
        Assert.Equal("Project actions", root.Attributes["aria-label"]);
        Assert.Equal(3, root.Children.Count);
        Assert.True(root.Children[0].HasClass("md-toolbar__start"));
        Assert.True(root.Children[1].HasClass("md-toolbar__body"));
        Assert.True(root.Children[2].HasClass("md-toolbar__end"));
        Assert.Single(root.Children[1].Children);
        Assert.Equal("api-1", root.Children[1].Children[0].Text);

        // An empty bar holds the middle and nothing beside it.
        var empty = Element(new ToolBar().Root);

        Assert.Single(empty.Children);
        Assert.False(empty.Attributes.ContainsKey("aria-label"));
    }

    [Fact]
    public void ARadioGroupTakesADirection()
    {
        var group = new RadioGroup("plan", new[] { "Free", "Team" });
        var root = Element(group.Root);

        Assert.False(root.HasClass("md-radio-group--row"));

        group.Direction(StackDirection.Horizontal);

        Assert.True(root.HasClass("md-radio-group--row"));

        group.Direction(StackDirection.Vertical);

        Assert.False(root.HasClass("md-radio-group--row"));
    }

    [Fact]
    public void AChartDrawsScatterAndDonutAndKeepsAMovingWindow()
    {
        var scatter = new Chart(4, 9, 6, 14).Variant(ChartVariant.Scatter);
        var plot = Element(scatter.Plot);

        Assert.True(Element(scatter.Root).HasClass("md-chart--scatter"));
        Assert.Equal(4, Parts(plot.Html, "<circle class=\"md-chart__point\""));

        var donut = new Chart(38, 27, -5, 0).Variant(ChartVariant.Donut);
        var donutPlot = Element(donut.Plot);

        Assert.True(Element(donut.Root).HasClass("md-chart--donut"));
        Assert.Equal(1, Parts(donutPlot.Html, "<circle class=\"md-chart__ring\""));
        Assert.Equal(2, Parts(donutPlot.Html, "<circle class=\"md-chart__slice\""));

        donut.AddValues(5, 5);
        Assert.Equal(6, donut.Count);
        Assert.Equal(4, Parts(donutPlot.Html, "<circle class=\"md-chart__slice\""));

        // Push with a window drops the oldest values, and Shift moves one step.
        scatter.Push(3, 2);
        Assert.Equal(2, scatter.Count);
        scatter.Shift(8);
        Assert.Equal(2, scatter.Count);
        Assert.Contains("Values: 3, 8", plot.Attributes["aria-label"], StringComparison.Ordinal);

        // Live control is chainable even when the test timer does not fire.
        Assert.Same(scatter, scatter.StartLive(() => 1).StopLive());
    }

    [Fact]
    public void ADataGridSavesViewsAndResizesColumns()
    {
        var grid = new DataGrid(2, "Name", "Region")
            .AddRow("api-1", "eu-west-1")
            .AddRow("api-2", "us-east-1")
            .AddRow("worker-1", "eu-west-1")
            .ResizableColumns()
            .ColumnWidth(0, 140);

        var table = Element(grid.Element);
        Assert.True(table.HasClass("md-table--resizable"));
        Assert.Equal("colgroup", table.Children[0].Tag);
        Assert.Equal("140px", table.Children[0].Children[0].Styles["width"]);

        var firstHead = table.Children[1].Children[0].Children[0];
        Assert.Contains(firstHead.Children, child => child.HasClass("md-table__resize"));

        grid.Search("api");
        grid.SaveView("API");
        Assert.Equal(2, grid.Count);

        grid.Search("worker");
        grid.PageSize(5);
        grid.SaveView("Workers");
        Assert.Equal(new[] { "API", "Workers" }, grid.SavedViews);

        Assert.True(grid.ApplyView("API"));
        Assert.Equal(2, grid.Count);
        Assert.Equal(2, grid.RowsPerPage);
        Assert.Equal(1, grid.Page);

        Assert.True(grid.DeleteView("API"));
        Assert.False(grid.DeleteView("API"));
        Assert.False(grid.ApplyView("API"));
        Assert.Equal(new[] { "Workers" }, grid.SavedViews);
    }

    [Fact]
    public void ATreeTableOpensAndClosesItsChildren()
    {
        TreeRow? selected = null;
        TreeRow? toggled = null;
        var open = true;

        var tree = new TreeTable("Name", "Kind")
            .OnSelect(row => selected = row)
            .OnToggle((row, isOpen) =>
            {
                toggled = row;
                open = isOpen;
            });
        var src = tree.Add("src", "folder");
        var child = src.Add("Program.cs", "file");

        Assert.Equal(2, tree.RowCount);
        Assert.Equal(1, child.Depth);
        Assert.True(src.HasChildren);

        var table = Element(tree.Root).Children[0];
        var body = table.Children[1];
        Assert.Equal(2, body.Children.Count);
        Assert.False(body.Children[1].Attributes.ContainsKey("hidden"));

        body.Children[0].Click();
        Assert.Same(src, selected);

        var toggle = body.Children[0].Children[0].Children[0];
        Assert.True(toggle.HasClass("md-table__expand"));
        toggle.Click();

        Assert.False(open);
        Assert.Same(src, toggled);
        Assert.False(src.IsExpanded);
        Assert.True(body.Children[1].Attributes.ContainsKey("hidden"));

        src.Expanded(true);
        Assert.False(body.Children[1].Attributes.ContainsKey("hidden"));
    }

    [Fact]
    public void AVirtualTableKeepsARowMakerAndReleasesIt()
    {
        DomBackend.Rows.Clear();

        var table = new VirtualTable(
            new[] { "Name", "Region" },
            100,
            index => new[] { "api-" + index, "eu-west-1" },
            "200px",
            40,
            _ => { });

        Assert.Equal(100, table.RowCount);
        Assert.True(Element(table.Root).HasClass("md-vtable"));
        Assert.Equal(2, Element(table.Header).Children.Count);
        Assert.Equal("Name", Element(table.Header).Children[0].Text);
        Assert.Equal(1, DomBackend.Rows.Count);

        table.Root.Remove();
        Assert.Equal(0, DomBackend.Rows.Count);
    }

    [Fact]
    public void AChartDrawsItsNumbersAndDrawsAgain()
    {
        var chart = new Chart(12, 18, 9).Variant(ChartVariant.Bar).Height(120);
        var plot = Element(chart.Plot);

        Assert.Equal("120px", plot.Styles["height"]);
        Assert.True(plot.HasClass("md-chart__plot"));
        Assert.Equal(3, Parts(plot.Html, "<rect class=\"md-chart__bar\""));
        Assert.True(Element(chart.Root).HasClass("md-chart--bar"));

        chart.SetValues(new[] { 1d, 2d });

        Assert.Equal(2, chart.Count);
        Assert.Equal(2, Parts(plot.Html, "<rect class=\"md-chart__bar\""));

        // A name adds the span above the picture, and no name takes it away.
        chart.Label("Requests");

        var root = Element(chart.Root);
        Assert.Equal(2, root.Children.Count);
        Assert.True(root.Children[0].HasClass("md-chart__label"));
        Assert.Equal("Requests", root.Children[0].Text);
        Assert.Equal("Requests. Values: 1, 2", plot.Attributes["aria-label"]);

        chart.Label(string.Empty);

        Assert.Single(root.Children);
        Assert.Equal("Chart. Values: 1, 2", plot.Attributes["aria-label"]);
    }

    [Fact]
    public void AnUnchangedChartSettingDoesNoDomWork()
    {
        // The first Variant changed line to bar, so the picture was drawn once.
        var chart = new Chart(12, 18, 9).Variant(ChartVariant.Bar);
        var plot = Element(chart.Plot);
        var writes = plot.Writes;

        // The same variant, the same height, the same colour and the same grid
        // leave the picture alone, and the same numbers draw the same picture.
        chart.Variant(ChartVariant.Bar);
        chart.Height(160);
        chart.Color(string.Empty);
        chart.ShowGrid(true);
        chart.SetValues(new[] { 12d, 18d, 9d });

        Assert.Equal(writes, plot.Writes);

        // A setting that changes draws again, and AddValue always draws again.
        chart.Height(200);
        Assert.True(plot.Writes > writes);

        writes = plot.Writes;
        chart.AddValue(5);
        Assert.True(plot.Writes > writes);
    }

    [Fact]
    public void ATabsPairTheirIdsToTheirPanels()
    {
        var tabs = new Tabs(new[] { "One", "Two" }, new[] { Dom.Div("md-text"), Dom.Div("md-text") });
        var root = Element(tabs.Root);
        var header = root.Children[0];
        var bar = header.Children[1];
        var panels = root.Children[1];

        Assert.True(root.HasClass("md-tabs"));
        Assert.True(header.HasClass("md-tabs__header"));
        Assert.Equal("tablist", bar.Attributes["role"]);

        // Each tab points at its panel, and each panel names its tab.
        Assert.Equal(panels.Children[0].Attributes["id"], bar.Children[0].Attributes["aria-controls"]);
        Assert.Equal(bar.Children[0].Attributes["id"], panels.Children[0].Attributes["aria-labelledby"]);
        Assert.Equal(panels.Children[1].Attributes["id"], bar.Children[1].Attributes["aria-controls"]);
        Assert.Equal(bar.Children[1].Attributes["id"], panels.Children[1].Attributes["aria-labelledby"]);
    }

    [Fact]
    public void TabsLookAndActAsMudBlazorTabs()
    {
        var picks = new List<int>();
        var first = Dom.Paragraph("md-text-sm", "First panel.");
        var second = Dom.Paragraph("md-text-sm", "Second panel.");
        var third = Dom.Div("md-text");
        var tabs = new Tabs(new[] { "One", "Two", "Three" }, new DomNode[] { first, second, third },
                             icons: new string?[] { "home", null, null },
                             badges: new string?[] { "3", null, null },
                             disabled: new bool[] { false, true, false })
            .OnSelect(picks.Add)
            .Position(TabPosition.Bottom)
            .Centered()
            .Grow()
            .Scrollable()
            .Border()
            .Outlined()
            .Rounded()
            .HideSlider();
        var root = Element(tabs.Root);
        var header = root.Children[0];
        var bar = header.Children[1];
        var panels = root.Children[1];

        // The bar sits in a header with two scroll arrows, and the root names the layout.
        Assert.True(root.HasClass("md-tabs--bottom"));
        Assert.True(root.HasClass("md-tabs--centered"));
        Assert.True(root.HasClass("md-tabs--grow"));
        Assert.True(root.HasClass("md-tabs--scrollable"));
        Assert.True(root.HasClass("md-tabs--border"));
        Assert.True(root.HasClass("md-tabs--outlined"));
        Assert.True(root.HasClass("md-tabs--rounded"));
        Assert.True(root.HasClass("md-tabs--no-slider"));
        Assert.Equal("horizontal", bar.Attributes["aria-orientation"]);
        Assert.True(header.Children[0].HasClass("md-tabs__nav"));
        Assert.Equal("Scroll tabs backward", header.Children[0].Attributes["aria-label"]);
        Assert.True(header.Children[2].HasClass("md-tabs__nav"));

        // A tab holds its icon, its label, and its badge.
        var tab = bar.Children[0];
        Assert.True(tab.Children[0].HasClass("md-tab__icon"));
        var label = tab.Children[1];
        Assert.True(label.HasClass("md-tab__label"));
        Assert.Equal("One", label.Text);
        var badge = tab.Children[2];
        Assert.True(badge.HasClass("md-tab__badge"));
        Assert.Equal("3", badge.Text);

        // Only the active tab sits in the focus order, and only its panel holds content.
        Assert.Equal("0", tab.Attributes["tabindex"]);
        Assert.Equal("-1", bar.Children[2].Attributes["tabindex"]);
        Assert.True(panels.Children[0].HasClass("md-tab-panel--active"));
        Assert.Same(Element(first), panels.Children[0].Children[0]);
        Assert.Empty(panels.Children[1].Children);

        // A click on the disabled tab does nothing; a click on the third tab picks it.
        bar.Children[1].Click();
        Assert.Equal(0, tabs.SelectedIndex);
        Assert.Empty(picks);

        bar.Children[2].Click();
        Assert.Equal(new[] { 2 }, picks);
        Assert.Equal(2, tabs.SelectedIndex);
        Assert.True(panels.Children[2].HasClass("md-tab-panel--active"));
        Assert.False(panels.Children[0].HasClass("md-tab-panel--active"));
        Assert.Empty(panels.Children[0].Children);

        // With KeepPanelsAlive, every panel holds its content again.
        tabs.KeepPanelsAlive();
        Assert.Same(Element(first), panels.Children[0].Children[0]);
        Assert.Same(Element(second), panels.Children[1].Children[0]);
        Assert.Same(Element(third), panels.Children[2].Children[0]);

        // A vertical position turns the bar and removes the bottom layout.
        tabs.Position(TabPosition.Start);
        Assert.True(root.HasClass("md-tabs--start"));
        Assert.False(root.HasClass("md-tabs--bottom"));
        Assert.Equal("vertical", bar.Attributes["aria-orientation"]);
    }

    [Fact]
    public void ATooltipKeepsItsTextForAReader()
    {
        var tooltip = new Tooltip(Dom.Div("md-text"), "More");
        var root = Element(tooltip.Root);
        var description = root.Children[0];

        Assert.Equal("More", description.Text);
        Assert.Equal("hidden", description.Attributes["hidden"]);
        Assert.Equal(description.Attributes["id"], root.Attributes["aria-describedby"]);
    }

    [Fact]
    public void AColorPickerReportsOneColourOnce()
    {
        var picked = new List<string>();
        var picker = new ColorPicker("Accent", "#6750a4", picked.Add).Colors("#6750a4", "#0b57d0");

        var root = Element(picker.Root);
        var row = root.Children[1];
        var input = Element(picker.Input);

        Assert.Equal(2, row.Children.Count);
        Assert.True(row.Children[0].HasClass("md-color-picker__swatch--selected"));

        // A second click on the colour in use reports nothing.
        row.Children[1].Click();
        row.Children[1].Click();

        Assert.Equal(new[] { "#0b57d0" }, picked);
        Assert.Equal("#0b57d0", picker.Value);
        Assert.True(row.Children[1].HasClass("md-color-picker__swatch--selected"));
        Assert.False(row.Children[0].HasClass("md-color-picker__swatch--selected"));

        // A typed colour reports the long form when the field loses the focus.
        input.Value = "#FF0000";
        input.Input("#FF0000");
        input.Click();

        Assert.Equal("#ff0000", picker.Value);
        Assert.Equal(2, picked.Count);

        // A text that is not a colour reports nothing and shows the hint.
        input.Value = "red";
        input.Input("red");
        input.Click();

        Assert.Equal(2, picked.Count);
        Assert.Equal("#ff0000", picker.Value);
        Assert.False(root.Children[3].Attributes.ContainsKey("hidden"));
    }

    [Fact]
    public void ADateRangePickerWritesBothEndsAndReportsTheSpan()
    {
        var ranges = new List<DateRangePicker.Range>();
        var span = new DateRangePicker("From", "To", ranges.Add);

        var root = Element(span.Root);
        var fromInput = root.Children[0].Children[0].Children[0];
        var toInput = root.Children[2].Children[0].Children[0];

        span.Span(new DateTime(2026, 12, 1), new DateTime(2026, 12, 12));

        Assert.Equal("2026-12-01", fromInput.Value);
        Assert.Equal("2026-12-12", toInput.Value);
        Assert.Equal(12, span.Days);
        Assert.Single(ranges);
        Assert.Equal(12, ranges[0].Days);

        // Each picker stops at the date of the other end.
        Assert.Equal("2026-12-12", fromInput.Attributes["max"]);
        Assert.Equal("2026-12-01", toInput.Attributes["min"]);

        // A date the user clears leaves a text of no letters, not a missing value.
        fromInput.Value = string.Empty;
        fromInput.Input(string.Empty);

        Assert.Equal(string.Empty, fromInput.Value);
        Assert.Null(span.FirstDate);

        // A span that turns round reports nothing and takes a mark.
        var turned = new List<DateRangePicker.Range>();
        var bad = new DateRangePicker("From", "To", turned.Add);
        bad.Span(new DateTime(2026, 12, 12), new DateTime(2026, 12, 1));

        Assert.Empty(turned);
        Assert.Equal(0, bad.Days);
        Assert.True(Element(bad.Root).HasClass("md-range--reversed"));
    }

    [Fact]
    public void AnOverlayClosesOnAClickOnTheDim()
    {
        var closes = 0;
        var layer = new Overlay(Dom.Paragraph("md-text", "A layer."))
            .Placement(OverlayPlacement.Top)
            .OnClose(() => closes++);

        var root = Element(layer.Root);
        var dim = root.Children[0];

        Assert.True(root.Attributes.ContainsKey("hidden"));
        Assert.True(root.HasClass("md-overlay--top"));
        Assert.Single(Element(layer.Content).Children);

        layer.Placement(OverlayPlacement.Center);

        Assert.False(root.HasClass("md-overlay--top"));

        layer.Open();

        Assert.True(layer.IsOpen);
        Assert.False(root.Attributes.ContainsKey("hidden"));

        // A click on the dim closes the layer, and a second close does nothing.
        dim.Click();
        dim.Click();

        Assert.False(layer.IsOpen);
        Assert.Equal(1, closes);
        Assert.True(root.Attributes.ContainsKey("hidden"));

        layer.Close();

        Assert.Equal(1, closes);

        // Remove takes the layer off the page.
        layer.Remove();

        Assert.True(root.Removed);
    }

    [Fact]
    public void AnAlertAndATooltipTakeTheirVariantAndPlacement()
    {
        var alert = new Alert("Saved", "Done").Variant(ButtonVariant.Outlined);
        var alertRoot = Element(alert.Root);

        Assert.True(alertRoot.HasClass("md-alert--outlined"));
        Assert.False(alertRoot.HasClass("md-alert--filled"));

        alert.Variant(ButtonVariant.Filled);

        Assert.True(alertRoot.HasClass("md-alert--filled"));
        Assert.False(alertRoot.HasClass("md-alert--outlined"));

        alert.Variant(ButtonVariant.Text);

        Assert.False(alertRoot.HasClass("md-alert--filled"));
        Assert.False(alertRoot.HasClass("md-alert--outlined"));

        // Values of ButtonVariant an alert does not take fall back to text.
        foreach (var variant in new[] { ButtonVariant.Tonal, ButtonVariant.Elevated, (ButtonVariant)99 })
        {
            alert.Variant(ButtonVariant.Outlined).Variant(variant);

            Assert.False(alertRoot.HasClass("md-alert--filled"), variant.ToString());
            Assert.False(alertRoot.HasClass("md-alert--outlined"), variant.ToString());
        }

        var tooltip = new Tooltip(new Button("Info").Root, "More").Placement(OverlayPlacement.Bottom);
        var tipRoot = Element(tooltip.Root);

        Assert.True(tipRoot.HasClass("md-tooltip--bottom"));

        tooltip.Placement(OverlayPlacement.Start);

        Assert.True(tipRoot.HasClass("md-tooltip--start"));
        Assert.False(tipRoot.HasClass("md-tooltip--bottom"));

        tooltip.Placement(OverlayPlacement.Top);

        Assert.False(tipRoot.HasClass("md-tooltip--start"));

        // Values of OverlayPlacement a tooltip does not take fall back to top.
        foreach (var placement in new[] { OverlayPlacement.Center, (OverlayPlacement)99 })
        {
            tooltip.Placement(OverlayPlacement.End).Placement(placement);

            Assert.False(tipRoot.HasClass("md-tooltip--bottom"), placement.ToString());
            Assert.False(tipRoot.HasClass("md-tooltip--start"), placement.ToString());
            Assert.False(tipRoot.HasClass("md-tooltip--end"), placement.ToString());
        }
    }

    [Fact]
    public void ShowAndHideTakeAMode()
    {
        var shown = Element(Show.Mode(VisibilityMode.Above, Breakpoint.Medium, Dom.Paragraph("md-text", "Shown")));
        var hidden = Element(Hide.Mode(VisibilityMode.Below, Breakpoint.Small, Dom.Paragraph("md-text", "Hidden")));

        Assert.True(shown.HasClass("md-show--above-medium"));
        Assert.True(hidden.HasClass("md-hide--below-small"));
    }

    [Fact]
    public void AnOtpFieldTakesOneDigitPerBoxAndSpreadsAPaste()
    {
        var otp = new OtpField("Code", 4);
        var root = Element(otp.Root);
        var boxes = root.Children[1];
        var cells = new List<FakeElement>();
        foreach (var child in boxes.Children)
        {
            if (child.Tag == "input") cells.Add(child);
        }

        Assert.Equal(4, cells.Count);

        cells[0].Input("1");
        Assert.Equal("1", cells[0].Value);
        Assert.True(cells[1].FocusCount > 0);

        cells[0].Input("1234");
        Assert.Equal("1", cells[0].Value);
        Assert.Equal("2", cells[1].Value);
        Assert.Equal("3", cells[2].Value);
        Assert.Equal("4", cells[3].Value);
        Assert.True(cells[3].FocusCount > 0);
    }

    [Fact]
    public void AButtonAndATextFieldTakeTheirType()
    {
        var button = new Button("Send").Type(ButtonType.Submit);

        Assert.Equal("submit", Element(button.Root).Attributes["type"]);

        button.Type(ButtonType.Button);

        Assert.Equal("button", Element(button.Root).Attributes["type"]);

        var email = new TextField("Email", TextFieldType.Email);

        Assert.Equal("email", Element(email.Input).Attributes["type"]);
        Assert.False(Element(email.Root).HasClass("md-field--fixed-label"));

        var date = new TextField("Date", TextFieldType.Date);

        Assert.Equal("date", Element(date.Input).Attributes["type"]);
        Assert.True(Element(date.Root).HasClass("md-field--fixed-label"));

        var local = new TextField("When", TextFieldType.DateTimeLocal);

        Assert.Equal("datetime-local", Element(local.Input).Attributes["type"]);
        Assert.True(Element(local.Root).HasClass("md-field--fixed-label"));
    }

    [Fact]
    public void AFileFieldClearsShowsAudioAndLetsTheUserPickAgain()
    {
        var changes = new List<string[]>();
        var picks = new List<PickedFile[]>();
        var field = new FileField("Voice note", "audio/*", false, names => changes.Add(names));
        field.OnFiles(files => picks.Add(files));

        var root = Element(field.Root);
        var input = Element(field.Input);
        var pick = Find(root, item => item.HasClass("md-upload__pick"));
        var label = Find(root, item => item.HasClass("md-upload__label"));
        var actions = Find(root, item => item.HasClass("md-upload__actions"));
        var audioControls = Find(root, item => item.HasClass("md-upload__audio-controls"));
        var audio = Find(root, item => item.Tag == "audio");
        var name = Find(root, item => item.HasClass("md-upload__name"));
        FakeElement Button(string labelText) =>
            Find(root, item => item.Tag == "button" &&
                               item.Attributes.TryGetValue("aria-label", out var text) && text == labelText);

        Assert.Equal("div", root.Tag);
        Assert.Equal("label", pick.Tag);
        Assert.Equal(pick.Attributes["for"], input.Attributes["id"]);
        Assert.Equal(label.Attributes["id"], input.Attributes["aria-labelledby"]);
        Assert.Equal("polite", name.Attributes["aria-live"]);
        Assert.False(Inside(Button("Clear file"), pick));
        Assert.True(actions.Attributes.ContainsKey("hidden"));
        Assert.True(audioControls.Attributes.ContainsKey("hidden"));

        input.Files.Add(new PickedFile("voice.mp3", 2048, "audio/mpeg"));
        input.Value = "C:\\fakepath\\voice.mp3";
        input.Click();

        Assert.Equal("voice.mp3", name.Text);
        Assert.False(actions.Attributes.ContainsKey("hidden"));
        Assert.False(audioControls.Attributes.ContainsKey("hidden"));
        Assert.Equal("voice.mp3", audio.Source);
        Assert.Equal(new[] { "voice.mp3" }, changes[0]);
        Assert.Equal("audio/mpeg", picks[0][0].Type);

        Button("Play audio").Click();
        Assert.True(audio.Playing);

        audio.CurrentTime = 2.5;
        Button("Pause audio").Click();
        Assert.False(audio.Playing);
        Assert.Equal(2.5, audio.CurrentTime);

        Button("Play audio").Click();
        Button("Stop audio").Click();
        Assert.False(audio.Playing);
        Assert.Equal(0, audio.CurrentTime);

        Button("Clear file").Click();

        Assert.Equal(1, input.FocusCount);
        Assert.Empty(input.Files);
        Assert.Equal(string.Empty, input.Value);
        Assert.Equal("No file selected", name.Text);
        Assert.True(actions.Attributes.ContainsKey("hidden"));
        Assert.True(audioControls.Attributes.ContainsKey("hidden"));
        Assert.Equal(string.Empty, audio.Source);
        Assert.False(audio.Playing);
        Assert.Equal(0, audio.CurrentTime);
        Assert.Empty(changes[changes.Count - 1]);
        Assert.Empty(picks[picks.Count - 1]);

        // The reset input takes the same file again.
        input.Files.Add(new PickedFile("voice.mp3", 2048, "audio/mpeg"));
        input.Click();

        Assert.False(actions.Attributes.ContainsKey("hidden"));
        Assert.False(audioControls.Attributes.ContainsKey("hidden"));
        Assert.Equal("voice.mp3", audio.Source);

        // A file that is not audio keeps the clear action and hides the audio controls.
        input.Files.Clear();
        input.Files.Add(new PickedFile("photo.png", 1024, "image/png"));
        input.Click();

        Assert.False(actions.Attributes.ContainsKey("hidden"));
        Assert.True(audioControls.Attributes.ContainsKey("hidden"));
        Assert.Equal(string.Empty, audio.Source);
        Assert.Equal("photo.png", name.Text);
    }

    [Fact]
    public void AFormResetClearsErrorsAndRunsTheResetHandler()
    {
        var form = new MaterialForm();
        var field = new TextField("Email");
        form.Add(field.Root);

        var resets = 0;
        var errorsAtReset = true;
        form.OnReset(() =>
        {
            resets++;
            errorsAtReset = form.HasErrors;
        });

        form.SetError(field.Input, "This email is already registered.");
        Assert.True(form.HasErrors);
        Assert.Equal("true", Element(field.Input).Attributes["aria-invalid"]);

        form.Reset();

        Assert.Equal(1, resets);
        Assert.False(errorsAtReset);
        Assert.False(form.HasErrors);
        Assert.Null(form.Errors.Message(field.Input));
        Assert.Equal("false", Element(field.Input).Attributes["aria-invalid"]);
    }

    [Fact]
    public void AFileFieldFollowsAFormReset()
    {
        var form = new MaterialForm();
        var field = new FileField("Voice note", "audio/*");
        form.Add(field.Root);

        var root = Element(field.Root);
        var input = Element(field.Input);
        var actions = Find(root, item => item.HasClass("md-upload__actions"));
        var audioControls = Find(root, item => item.HasClass("md-upload__audio-controls"));
        var audio = Find(root, item => item.Tag == "audio");
        var name = Find(root, item => item.HasClass("md-upload__name"));
        FakeElement Button(string labelText) =>
            Find(root, item => item.Tag == "button" &&
                               item.Attributes.TryGetValue("aria-label", out var text) && text == labelText);

        input.Files.Add(new PickedFile("voice.mp3", 2048, "audio/mpeg"));
        input.Value = "C:\\fakepath\\voice.mp3";
        input.Click();
        Button("Play audio").Click();
        Assert.True(audio.Playing);

        form.Reset();

        Assert.Empty(input.Files);
        Assert.Equal(string.Empty, input.Value);
        Assert.Equal("No file selected", name.Text);
        Assert.True(actions.Attributes.ContainsKey("hidden"));
        Assert.True(audioControls.Attributes.ContainsKey("hidden"));
        Assert.Equal(string.Empty, audio.Source);
        Assert.False(audio.Playing);
        Assert.Equal(0, audio.CurrentTime);
    }

    private static FakeElement Find(FakeElement root, Func<FakeElement, bool> match)
    {
        if (match(root)) return root;
        foreach (var child in root.Children)
        {
            var found = Find(child, match);
            if (found is not null) return found;
        }
        return null!;
    }

    private static bool Inside(FakeElement node, FakeElement ancestor)
    {
        for (var parent = node.Parent; parent is not null; parent = parent.Parent)
        {
            if (ReferenceEquals(parent, ancestor)) return true;
        }
        return false;
    }
}
