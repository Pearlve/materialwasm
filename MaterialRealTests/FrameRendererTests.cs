using System;
using System.Collections.Generic;
using System.Linq;
using System.Linq.Expressions;
using System.Threading.Tasks;
using MaterialRazorSite.Components.Material;
using MaterialWasm;
using MaterialWasm.Real;
using Microsoft.AspNetCore.Components;
using Microsoft.AspNetCore.Components.Rendering;
using Microsoft.AspNetCore.Components.Web;
using Xunit;

namespace MaterialRealTests;

/// <summary>
/// The frame renderer, on the real component model and the in-memory page. These
/// are the tests that the site's own renderer must pass before the site moves.
/// </summary>
public sealed class FrameRendererTests
{
    [Fact]
    public void TheFramesOfThePageReachTheDom()
    {
        var page = new Counter();
        var renderer = Mount(page);
        var host = Host(renderer);

        Assert.Equal(new[] { "h1", "p", "button" }, host.Children.Select(child => child.Tag));

        var heading = host.Children[0];
        Assert.Equal("Real renderer", TextOf(heading));

        Assert.Equal("Count: 0", TextOf(host.Children[1]));

        var button = host.Children[2];
        Assert.Equal("Add", TextOf(button));
        Assert.Single(button.Clicks);
        Assert.False(button.Attributes.ContainsKey("onclick"));

        renderer.Unmount();
    }

    [Fact]
    public void AnElementReferenceGivesThePageTheDomNode()
    {
        var page = new RefPage();
        var renderer = Mount(page);
        var host = Host(renderer);

        var paragraph = host.Children[0];
        Assert.Equal("p", paragraph.Tag);
        Assert.Same(paragraph, page.Node().Handle);
        Assert.Equal("read", page.Read());
        Assert.Equal("true", paragraph.Attributes["data-read"]);

        renderer.Unmount();
    }

    [Fact]
    public void AClickRunsItsHandlerAndThePageShowsTheNewText()
    {
        var page = new Counter();
        var renderer = Mount(page);
        var host = Host(renderer);

        host.Children[2].Click();
        Assert.Equal("Count: 1", TextOf(host.Children[1]));

        host.Children[2].Click();
        Assert.Equal("Count: 2", TextOf(host.Children[1]));

        renderer.Unmount();
    }

    [Fact]
    public void APaintKeepsTheNodesItAlreadyHas()
    {
        var page = new Counter();
        var renderer = Mount(page);
        var host = Host(renderer);

        var button = host.Children[2];
        button.Click();

        // The same node holds the button, so its focus and caret survive a paint.
        Assert.Same(button, host.Children[2]);
        Assert.Single(button.Clicks);

        renderer.Unmount();
    }

    [Fact]
    public void ASmallerTreeTakesTheExtraNodesOffThePage()
    {
        var page = new Counter();
        var renderer = Mount(page);
        var host = Host(renderer);

        page.Show = false;
        host.Children[2].Click();

        // The heading leaves; the paragraph and the button stay.
        Assert.Equal(new[] { "p", "button" }, host.Children.Select(child => child.Tag));
        Assert.Equal("Count: 1", TextOf(host.Children[0]));

        renderer.Unmount();
    }

    [Fact]
    public void ShouldRenderCanRefuseAPaint()
    {
        var page = new Counter();
        var renderer = Mount(page);
        var host = Host(renderer);

        page.Quiet = true;
        host.Children[2].Click();

        // The handler ran, but the page holds the text of the last paint it showed.
        Assert.Equal("Count: 0", TextOf(host.Children[1]));

        page.Quiet = false;
        host.Children[2].Click();
        Assert.Equal("Count: 2", TextOf(host.Children[1]));

        renderer.Unmount();
    }

    [Fact]
    public void ARemovedNodeLeavesTheOtherNodesInPlace()
    {
        var page = new Counter();
        var renderer = Mount(page);
        var host = Host(renderer);

        var paragraph = host.Children[1];
        var button = host.Children[2];

        page.Show = false;
        host.Children[2].Click();

        // The batch names only the heading, so the rest of the page keeps its
        // nodes.
        Assert.Same(paragraph, host.Children[0]);
        Assert.Same(button, host.Children[1]);

        renderer.Unmount();
    }

    [Fact]
    public void AKeyedListMovesItsNodesInsteadOfRebuildingThem()
    {
        var page = new Keyed();
        var renderer = Mount(page);
        var host = Host(renderer);

        var list = host.Children[0];
        var middle = list.Children[1];
        Assert.Equal(new[] { "a", "b", "c" }, list.Children.Select(TextOf));

        page.Reverse = true;
        page.Redraw();

        // The node of the middle row moved, so its state goes with it.
        Assert.Equal(new[] { "c", "b", "a" }, list.Children.Select(TextOf));
        Assert.Same(middle, list.Children[1]);

        renderer.Unmount();
    }

    [Fact]
    public void AnAttributeThatChangesReachesThePage()
    {
        var page = new Counter();
        var renderer = Mount(page);
        var host = Host(renderer);

        page.Label = "Filled";
        host.Children[2].Click();

        Assert.Equal("Filled", host.Children[2].Attributes["class"]);

        renderer.Unmount();
    }

    [Fact]
    public void AControlPutsTheFramesOfItsChildOnThePage()
    {
        var page = new Panel();
        var renderer = Mount(page);
        var host = Host(renderer);

        // Neither one adds a node of its own around its frames.
        Assert.Equal(new[] { "h1", "section", "p" }, host.Children.Select(child => child.Tag));

        var section = host.Children[1];
        var inside = Assert.Single(section.Children);
        Assert.Equal("p", inside.Tag);
        Assert.Equal("One: 0", TextOf(inside));
        Assert.Equal("Two: 0", TextOf(host.Children[2]));

        // A click inside a control paints that control, at the place it keeps.
        inside.Click();

        Assert.Same(inside, section.Children[0]);
        Assert.Equal("One: 1!", TextOf(inside));
        Assert.Equal(2, inside.Children.Count);
        Assert.Same(section, host.Children[1]);
        Assert.Equal("Two: 0", TextOf(host.Children[2]));

        renderer.Unmount();
    }

    [Fact]
    public void AControlShowsTheChildrenAPageGivesIt()
    {
        var page = new Listing();
        var renderer = Mount(page);
        var host = Host(renderer);

        // The control puts its own button first, then the two children of the
        // page, each with the node of its own.
        var box = Assert.Single(host.Children);
        Assert.Equal("div", box.Tag);
        Assert.Equal(new[] { "button", "span", "span" }, box.Children.Select(child => child.Tag));
        Assert.Equal("0", TextOf(box.Children[1]));
        Assert.Equal("1", TextOf(box.Children[2]));

        var first = box.Children[1];
        var second = box.Children[2];

        // The button is the control's, and its handler is the page's. One click
        // makes a third child.
        box.Children[0].Click();

        Assert.Equal(new[] { "button", "span", "span", "span" }, box.Children.Select(child => child.Tag));
        Assert.Equal("2", TextOf(box.Children[3]));
        Assert.Same(box, host.Children[0]);
        Assert.Same(first, box.Children[1]);
        Assert.Same(second, box.Children[2]);

        // The next click takes that child away again.
        box.Children[0].Click();

        Assert.Equal(new[] { "button", "span", "span" }, box.Children.Select(child => child.Tag));
        Assert.Same(first, box.Children[1]);
        Assert.Same(second, box.Children[2]);

        renderer.Unmount();
    }

    [Fact]
    public void AClickOnTheMarkupOfAControlRunsTheHandlerOfThePage()
    {
        var page = new Tally();
        var renderer = Mount(page);
        var host = Host(renderer);

        Assert.Equal("Presses: 0", TextOf(host.Children[0]));

        // The button belongs to the control, and the handler of the control takes
        // the event arguments, as a .razor control writes it.
        var button = host.Children[1];
        Assert.Equal("button", button.Tag);
        Assert.Single(button.Clicks);

        button.Click();
        Assert.Equal("Presses: 1", TextOf(host.Children[0]));

        button.Click();
        Assert.Equal("Presses: 2", TextOf(host.Children[0]));
        Assert.Same(button, host.Children[1]);

        renderer.Unmount();
    }

    [Fact]
    public void AClickCarriesThePlaceOfTheBrowserEvent()
    {
        var page = new Reader();
        var renderer = Mount(page);
        var host = Host(renderer);

        Assert.Equal("At: -, -", TextOf(host.Children[0]));

        // The page reads the place of the click from the arguments of the event.
        host.Children[1].ClickAt(120, 34);

        Assert.Equal("At: 120, 34", TextOf(host.Children[0]));

        host.Children[1].ClickAt(7, 9);

        Assert.Equal("At: 7, 9", TextOf(host.Children[0]));

        renderer.Unmount();
    }

    [Fact]
    public void AnInputCarriesTheValueOfTheBox()
    {
        var page = new Typing();
        var renderer = Mount(page);
        var host = Host(renderer);

        Assert.Equal("Typed: -", TextOf(host.Children[0]));

        // The page reads the value from the arguments of the event, as a box
        // with @oninput does.
        var box = host.Children[1];
        Assert.Equal("input", box.Tag);
        box.Input("hello");

        Assert.Equal("Typed: hello", TextOf(host.Children[0]));

        box.Input("hello there");
        Assert.Equal("Typed: hello there", TextOf(host.Children[0]));

        renderer.Unmount();
    }

    [Fact]
    public void AControlSpreadsTheAttributesAPageGivesIt()
    {
        var page = new Spreading();
        var renderer = Mount(page);
        var host = Host(renderer);

        Assert.Equal(2, host.Children.Count);

        // The spread comes first, so the class of the control is the one that stays.
        var first = host.Children[0];
        Assert.Equal("button", first.Tag);
        Assert.Equal("md-button", first.Attributes["class"]);
        Assert.Equal("7", first.Attributes["data-id"]);
        Assert.Equal("Open", first.Attributes["aria-label"]);
        Assert.Equal("true", first.Attributes["disabled"]);
        Assert.False(first.Attributes.ContainsKey("hidden"));
        Assert.Equal("Label", TextOf(first));

        // The spread comes last, so the class of the page is the one that stays,
        // and the rest of the attributes land beside it.
        var second = host.Children[1];
        Assert.Equal("extra", second.Attributes["class"]);
        Assert.Equal("7", second.Attributes["data-id"]);
        Assert.False(second.Attributes.ContainsKey("hidden"));

        renderer.Unmount();
    }

    [Fact]
    public void AnInputThatBindsReadsWhatIsTyped()
    {
        var page = new Binding();
        var renderer = Mount(page);
        var host = Host(renderer);

        Assert.Equal("Name: -", TextOf(host.Children[0]));

        var box = host.Children[1];
        Assert.Equal("input", box.Tag);
        Assert.Equal(string.Empty, box.Attributes["value"]);

        // The binder of @bind writes the text of the box into the page, and the
        // page writes the value back into the box.
        box.Input("Ada");

        Assert.Equal("Name: Ada", TextOf(host.Children[0]));
        Assert.Equal("Ada", box.Attributes["value"]);

        box.Input("Ada Lovelace");
        Assert.Equal("Name: Ada Lovelace", TextOf(host.Children[0]));

        renderer.Unmount();
    }

    [Fact]
    public void AnEventOfThePageCarriesTheArgumentsThePageMakes()
    {
        var page = new Details();
        DomBackend.Created.Clear();

        // The page knows the arguments of a toggle, where this renderer knows only
        // that the event has arguments.
        var renderer = new FrameRenderer(page, Dom.Div(), (type, name, fields) =>
            name == "toggle" && type == typeof(EventArgs)
                ? new Opened { Open = fields.TryGetValue("open", out var open) && open == "1" }
                : null);

        renderer.Mount("#app");
        var host = DomBackend.Created[0];

        Assert.Equal("Open: no", TextOf(host.Children[0]));

        // The page casts what the event carries to its own type, as the accordion
        // and the expansion card do.
        var details = host.Children[1];
        Assert.Equal("details", details.Tag);

        details.Toggle(true);
        Assert.Equal("Open: yes", TextOf(host.Children[0]));

        details.Toggle(false);
        Assert.Equal("Open: no", TextOf(host.Children[0]));

        renderer.Unmount();
    }

    [Fact]
    public void ABoundFieldOfTheSiteReadsWhatIsTyped()
    {
        var page = new SignIn();
        var renderer = Mount(page);
        var host = Host(renderer);

        Assert.Equal("Email: dev@example.com", TextOf(host.Children[0]));

        // The three parameters that @bind-Value writes reach the control.
        var field = BoundField.Last!;
        Assert.Equal("dev@example.com", field.SeenValue);
        Assert.True(field.SeenCallback, "The control has no ValueChanged callback.");
        Assert.IsAssignableFrom<Expression<Func<string>>>(field.SeenExpression);

        var box = host.Children[1];
        Assert.Equal("input", box.Tag);
        Assert.Equal("dev@example.com", box.Attributes["value"]);

        // Typing reaches the control, and the control tells the page, through the
        // same callback that @bind-Value writes.
        box.Input("ada@pearlve.dev");

        Assert.Equal("Email: ada@pearlve.dev", TextOf(host.Children[0]));

        box.Input("ada@example.com");
        Assert.Equal("Email: ada@example.com", TextOf(host.Children[0]));

        // And the other way: a value the page sets reaches the box again.
        var button = host.Children[2];
        Assert.Equal("button", button.Tag);

        button.ClickAt(4, 4);

        Assert.Equal("Email: dev@example.com", TextOf(host.Children[0]));
        Assert.Equal("dev@example.com", box.Attributes["value"]);
        Assert.Equal("dev@example.com", BoundField.Last!.SeenValue);

        renderer.Unmount();
    }

    [Fact]
    public void TheWholeSitePageMountsWithoutAFault()
    {
        var page = new MaterialRazorSite.Site();
        var renderer = Mount(page);
        var host = Host(renderer);

        // A fault during the load does not throw: the renderer reports it to the
        // page. So the messages are what the test reads.
        Assert.Empty(DomBackend.Messages);

        // The whole page, not the part built before a fault: the browser shows
        // 521 buttons and about 20,100 characters.
        var buttons = 0;
        foreach (var node in DomBackend.Created)
        {
            if (node.Tag == "button") buttons++;
        }

        Assert.True(buttons >= 500, "The page made " + buttons + " buttons.");
        Assert.NotEmpty(host.Children);

        renderer.Unmount();
    }

    [Fact]
    public void ANumberFieldTellsThePageOnATypedNumber()
    {
        var page = new Seats();
        var renderer = Mount(page);
        var host = Host(renderer);

        var box = Find(host, "input")!;
        Assert.Equal("3", box.Attributes["value"]);
        Assert.Equal("Seats: 3", TextOf(host.Children[1]));

        // One keystroke is enough: the page hears the number with no change
        // event, so a box that already holds the number typed is not stale.
        box.Input("12");
        Assert.Equal("Seats: 12", TextOf(host.Children[1]));

        // The limits of the field still hold.
        box.Input("0");
        Assert.Equal("Seats: 1", TextOf(host.Children[1]));

        renderer.Unmount();
    }

    [Fact]
    public void ACheckBoxGivesThePageABool()
    {
        var page = new Checks();
        var renderer = Mount(page);
        var host = Host(renderer);

        // A box of text still gives its text.
        var text = host.Children[0];
        Assert.Equal("text", text.Attributes["type"]);

        text.Input("hi");
        Assert.Equal("Value: text hi", TextOf(host.Children[2]));

        // A check gives a bool, as Blazor does, not the text "true".
        var box = host.Children[1];
        Assert.Equal("checkbox", box.Attributes["type"]);

        box.Check(true);
        Assert.Equal("Value: bool True", TextOf(host.Children[2]));

        box.Check(false);
        Assert.Equal("Value: bool False", TextOf(host.Children[2]));

        renderer.Unmount();
    }

    [Fact]
    public void TabsFollowAPageThatMovesThemAfterAUserPick()
    {
        var page = new Tabbed();
        var renderer = Mount(page);
        var host = Host(renderer);

        var bar = FindByClass(host, "md-tabs__bar")!;

        Assert.Equal("true", bar.Children[0].Attributes["aria-selected"]);

        // The user moves to the second tab.
        bar.Children[1].Click();
        Assert.True(page.Echo == 1, "echo=" + page.Echo + " sel=" + bar.Children[1].Attributes.GetValueOrDefault("aria-selected"));
        Assert.Equal("true", bar.Children[1].Attributes["aria-selected"]);

        // A paint that names no new SelectedIndex keeps the tab the user chose.
        page.Ping();
        Assert.Equal("true", bar.Children[1].Attributes["aria-selected"]);

        // A SelectedIndex the page names again is news, and the tabs follow it.
        page.Rewind();
        Assert.Equal("true", bar.Children[0].Attributes["aria-selected"]);

        renderer.Unmount();
    }

    [Fact]
    public void PaginationFollowsAPageThatMovesItAfterAUserPick()
    {
        var page = new Pager();
        var renderer = Mount(page);
        var host = Host(renderer);

        // The bar holds the previous button, three page numbers, and the next.
        var bar = host.Children[0];
        Assert.Equal("page", bar.Children[1].Attributes["aria-current"]);

        bar.Children[3].Click();
        Assert.Equal("page", bar.Children[3].Attributes["aria-current"]);

        page.Rewind();
        Assert.Equal("page", bar.Children[1].Attributes["aria-current"]);

        renderer.Unmount();
    }

    [Fact]
    public void AStepperFollowsAPageThatMovesItAfterAUserPick()
    {
        var page = new Walk();
        var renderer = Mount(page);
        var host = Host(renderer);

        var steps = host.Children[0];
        Assert.True(steps.Children[0].HasClass("md-stepper__item--active"));

        steps.Children[1].Children[0].Click();
        Assert.True(steps.Children[1].HasClass("md-stepper__item--active"));

        page.Rewind();
        Assert.True(steps.Children[0].HasClass("md-stepper__item--active"));

        renderer.Unmount();
    }

    [Fact]
    public void ATextFieldPointsItsInputAtTheError()
    {
        var page = new ErrorField();
        var renderer = Mount(page);
        var host = Host(renderer);

        // The input names the error span, so a reader hears it on the field.
        var box = Find(host, "input")!;
        var describedBy = box.Attributes["aria-describedby"];
        Assert.False(string.IsNullOrEmpty(describedBy));

        var error = FindByClass(host, "md-field__support")!;
        Assert.Equal(describedBy, error.Attributes["id"]);
        Assert.Equal("polite", error.Attributes["aria-live"]);

        renderer.Unmount();
    }

    [Fact]
    public void ADatePickerPointsItsInputAtTheError()
    {
        var page = new DateErrorField();
        var renderer = Mount(page);
        var host = Host(renderer);

        var box = Find(host, "input")!;
        var describedBy = box.Attributes["aria-describedby"];
        Assert.False(string.IsNullOrEmpty(describedBy));
        Assert.Equal("true", box.Attributes["aria-invalid"]);

        var error = FindByClass(host, "md-field__support--error")!;
        Assert.Equal(describedBy, error.Attributes["id"]);
        Assert.Equal("polite", error.Attributes["aria-live"]);

        renderer.Unmount();
    }

    [Fact]
    public void AOtpFieldTakesOneDigitPerBoxAndMovesOn()
    {
        var page = new OtpPage();
        var renderer = Mount(page);
        var host = Host(renderer);
        var boxes = FindByClass(host, "md-otp__boxes")!;
        var cells = boxes.Children.Where(child => child.Tag == "input").ToList();
        Assert.Equal(4, cells.Count);

        cells[0].Input("1");
        Assert.Equal("1", cells[0].Attributes["value"]);
        Assert.True(cells[1].FocusCount > 0);

        // A pasted code spreads across the boxes from the box that took it.
        cells[0].Input("1234");
        Assert.Equal(new[] { "1", "2", "3", "4" }, cells.Select(cell => cell.Attributes["value"]).ToArray());
        Assert.Equal("1", cells[0].Value);
        Assert.True(cells[3].FocusCount > 0);

        renderer.Unmount();
    }

    [Fact]
    public void AOtpFieldKeepsTheBoolErrorAndShowsErrorText()
    {
        var page = new OtpErrorPage();
        var renderer = Mount(page);
        var host = Host(renderer);
        var root = FindByClass(host, "md-otp")!;
        var boxes = FindByClass(host, "md-otp__boxes")!;
        var cells = boxes.Children.Where(child => child.Tag == "input").ToList();

        // The old bool flag with a message marks the boxes and describes them.
        Assert.True(root.HasClass("md-otp--error"));
        Assert.Equal("true", root.Attributes["aria-invalid"]);
        foreach (var cell in cells) Assert.Equal("true", cell.Attributes["aria-invalid"]);
        var error = FindByClass(host, "md-otp__support--error")!;
        Assert.Equal("Bad code", TextOf(error));
        Assert.Equal(error.Attributes["id"], root.Attributes["aria-describedby"]);
        foreach (var cell in cells) Assert.Equal(error.Attributes["id"], cell.Attributes["aria-describedby"]);

        // The old bool flag with no message still marks the boxes invalid.
        page.Message = null;
        page.Redraw();
        Assert.True(root.HasClass("md-otp--error"));
        Assert.Equal("true", root.Attributes["aria-invalid"]);
        foreach (var cell in cells) Assert.Equal("true", cell.Attributes["aria-invalid"]);
        Assert.Null(FindByClass(host, "md-otp__support--error"));
        Assert.False(root.Attributes.ContainsKey("aria-describedby"));

        // The new error text shows the same error state.
        page.Error = false;
        page.ErrorText = "Bad code";
        page.Redraw();
        Assert.True(root.HasClass("md-otp--error"));
        Assert.Equal("true", root.Attributes["aria-invalid"]);
        foreach (var cell in cells) Assert.Equal("true", cell.Attributes["aria-invalid"]);
        error = FindByClass(host, "md-otp__support--error")!;
        Assert.Equal("Bad code", TextOf(error));
        Assert.Equal(error.Attributes["id"], root.Attributes["aria-describedby"]);

        // Clearing the error removes the error state and the description.
        page.ErrorText = null;
        page.Redraw();
        Assert.False(root.HasClass("md-otp--error"));
        Assert.False(root.Attributes.ContainsKey("aria-invalid"));
        foreach (var cell in cells) Assert.False(cell.Attributes.ContainsKey("aria-invalid"));
        Assert.False(root.Attributes.ContainsKey("aria-describedby"));
        foreach (var cell in cells) Assert.False(cell.Attributes.ContainsKey("aria-describedby"));
        Assert.Null(FindByClass(host, "md-otp__support--error"));
        renderer.Unmount();
    }

    [Fact]
    public void ANumberFieldKeepsTheNumberTypedWhenThePageStaysSilent()
    {
        var page = new SilentNumber();
        var renderer = Mount(page);
        var host = Host(renderer);

        var box = Find(host, "input")!;
        Assert.Equal("3", box.Attributes["value"]);

        // The page never answers the typed number, so the field keeps it on the
        // next paint instead of clamping back to the value the page still holds.
        box.Input("12");
        Assert.Equal("12", box.Attributes["value"]);

        renderer.Unmount();
    }

    [Fact]
    public void ASelectFieldKeepsTheChoiceMadeWhenThePageStaysSilent()
    {
        var page = new Choice();
        var renderer = Mount(page);
        var host = Host(renderer);

        var box = Find(host, "select")!;
        Assert.Equal("Red", box.Attributes["value"]);

        box.Input("Green");
        Assert.Equal("Green", box.Attributes["value"]);

        renderer.Unmount();
    }

    [Fact]
    public void ATabsPairTheirIdsToTheirPanels()
    {
        var page = new Tabbed();
        var renderer = Mount(page);
        var host = Host(renderer);

        // The bar and the panels hold their own place; a whitespace node sits
        // between them, so a test reaches them by their class, not by index.
        var bar = FindByClass(host, "md-tabs__bar")!;
        var panels = FindByClass(host, "md-tabs__panels")!;

        // Each tab points at its panel, and each panel names its tab.
        Assert.Equal(panels.Children[0].Attributes["id"], bar.Children[0].Attributes["aria-controls"]);
        Assert.Equal(bar.Children[0].Attributes["id"], panels.Children[0].Attributes["aria-labelledby"]);
        Assert.Equal(panels.Children[1].Attributes["id"], bar.Children[1].Attributes["aria-controls"]);
        Assert.Equal(bar.Children[1].Attributes["id"], panels.Children[1].Attributes["aria-labelledby"]);

        renderer.Unmount();
    }

    [Fact]
    public void RazorTabsShowIconsBadgesAndDisabledTabs()
    {
        var page = new TabStyles();
        var renderer = Mount(page);
        var host = Host(renderer);

        var root = FindByClass(host, "md-tabs")!;
        Assert.True(root.HasClass("md-tabs--start"));
        Assert.True(root.HasClass("md-tabs--scrollable"));

        var bar = FindByClass(host, "md-tabs__bar")!;
        Assert.Equal("vertical", bar.Attributes["aria-orientation"]);
        Assert.NotNull(FindByClass(host, "md-tab__icon"));
        var badge = FindByClass(host, "md-tab__badge")!;
        Assert.Equal("3", TextOf(badge));

        // The second tab is disabled: a click on it picks nothing.
        var second = bar.Children[1];
        Assert.True(second.HasClass("md-tab--disabled"));
        Assert.Equal("true", second.Attributes["aria-disabled"]);
        Assert.Equal("-1", second.Attributes["tabindex"]);
        second.Click();
        Assert.Equal("true", bar.Children[0].Attributes["aria-selected"]);
        Assert.False(page.Picked);

        // A click on the third tab picks it and shows its panel only.
        var panels = FindByClass(host, "md-tabs__panels")!;
        Assert.Empty(panels.Children[1].Children);
        bar.Children[2].Click();
        Assert.True(page.Picked);
        Assert.Equal("true", bar.Children[2].Attributes["aria-selected"]);
        Assert.Equal("0", bar.Children[2].Attributes["tabindex"]);
        Assert.Contains(panels.Children[2].Children, child => child.Tag == "span" && TextOf(child) == "Three");
        Assert.DoesNotContain(panels.Children[0].Children, child => child.Tag == "span");

        renderer.Unmount();
    }

    [Fact]
    public void ATooltipKeepsItsTextForAReader()
    {
        var page = new Toptip();
        var renderer = Mount(page);
        var host = Host(renderer);

        var wrap = host.Children[0];
        var description = wrap.Children[0];

        // The text of the tip lives in the description, as the renderer keeps it.
        Assert.Equal("More", TextOf(description));
        Assert.Equal("hidden", description.Attributes["hidden"]);
        Assert.Equal(description.Attributes["id"], wrap.Attributes["aria-describedby"]);

        renderer.Unmount();
    }

    [Fact]
    public void AChartNamesItsNumbersToAReader()
    {
        var page = new Charted();
        var renderer = Mount(page);
        var host = Host(renderer);

        var plot = FindByClass(host, "md-chart__plot");
        Assert.NotNull(plot);
        Assert.Equal("Requests. Values: 12, 18, 9", plot!.Attributes["aria-label"]);

        renderer.Unmount();
    }

    [Fact]
    public void ARepaintOfTheSameNumbersDoesNoWorkOnThePlot()
    {
        var page = new Charted();
        var renderer = Mount(page);
        var host = Host(renderer);

        var plot = FindByClass(host, "md-chart__plot");
        Assert.NotNull(plot);

        // The writes the plot took when it first drew, and the picture it holds.
        var writes = plot!.Writes;
        var picture = plot!.Children[0];
        var pictureWrites = picture.Writes;
        var pictureHtml = picture.Html;

        page.Ping();

        // The repaint names the same numbers, so the control skips the rebuild of
        // the picture and the renderer skips the writes that name what is already
        // there: the plot takes no new write, and the picture stays as it was.
        Assert.Equal(writes, plot!.Writes);
        Assert.Same(picture, plot!.Children[0]);
        Assert.Equal(pictureWrites, picture.Writes);
        Assert.Equal(pictureHtml, picture.Html);

        renderer.Unmount();
    }

    private static FrameRenderer Mount(ComponentBase page)
    {
        DomBackend.Created.Clear();
        DomBackend.Messages.Clear();
        var renderer = new FrameRenderer(page, Dom.Div());
        renderer.Mount("#app");
        return renderer;
    }

    private static FakeElement Host(FrameRenderer renderer)
    {
        // The host is the first node the renderer made.
        return DomBackend.Created[0];
    }

    private static string TextOf(FakeElement element)
    {
        if (element.Children.Count == 0) return element.Text;

        var text = string.Empty;
        foreach (var child in element.Children) text += TextOf(child);
        return text;
    }

    /// <summary>The first element of one tag, so a test can reach into a control.</summary>
    private static FakeElement? Find(FakeElement root, string tag)
    {
        if (root.Tag == tag) return root;

        foreach (var child in root.Children)
        {
            var found = Find(child, tag);
            if (found is not null) return found;
        }

        return null;
    }

    /// <summary>The first element with one class, so a test can reach a plot.</summary>
    private static FakeElement? FindByClass(FakeElement root, string css)
    {
        if (root.HasClass(css)) return root;

        foreach (var child in root.Children)
        {
            var found = FindByClass(child, css);
            if (found is not null) return found;
        }

        return null;
    }

    /// <summary>A page with the number field of the site, and a line that speaks.</summary>
    private sealed class Seats : ComponentBase
    {
        public double Value = 3;

        private string _spoken = "Seats: 3";

        protected override void BuildRenderTree(RenderTreeBuilder builder)
        {
            builder.OpenComponent<NumberField>(0);
            builder.AddComponentParameter(1, "Label", "Seats");
            builder.AddComponentParameter(2, "Min", 1.0);
            builder.AddComponentParameter(3, "Max", 50.0);
            builder.AddComponentParameter(4, "Value", Value);
            builder.AddComponentParameter(5, "ValueChanged", EventCallback.Factory.Create<double>(this, Set));
            builder.CloseComponent();

            builder.OpenElement(6, "p");
            builder.AddContent(7, _spoken);
            builder.CloseElement();
        }

        private void Set(double value)
        {
            Value = value;
            _spoken = "Seats: " + (int)value;
        }
    }

    /// <summary>A page with a text field that holds an error.</summary>
    private sealed class ErrorField : ComponentBase
    {
        protected override void BuildRenderTree(RenderTreeBuilder builder)
        {
            builder.OpenComponent<TextField>(0);
            builder.AddComponentParameter(1, "Label", "Name");
            builder.AddComponentParameter(2, "Error", "bad");
            builder.CloseComponent();
        }
    }

    /// <summary>A page with a date field that holds an error.</summary>
    private sealed class DateErrorField : ComponentBase
    {
        protected override void BuildRenderTree(RenderTreeBuilder builder)
        {
            builder.OpenComponent<DatePicker>(0);
            builder.AddComponentParameter(1, "Label", "Date");
            builder.AddComponentParameter(2, "Error", "bad");
            builder.CloseComponent();
        }
    }

    /// <summary>A page with a one-time code field.</summary>
    private sealed class OtpPage : ComponentBase
    {
        protected override void BuildRenderTree(RenderTreeBuilder builder)
        {
            builder.OpenComponent<OtpField>(0);
            builder.AddComponentParameter(1, "Label", "Code");
            builder.AddComponentParameter(2, "Length", 4);
            builder.CloseComponent();
        }
    }

    /// <summary>A page with the old bool error flag and the new error text.</summary>
    private sealed class OtpErrorPage : ComponentBase
    {
        public bool Error { get; set; } = true;

        public string? ErrorText { get; set; }

        public string? Message { get; set; } = "Bad code";

        public void Redraw() => StateHasChanged();

        protected override void BuildRenderTree(RenderTreeBuilder builder)
        {
            builder.OpenComponent<OtpField>(0);
            builder.AddComponentParameter(1, "Label", "Code");
            builder.AddComponentParameter(2, "Length", 4);
            builder.AddComponentParameter(3, "Error", Error);
            builder.AddComponentParameter(4, "ErrorText", ErrorText);
            builder.AddComponentParameter(5, "Message", Message);
            builder.CloseComponent();
        }
    }

    /// <summary>A page with a box of text, a check box, and a line that speaks.</summary>
    private sealed class Checks : ComponentBase
    {
        private bool _on;
        private string _spoken = "Value: none";

        protected override void BuildRenderTree(RenderTreeBuilder builder)
        {
            builder.OpenElement(0, "input");
            builder.AddAttribute(1, "type", "text");
            builder.AddAttribute(2, "onchange", EventCallback.Factory.Create<ChangeEventArgs>(this, Changed));
            builder.CloseElement();

            builder.OpenElement(3, "input");
            builder.AddAttribute(4, "type", "checkbox");
            builder.AddAttribute(5, "checked", _on);
            builder.AddAttribute(6, "onchange", EventCallback.Factory.Create<ChangeEventArgs>(this, Changed));
            builder.CloseElement();

            builder.OpenElement(7, "p");
            builder.AddContent(8, _spoken);
            builder.CloseElement();
        }

        private void Changed(ChangeEventArgs args)
        {
            _spoken = args.Value is bool flag ? "Value: bool " + flag : "Value: text " + args.Value;
        }
    }

    /// <summary>A page that holds an element with @ref and reads its DOM node.</summary>
    private sealed class RefPage : ComponentBase
    {
        private ElementReference _note;

        public DomNode Node() => _note.Node();

        public string Read()
        {
            var node = _note.Node();
            node.SetAttr("data-read", "true");
            return node.HasClass("md-note") ? "read" : "missing";
        }

        protected override void BuildRenderTree(RenderTreeBuilder builder)
        {
            builder.OpenElement(0, "p");
            builder.AddAttribute(1, "class", "md-note");
            builder.AddElementReferenceCapture(2, value => _note = value);
            builder.AddContent(3, "Hello");
            builder.CloseElement();
        }
    }

    /// <summary>A page with the shape a real control has.</summary>
    private sealed class Counter : ComponentBase
    {
        private int _count;

        public bool Show { get; set; } = true;

        public bool Quiet { get; set; }

        public string Label { get; set; } = string.Empty;

        public void Redraw() => StateHasChanged();

        protected override bool ShouldRender() => !Quiet;

        protected override void BuildRenderTree(RenderTreeBuilder builder)
        {
            if (Show)
            {
                builder.OpenElement(0, "h1");
                builder.AddContent(1, "Real renderer");
                builder.CloseElement();
            }

            builder.OpenElement(2, "p");
            builder.AddContent(3, "Count: ");
            builder.AddContent(4, _count);
            builder.CloseElement();

            Action add = () => _count++;

            builder.OpenElement(5, "button");
            if (Label.Length > 0) builder.AddAttribute(6, "class", Label);
            builder.AddAttribute(7, "onclick", add);
            builder.AddContent(8, "Add");
            builder.CloseElement();
        }
    }

    /// <summary>A page that holds one control in a box and one at its top.</summary>
    private sealed class Panel : ComponentBase
    {
        protected override void BuildRenderTree(RenderTreeBuilder builder)
        {
            builder.OpenElement(0, "h1");
            builder.AddContent(1, "Panel");
            builder.CloseElement();

            builder.OpenElement(2, "section");
            builder.OpenComponent<Child>(3);
            builder.AddComponentParameter(4, "Text", "One");
            builder.CloseComponent();
            builder.CloseElement();

            builder.OpenComponent<Child>(5);
            builder.AddComponentParameter(6, "Text", "Two");
            builder.CloseComponent();
        }
    }

    /// <summary>A control that holds a count of its own and paints on a click.</summary>
    private sealed class Child : ComponentBase
    {
        private int _count;

        [Parameter]
        public string Text { get; set; } = string.Empty;

        protected override void BuildRenderTree(RenderTreeBuilder builder)
        {
            Action add = () => _count++;

            builder.OpenElement(0, "p");
            builder.AddAttribute(1, "onclick", add);
            builder.AddContent(2, Text + ": " + _count);
            if (_count > 0)
            {
                builder.OpenElement(3, "span");
                builder.AddContent(4, "!");
                builder.CloseElement();
            }

            builder.CloseElement();
        }
    }

    /// <summary>A page with a field it binds with <c>@bind-Value</c>, as the site does.</summary>
    private sealed class SignIn : ComponentBase
    {
        public string Email = "dev@example.com";

        protected override void BuildRenderTree(RenderTreeBuilder builder)
        {
            builder.OpenElement(0, "p");
            builder.AddContent(1, "Email: " + Email);
            builder.CloseElement();

            // The frames @bind-Value writes: the value, the callback that takes the
            // new value, and the property the value binds to.
            builder.OpenComponent<BoundField>(2);
            builder.AddComponentParameter(3, "Value", Email);
            builder.AddComponentParameter(4, "ValueChanged", EventCallback.Factory.Create<string>(this, Set));
            builder.AddComponentParameter(5, "ValueExpression",
                Expression.Lambda<Func<string>>(Expression.Field(Expression.Constant(this), nameof(Email))));
            builder.CloseComponent();

            builder.OpenElement(6, "button");
            builder.AddAttribute(7, "onclick", EventCallback.Factory.Create<MouseEventArgs>(this, Reset));
            builder.AddContent(8, "Reset");
            builder.CloseElement();
        }

        private void Set(string value) => Email = value;

        private void Reset(MouseEventArgs args) => Email = "dev@example.com";
    }

    /// <summary>The site's text field: the parameters it takes, and a box that binds.</summary>
    private sealed class BoundField : ComponentBase
    {
        [Parameter] public string? Value { get; set; }

        [Parameter] public EventCallback<string> ValueChanged { get; set; }

        [Parameter] public object? ValueExpression { get; set; }

        /// <summary>The last field a page made, so a test can read what it took.</summary>
        public static BoundField? Last;

        public string? SeenValue;
        public bool SeenCallback;
        public object? SeenExpression;

        private string _text = string.Empty;

        protected override void OnParametersSet()
        {
            _text = Value ?? string.Empty;

            Last = this;
            SeenValue = Value;
            SeenCallback = ValueChanged.HasDelegate;
            SeenExpression = ValueExpression;
        }

        protected override void BuildRenderTree(RenderTreeBuilder builder)
        {
            builder.OpenElement(0, "input");
            builder.AddAttribute(1, "value", _text);
            builder.AddAttribute(2, "onchange", EventCallback.Factory.CreateBinder(this, Typed, _text));
            builder.SetUpdatesAttributeName("value");
            builder.CloseElement();
        }

        private void Typed(string value)
        {
            _text = value;
            _ = ValueChanged.InvokeAsync(value);
        }
    }

    /// <summary>A page with a box that binds, as <c>@bind</c> writes it.</summary>
    private sealed class Binding : ComponentBase
    {
        private string _name = string.Empty;

        protected override void BuildRenderTree(RenderTreeBuilder builder)
        {
            builder.OpenElement(0, "p");
            builder.AddContent(1, "Name: " + (_name.Length == 0 ? "-" : _name));
            builder.CloseElement();

            // The frames that @bind makes: the value, a change handler that reads
            // the box, and the note that the handler updates the value.
            builder.OpenElement(2, "input");
            builder.AddAttribute(3, "value", _name);
            builder.AddAttribute(4, "onchange", EventCallback.Factory.CreateBinder(this, SetName, _name));
            builder.SetUpdatesAttributeName("value");
            builder.CloseElement();
        }

        private void SetName(string value) => _name = value;
    }

    /// <summary>The arguments that one control passes with a toggle, of its own type.</summary>
    private sealed class Opened : EventArgs
    {
        public bool Open { get; set; }
    }

    /// <summary>A page with a details element that reads the state of a toggle.</summary>
    private sealed class Details : ComponentBase
    {
        private bool _open;

        protected override void BuildRenderTree(RenderTreeBuilder builder)
        {
            builder.OpenElement(0, "p");
            builder.AddContent(1, "Open: " + (_open ? "yes" : "no"));
            builder.CloseElement();

            builder.OpenElement(2, "details");
            builder.AddAttribute(3, "ontoggle", EventCallback.Factory.Create<EventArgs>(this, Toggled));
            builder.CloseElement();
        }

        private void Toggled(EventArgs args) => _open = ((Opened)args).Open;
    }

    /// <summary>A page that hands a control its own attributes.</summary>
    private sealed class Spreading : ComponentBase
    {
        protected override void BuildRenderTree(RenderTreeBuilder builder)
        {
            var attributes = new Dictionary<string, object>
            {
                ["class"] = "extra",
                ["data-id"] = 7,
                ["aria-label"] = "Open",
                ["disabled"] = true,
                ["hidden"] = false,
            };

            builder.OpenComponent<SpreadButton>(0);
            builder.AddMultipleAttributes(1, attributes);
            builder.AddComponentParameter(2, "SpreadFirst", true);
            builder.CloseComponent();

            builder.OpenComponent<SpreadButton>(3);
            builder.AddMultipleAttributes(4, attributes);
            builder.CloseComponent();
        }
    }

    /// <summary>A control that spreads the attributes it is given, as a .razor one does.</summary>
    private sealed class SpreadButton : ComponentBase
    {
        [Parameter(CaptureUnmatchedValues = true)]
        public IReadOnlyDictionary<string, object>? Attributes { get; set; }

        /// <summary>True when the spread comes before the class of the control.</summary>
        [Parameter]
        public bool SpreadFirst { get; set; }

        protected override void BuildRenderTree(RenderTreeBuilder builder)
        {
            builder.OpenElement(0, "button");

            if (SpreadFirst)
            {
                builder.AddMultipleAttributes(1, Attributes);
                builder.AddAttribute(2, "class", "md-button");
            }
            else
            {
                builder.AddAttribute(1, "class", "md-button");
                builder.AddMultipleAttributes(2, Attributes);
            }

            builder.AddContent(3, "Label");
            builder.CloseElement();
        }
    }

    /// <summary>A page that reads what a box holds.</summary>
    private sealed class Typing : ComponentBase
    {
        private string _typed = "-";

        protected override void BuildRenderTree(RenderTreeBuilder builder)
        {
            builder.OpenElement(0, "p");
            builder.AddContent(1, "Typed: " + _typed);
            builder.CloseElement();

            builder.OpenComponent<Field>(2);
            builder.AddComponentParameter(3, "OnInput", EventCallback.Factory.Create<ChangeEventArgs>(this, Typed));
            builder.CloseComponent();
        }

        private void Typed(ChangeEventArgs args) => _typed = args.Value?.ToString() ?? string.Empty;
    }

    /// <summary>A control whose own markup listens for the input of a box.</summary>
    private sealed class Field : ComponentBase
    {
        [Parameter]
        public EventCallback<ChangeEventArgs> OnInput { get; set; }

        protected override void BuildRenderTree(RenderTreeBuilder builder)
        {
            builder.OpenElement(0, "input");
            builder.AddAttribute(1, "oninput", EventCallback.Factory.Create<ChangeEventArgs>(this, Changed));
            builder.CloseElement();
        }

        private Task Changed(ChangeEventArgs args) => OnInput.InvokeAsync(args);
    }

    /// <summary>A page that reads where a click happened.</summary>
    private sealed class Reader : ComponentBase
    {
        private double _x;
        private double _y;
        private bool _seen;

        protected override void BuildRenderTree(RenderTreeBuilder builder)
        {
            builder.OpenElement(0, "p");
            builder.AddContent(1, _seen ? "At: " + _x + ", " + _y : "At: -, -");
            builder.CloseElement();

            builder.OpenComponent<Spot>(2);
            builder.AddComponentParameter(3, "OnClick", EventCallback.Factory.Create<MouseEventArgs>(this, Pressed));
            builder.CloseComponent();
        }

        private void Pressed(MouseEventArgs args)
        {
            _x = args.ClientX;
            _y = args.ClientY;
            _seen = true;
        }
    }

    /// <summary>A control whose own markup reports a click with its arguments.</summary>
    private sealed class Spot : ComponentBase
    {
        [Parameter]
        public EventCallback<MouseEventArgs> OnClick { get; set; }

        protected override void BuildRenderTree(RenderTreeBuilder builder)
        {
            builder.OpenElement(0, "button");
            builder.AddAttribute(1, "onclick", EventCallback.Factory.Create<MouseEventArgs>(this, Clicked));
            builder.AddContent(2, "Press");
            builder.CloseElement();
        }

        private Task Clicked(MouseEventArgs args) => OnClick.InvokeAsync(args);
    }

    /// <summary>A page that counts the clicks a control reports to it.</summary>
    private sealed class Tally : ComponentBase
    {
        private int _presses;

        protected override void BuildRenderTree(RenderTreeBuilder builder)
        {
            builder.OpenElement(0, "p");
            builder.AddContent(1, "Presses: " + _presses);
            builder.CloseElement();

            builder.OpenComponent<Press>(2);
            builder.AddComponentParameter(3, "OnClick", EventCallback.Factory.Create<PressArgs>(this, Pressed));
            builder.CloseComponent();
        }

        private void Pressed(PressArgs args) => _presses++;
    }

    /// <summary>A control whose own markup listens for a click, as a .razor one does.</summary>
    private sealed class Press : ComponentBase
    {
        [Parameter]
        public EventCallback<PressArgs> OnClick { get; set; }

        protected override void BuildRenderTree(RenderTreeBuilder builder)
        {
            // The Razor compiler writes this call for @onclick="Clicked".
            builder.OpenElement(0, "button");
            builder.AddAttribute(1, "onclick", EventCallback.Factory.Create<PressArgs>(this, Clicked));
            builder.AddContent(2, "Press");
            builder.CloseElement();
        }

        private Task Clicked(PressArgs args) => OnClick.InvokeAsync(args);
    }

    /// <summary>The arguments that one control passes with its click.</summary>
    private sealed class PressArgs
    {
    }

    /// <summary>A page that gives a control its own children, and adds one.</summary>
    private sealed class Listing : ComponentBase
    {
        private int _count = 2;

        public void Toggle() => _count = _count == 2 ? 3 : 2;

        protected override void BuildRenderTree(RenderTreeBuilder builder)
        {
            builder.OpenComponent<Group>(0);
            builder.AddComponentParameter(1, "OnMore", EventCallback.Factory.Create(this, Toggle));
            builder.AddComponentParameter(2, "ChildContent", (RenderFragment)(inner =>
            {
                for (var i = 0; i < _count; i++)
                {
                    inner.OpenElement(3 + i * 2, "span");
                    inner.AddContent(4 + i * 2, i.ToString());
                    inner.CloseElement();
                }
            }));
            builder.CloseComponent();
        }
    }

    /// <summary>A control that shows its own button, then the children it is given.</summary>
    private sealed class Group : ComponentBase
    {
        [Parameter]
        public EventCallback OnMore { get; set; }

        [Parameter]
        public RenderFragment? ChildContent { get; set; }

        protected override void BuildRenderTree(RenderTreeBuilder builder)
        {
            builder.OpenElement(0, "div");
            builder.OpenElement(1, "button");
            builder.AddAttribute(2, "onclick", OnMore);
            builder.AddContent(3, "More");
            builder.CloseElement();
            builder.AddContent(4, ChildContent);
            builder.CloseElement();
        }
    }

    /// <summary>A page with the tab bar, and two buttons that move it.</summary>
    private sealed class Tabbed : ComponentBase
    {
        private int _index;
        private int _pings;

        public int Echo;

        public void Ping()
        {
            _pings++;
            StateHasChanged();
        }

        public void Rewind()
        {
            _index = 0;
            StateHasChanged();
        }

        protected override void BuildRenderTree(RenderTreeBuilder builder)
        {
            builder.OpenComponent<Tabs>(0);
            builder.AddComponentParameter(1, "Labels", new string[] { "One", "Two" });
            builder.AddComponentParameter(2, "Panels", new RenderFragment[]
            {
                inner =>
                {
                    inner.OpenElement(0, "span");
                    inner.AddContent(1, "One");
                    inner.CloseElement();
                },
                inner =>
                {
                    inner.OpenElement(0, "span");
                    inner.AddContent(1, "Two");
                    inner.CloseElement();
                },
            });
            builder.AddComponentParameter(3, "SelectedIndex", _index);
            builder.AddComponentParameter(4, "SelectedIndexChanged", EventCallback.Factory.Create<int>(this, index => { _index = index; Echo = index; }));
            builder.CloseComponent();

            builder.OpenElement(5, "p");
            builder.AddContent(6, "Pings: " + _pings + " Index: " + _index);
            builder.CloseElement();
        }
    }

    /// <summary>A page that uses the MudBlazor-like tab options.</summary>
    private sealed class TabStyles : ComponentBase
    {
        public bool Picked;

        protected override void BuildRenderTree(RenderTreeBuilder builder)
        {
            builder.OpenComponent<Tabs>(0);
            builder.AddComponentParameter(1, "Labels", new string[] { "One", "Two", "Three" });
            builder.AddComponentParameter(2, "Panels", new RenderFragment[]
            {
                inner =>
                {
                    inner.OpenElement(0, "span");
                    inner.AddContent(1, "One");
                    inner.CloseElement();
                },
                inner =>
                {
                    inner.OpenElement(0, "span");
                    inner.AddContent(1, "Two");
                    inner.CloseElement();
                },
                inner =>
                {
                    inner.OpenElement(0, "span");
                    inner.AddContent(1, "Three");
                    inner.CloseElement();
                },
            });
            builder.AddComponentParameter(3, "Icons", new MarkupString?[] { new MarkupString("<svg viewBox=\"0 0 24 24\"></svg>"), null, null });
            builder.AddComponentParameter(4, "Badges", new string?[] { "3", null, null });
            builder.AddComponentParameter(5, "DisabledTabs", new bool[] { false, true, false });
            builder.AddComponentParameter(6, "Position", TabPosition.Start);
            builder.AddComponentParameter(7, "Scrollable", true);
            builder.AddComponentParameter(8, "SelectedIndexChanged", EventCallback.Factory.Create<int>(this, index => Picked = true));
            builder.CloseComponent();
        }
    }

    /// <summary>A page with the pagination bar and a button that rewinds it.</summary>
    private sealed class Pager : ComponentBase
    {
        private int _current = 1;

        public void Rewind()
        {
            _current = 1;
            StateHasChanged();
        }

        protected override void BuildRenderTree(RenderTreeBuilder builder)
        {
            builder.OpenComponent<Pagination>(0);
            builder.AddComponentParameter(1, "Pages", 3);
            builder.AddComponentParameter(2, "Current", _current);
            builder.AddComponentParameter(3, "CurrentChanged", EventCallback.Factory.Create<int>(this, value => _current = value));
            builder.CloseComponent();
        }
    }

    /// <summary>A page with the stepper and a button that rewinds it.</summary>
    private sealed class Walk : ComponentBase
    {
        private int _active;

        public void Rewind()
        {
            _active = 0;
            StateHasChanged();
        }

        protected override void BuildRenderTree(RenderTreeBuilder builder)
        {
            builder.OpenComponent<Stepper>(0);
            builder.AddComponentParameter(1, "Steps", new string[] { "Start", "End" });
            builder.AddComponentParameter(2, "Active", _active);
            builder.AddComponentParameter(3, "StepChanged", EventCallback.Factory.Create<int>(this, value => _active = value));
            builder.CloseComponent();
        }
    }

    /// <summary>A page with a number field whose value the page never takes back.</summary>
    private sealed class SilentNumber : ComponentBase
    {
        protected override void BuildRenderTree(RenderTreeBuilder builder)
        {
            builder.OpenComponent<NumberField>(0);
            builder.AddComponentParameter(1, "Label", "Seats");
            builder.AddComponentParameter(2, "Value", 3.0);
            builder.CloseComponent();
        }
    }

    /// <summary>A page with a select whose choice the page never takes back.</summary>
    private sealed class Choice : ComponentBase
    {
        protected override void BuildRenderTree(RenderTreeBuilder builder)
        {
            builder.OpenComponent<SelectField>(0);
            builder.AddComponentParameter(1, "Label", "Color");
            builder.AddComponentParameter(2, "Options", new string[] { "Red", "Green" });
            builder.AddComponentParameter(3, "Selected", "Red");
            builder.CloseComponent();
        }
    }

    /// <summary>A page with a tip over a button.</summary>
    private sealed class Toptip : ComponentBase
    {
        protected override void BuildRenderTree(RenderTreeBuilder builder)
        {
            builder.OpenComponent<Tooltip>(0);
            builder.AddComponentParameter(1, "Text", "More");
            builder.AddComponentParameter(2, "ChildContent", (RenderFragment)(inner =>
            {
                inner.OpenElement(0, "button");
                inner.AddContent(1, "Info");
                inner.CloseElement();
            }));
            builder.CloseComponent();
        }
    }

    /// <summary>A page with a chart of numbers.</summary>
    private sealed class Charted : ComponentBase
    {
        /// <summary>Paints the page again, naming the same numbers.</summary>
        public void Ping() => StateHasChanged();

        protected override void BuildRenderTree(RenderTreeBuilder builder)
        {
            builder.OpenComponent<Chart>(0);
            builder.AddComponentParameter(1, "Values", new double[] { 12, 18, 9 });
            builder.AddComponentParameter(2, "Label", "Requests");
            builder.CloseComponent();
        }
    }

    /// <summary>A list with a key on each row, so a new order moves the rows.</summary>
    private sealed class Keyed : ComponentBase
    {
        public bool Reverse { get; set; }

        public void Redraw() => StateHasChanged();

        protected override void BuildRenderTree(RenderTreeBuilder builder)
        {
            builder.OpenElement(0, "ul");

            var items = Reverse ? new[] { "c", "b", "a" } : new[] { "a", "b", "c" };
            var sequence = 1;

            foreach (var item in items)
            {
                builder.OpenElement(sequence, "li");
                builder.SetKey(item);
                builder.AddContent(sequence + 1, item);
                builder.CloseElement();
                sequence += 2;
            }

            builder.CloseElement();
        }
    }
}
