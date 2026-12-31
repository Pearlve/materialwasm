using System.Linq;
using MaterialWasm;

namespace MaterialTests;

/// <summary>
/// The ARIA state of the popup controls: menu and popover triggers, the split
/// button toggle, the speed dial after an outside close, and the single-select
/// cleanup when a field turns into a multi-select combobox.
/// </summary>
[Collection("session")]
public sealed class PopupAriaTests
{
    private static FakeElement Element(DomNode node) => (FakeElement)node.Handle;

    [Fact]
    public void AMenuMarksItsTriggerAsAMenuButton()
    {
        var trigger = new Button("Options");
        _ = new Menu(trigger.Root);

        var element = Element(trigger.Root);
        Assert.Equal("menu", element.Attributes["aria-haspopup"]);
        Assert.Equal("false", element.Attributes["aria-expanded"]);
    }

    [Fact]
    public void ASplitButtonMenuMarksItsToggle()
    {
        var split = new SplitButton("Deploy");
        var root = Element(split.Root);
        var toggle = root.Children[1].Children[0];

        Assert.Equal("menu", toggle.Attributes["aria-haspopup"]);
        Assert.Equal("false", toggle.Attributes["aria-expanded"]);
    }

    [Fact]
    public void APopoverMarksItsAnchorAndTracksProgrammaticOpen()
    {
        var anchor = new Button("Details");
        var popover = new Popover(anchor.Root, Dom.Paragraph("md-text", "Panel"));
        var node = Element(anchor.Root);

        Assert.Equal("false", node.Attributes["aria-expanded"]);
        Assert.False(node.Attributes.ContainsKey("aria-haspopup"));

        popover.Open();
        Assert.Equal("true", node.Attributes["aria-expanded"]);
    }

    [Fact]
    public void ASpeedDialCloseEventUpdatesItsAriaStateAndNextToggle()
    {
        var dial = new SpeedDial();
        var root = Element(dial.Root);
        var toggle = root.Children[1];

        Assert.Equal("false", toggle.Attributes["aria-expanded"]);

        toggle.Click();
        Assert.Equal("true", toggle.Attributes["aria-expanded"]);
        Assert.True(root.HasClass("md-speed-dial--open"));

        // An outside click or Escape takes the class off and sends close.
        root.Classes.Remove("md-speed-dial--open");
        root.Close();
        Assert.Equal("false", toggle.Attributes["aria-expanded"]);
        Assert.False(root.HasClass("md-speed-dial--open"));

        // The first click after the close opens the dial again.
        toggle.Click();
        Assert.Equal("true", toggle.Attributes["aria-expanded"]);
        Assert.True(root.HasClass("md-speed-dial--open"));
    }

    [Fact]
    public void AMultiSelectDropsTheSingleSelectAriaFromItsHiddenSelect()
    {
        var field = new SelectField("Plan", new[] { "Free", "Team" }, "Team").Error("Pick a plan.");
        var root = Element(field.Root);
        var before = Find(root, "select")!;

        Assert.Equal("true", before.Attributes["aria-invalid"]);
        Assert.True(before.Attributes.ContainsKey("aria-describedby"));

        field.Multi();
        var hidden = Find(root, "select")!;
        Assert.False(hidden.Attributes.ContainsKey("aria-invalid"));
        Assert.False(hidden.Attributes.ContainsKey("aria-describedby"));

        var trigger = FindClass(root, "md-select__trigger")!;
        Assert.Equal("true", trigger.Attributes["aria-invalid"]);
        Assert.True(trigger.Attributes.ContainsKey("aria-describedby"));
    }

    private static FakeElement? Find(FakeElement root, string tag) =>
        root.Tag == tag ? root : root.Children.Select(child => Find(child, tag)).FirstOrDefault(found => found is not null);

    private static FakeElement? FindClass(FakeElement root, string className) =>
        root.HasClass(className) ? root : root.Children.Select(child => FindClass(child, className)).FirstOrDefault(found => found is not null);
}
