using System;
using MaterialWasm;

namespace MaterialTests;

/// <summary>
/// A long list gives the page a row maker, and that maker holds the list and the
/// control that made it. A list that leaves the page must let it go, or the
/// control stays for the life of the app.
/// </summary>
public sealed class VirtualListTests
{
    [Fact]
    public void ARemovedVirtualListLetsGoOfItsRowMaker()
    {
        DomBackend.Rows.Clear();

        var list = new VirtualList(300, "260px", index => Dom.Div("md-vlist__row"));
        Assert.Equal(1, DomBackend.Rows.Count);

        // The page still makes rows while the list is on the page.
        var id = DomBackend.Rows.IdOf(list.Items.Handle);
        Assert.NotEqual(0, id);
        Assert.True(DomBackend.Rows.TryFind(id, out var items, out var build));
        Assert.Same(list.Items.Handle, items);
        Assert.NotNull(build!(0));

        // The list leaves the page, so its row maker goes with it.
        list.Root.Remove();
        Assert.Equal(0, DomBackend.Rows.Count);

        // A list whose rows box alone leaves the page lets go too, even when the
        // caller kept no subscription.
        var second = new VirtualList(50);
        Assert.Equal(1, DomBackend.Rows.Count);

        second.Items.Remove();
        Assert.Equal(0, DomBackend.Rows.Count);
    }

    [Fact]
    public void TwoLongListsKeepOneRowMakerEach()
    {
        DomBackend.Rows.Clear();

        var first = new VirtualList(20);
        var second = new VirtualList(30);

        Assert.Equal(2, DomBackend.Rows.Count);

        // One list goes, and the row maker of the other list stays.
        first.Root.Remove();

        Assert.Equal(1, DomBackend.Rows.Count);
        Assert.NotEqual(0, DomBackend.Rows.IdOf(second.Items.Handle));
        Assert.Equal(0, DomBackend.Rows.IdOf(first.Items.Handle));

        second.Root.Remove();
        Assert.Equal(0, DomBackend.Rows.Count);
    }
}
