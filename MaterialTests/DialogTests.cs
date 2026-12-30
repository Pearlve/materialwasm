using MaterialWasm;

namespace MaterialTests;

/// <summary>The C# dialog keeps its header and footer in view while a long body scrolls.</summary>
public sealed class DialogTests
{
    private static FakeElement Element(DomNode node) => (FakeElement)node.Handle;

    [Fact]
    public void FixedHeaderAndFooterToggleTheDialogClasses()
    {
        var dialog = new Dialog("Long dialog", Dom.Paragraph("md-text", "Body"), new DialogAction("Close"));
        var root = Element(dialog.Root);
        Assert.False(root.HasClass("md-dialog--fixed-header"));
        Assert.False(root.HasClass("md-dialog--fixed-footer"));

        Assert.Same(dialog, dialog.FixedHeader());
        Assert.Same(dialog, dialog.FixedFooter());
        Assert.True(root.HasClass("md-dialog--fixed-header"));
        Assert.True(root.HasClass("md-dialog--fixed-footer"));

        dialog.FixedHeader(false).FixedFooter(false);
        Assert.False(root.HasClass("md-dialog--fixed-header"));
        Assert.False(root.HasClass("md-dialog--fixed-footer"));
    }

    [Fact]
    public void TheHeaderSitsInTheHeaderWrapper()
    {
        var dialog = new Dialog("Title", Dom.Paragraph("md-text", "Body"), new DialogAction("Close"));
        var content = Element(dialog.Root).Children[0];
        Assert.True(content.HasClass("md-dialog__content"));
        var header = content.Children[0];
        Assert.True(header.HasClass("md-dialog__header"));
        Assert.Single(header.Children);
        Assert.True(header.Children[0].HasClass("md-dialog__title"));
        Assert.Equal("Title", header.Children[0].Text);
    }
}
