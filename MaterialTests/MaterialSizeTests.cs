using System;
using System.Collections.Generic;
using MaterialWasm;

namespace MaterialTests;

/// <summary>
/// The global size service and the per-control override. The service is global
/// state, so each test puts it back to normal before it ends.
/// </summary>
[Collection("session")]
public sealed class MaterialSizeTests
{
    private static FakeElement Element(DomNode node) => (FakeElement)node.Handle;

    [Fact]
    public void TheGlobalSizeStartsAtNormal()
    {
        MaterialSize.Reset();
        try
        {
            Assert.Equal(ControlSize.Normal, MaterialSize.Global);
            Assert.Equal(string.Empty, MaterialSize.Css());
            Assert.Equal(" md-size--small", MaterialSize.Css(ControlSize.Small));
            Assert.Equal(" md-size--large", MaterialSize.Css(ControlSize.Large));
            Assert.Equal(ControlSize.Small, MaterialSize.Parse("small"));
            Assert.Equal(ControlSize.Normal, MaterialSize.Parse("unknown"));
            Assert.Equal("large", MaterialSize.Name(ControlSize.Large));
        }
        finally
        {
            MaterialSize.Reset();
        }
    }

    [Fact]
    public void AControlUsesTheGlobalSizeUnlessItSetsItsOwn()
    {
        try
        {
            MaterialSize.SetGlobal(ControlSize.Small);

            var inherited = Element(new Button("Save", ButtonVariant.Filled).Root);
            Assert.True(inherited.HasClass("md-size--small"));

            var large = Element(new Button("Publish", ButtonVariant.Filled).Size(ControlSize.Large).Root);
            Assert.True(large.HasClass("md-size--large"));
            Assert.False(large.HasClass("md-size--small"));

            var normal = Element(new Button("Cancel", ButtonVariant.Text).Size(ControlSize.Normal).Root);
            Assert.True(normal.HasClass("md-size--normal"));
            Assert.False(normal.HasClass("md-size--small"));
        }
        finally
        {
            MaterialSize.Reset();
        }
    }

    [Fact]
    public void StorageKeepsAValueForTheNextPage()
    {
        Dom.SetStorage("material-size-test", "large");
        Assert.Equal("large", Dom.GetStorage("material-size-test"));
        Assert.Equal(string.Empty, Dom.GetStorage("material-size-missing"));
    }

    [Fact]
    public void AGlobalSizeChangeUpdatesControlsThatHaveNoSizeOfTheirOwn()
    {
        try
        {
            MaterialSize.SetGlobal(ControlSize.Small);

            var inherited = Element(new Button("Save", ButtonVariant.Filled).Root);
            var own = Element(new Button("Publish", ButtonVariant.Filled).Size(ControlSize.Large).Root);

            Assert.True(inherited.Attributes.ContainsKey("data-md-size-auto"));
            Assert.False(own.Attributes.ContainsKey("data-md-size-auto"));

            MaterialSize.SetGlobal(ControlSize.Large);

            Assert.Equal("large", DomBackend.LastControlSize);
            Assert.Equal(ControlSize.Large, MaterialSize.Global);
        }
        finally
        {
            MaterialSize.Reset();
        }
    }

    [Fact]
    public void ARazorControlUsesTheGlobalSizeUnlessItSetsItsOwn()
    {
        try
        {
            MaterialSize.SetGlobal("large");

            Assert.Equal(" md-size--large", MaterialTests.Razor.MaterialControl.SizeCss(string.Empty));
            Assert.Equal(" md-size--large", MaterialTests.Razor.MaterialControl.SizeCss(null));
            Assert.Equal(string.Empty, MaterialTests.Razor.MaterialControl.SizeCss("normal"));
            Assert.Equal(" md-size--small", MaterialTests.Razor.MaterialControl.SizeCss("small"));
        }
        finally
        {
            MaterialSize.Reset();
        }
    }

    [Fact]
    public void ACompositeControlSizesItsInnerControls()
    {
        try
        {
            MaterialSize.SetGlobal(ControlSize.Small);

            var split = new SplitButton("Deploy", null, "rocket_launch");
            var splitRoot = Element(split.Root);
            var main = splitRoot.Children[0];
            var toggle = splitRoot.Children[1].Children[0];

            Assert.True(splitRoot.HasClass("md-size--small"));
            Assert.True(main.HasClass("md-size--small"));
            Assert.True(toggle.HasClass("md-size--small"));

            split.Size(ControlSize.Large);

            Assert.True(splitRoot.HasClass("md-size--large"));
            Assert.False(splitRoot.HasClass("md-size--small"));
            Assert.True(main.HasClass("md-size--large"));
            Assert.False(main.HasClass("md-size--small"));
            Assert.True(toggle.HasClass("md-size--large"));
            Assert.False(toggle.HasClass("md-size--small"));

            var auto = new Autocomplete("Find", new[] { "One" }).Size(ControlSize.Large);
            var autoRoot = Element(auto.Root);
            var field = autoRoot.Children[0];

            Assert.True(autoRoot.HasClass("md-size--large"));
            Assert.False(autoRoot.HasClass("md-size--small"));
            Assert.True(field.HasClass("md-size--large"));
            Assert.False(field.HasClass("md-size--small"));
        }
        finally
        {
            MaterialSize.Reset();
        }
    }

    [Fact]
    public void TheNewControlsUseTheGlobalSizeAndOverrideIt()
    {
        try
        {
            MaterialSize.SetGlobal(ControlSize.Small);

            var card = new Card();
            Assert.True(Element(card.Root).HasClass("md-size--small"));
            card.Size(ControlSize.Large);
            Assert.True(Element(card.Root).HasClass("md-size--large"));
            Assert.False(Element(card.Root).HasClass("md-size--small"));

            var accordion = new Accordion("Shipping", Dom.Paragraph("md-text", "Body"));
            Assert.True(Element(accordion.Root).HasClass("md-size--small"));
            accordion.Size(ControlSize.Normal);
            Assert.True(Element(accordion.Root).HasClass("md-size--normal"));
            Assert.False(Element(accordion.Root).HasClass("md-size--small"));

            var alert = new Alert("Saved", "The page is published.");
            Assert.True(Element(alert.Root).HasClass("md-size--small"));
            alert.Size(ControlSize.Large);
            Assert.True(Element(alert.Root).HasClass("md-size--large"));

            var dialog = new Dialog(
                "Delete item?",
                Dom.Paragraph("md-text", "Body"),
                new DialogAction("Cancel"),
                new DialogAction("Delete", null, true));
            var dialogRoot = Element(dialog.Root);
            var dialogButton = dialogRoot.Children[1].Children[0];
            Assert.True(dialogRoot.HasClass("md-size--small"));
            Assert.True(dialogButton.HasClass("md-size--small"));
            dialog.Size(ControlSize.Large);
            Assert.True(dialogRoot.HasClass("md-size--large"));
            Assert.False(dialogRoot.HasClass("md-size--small"));
            Assert.True(dialogButton.HasClass("md-size--large"));
            Assert.False(dialogButton.HasClass("md-size--small"));

            var side = new SideSheet("Filters", Dom.Paragraph("md-text", "Body"), new DialogAction("Close"));
            var sideRoot = Element(side.Root);
            var sideButton = sideRoot.Children[1].Children[0];
            Assert.True(sideRoot.HasClass("md-size--small"));
            Assert.True(sideButton.HasClass("md-size--small"));
            side.Size(ControlSize.Large);
            Assert.True(sideRoot.HasClass("md-size--large"));
            Assert.True(sideButton.HasClass("md-size--large"));

            var bottom = new BottomSheet("Share", Dom.Paragraph("md-text", "Body"), new DialogAction("Share"));
            var bottomRoot = Element(bottom.Root);
            var bottomButton = bottomRoot.Children[2].Children[0];
            Assert.True(bottomRoot.HasClass("md-size--small"));
            Assert.True(bottomButton.HasClass("md-size--small"));
            bottom.Size(ControlSize.Normal);
            Assert.True(bottomRoot.HasClass("md-size--normal"));
            Assert.False(bottomRoot.HasClass("md-size--small"));
            Assert.True(bottomButton.HasClass("md-size--normal"));

            var menu = new Menu(new Button("Options").Root);
            var menuNode = Element(menu.MenuNode);
            Assert.True(menuNode.HasClass("md-size--small"));
            menu.Size(ControlSize.Large);
            Assert.True(menuNode.HasClass("md-size--large"));
            Assert.False(menuNode.HasClass("md-size--small"));

            var context = new ContextMenu(Dom.Div("md-text"));
            Assert.True(Element(context.Root).HasClass("md-size--small"));
            context.Size(ControlSize.Large);
            Assert.True(Element(context.Root).HasClass("md-size--large"));

            var tooltip = new Tooltip(new Button("Info").Root, "More");
            Assert.True(Element(tooltip.Root).HasClass("md-size--small"));
            tooltip.Size(ControlSize.Large);
            Assert.True(Element(tooltip.Root).HasClass("md-size--large"));
            Assert.False(Element(tooltip.Root).HasClass("md-size--small"));

            var popover = new Popover(new Button("Details").Root, Dom.Paragraph("md-text", "Panel"));
            Assert.True(Element(popover.Root).HasClass("md-size--small"));

            var calendar = new Calendar(new DateTime(2026, 1, 1));
            Assert.True(Element(calendar.Root).HasClass("md-size--small"));
        }
        finally
        {
            MaterialSize.Reset();
        }
    }

    [Fact]
    public void TheChangeEventRunsWithTheNewSize()
    {
        var seen = new List<ControlSize>();
        Action<ControlSize> handler = seen.Add;
        MaterialSize.Reset();
        MaterialSize.Changed += handler;
        try
        {
            MaterialSize.SetGlobal(ControlSize.Small);
            MaterialSize.SetGlobal("small");
            MaterialSize.SetGlobal(ControlSize.Large);

            Assert.Equal(new[] { ControlSize.Small, ControlSize.Large }, seen);
        }
        finally
        {
            MaterialSize.Changed -= handler;
            MaterialSize.Reset();
        }
    }
}
