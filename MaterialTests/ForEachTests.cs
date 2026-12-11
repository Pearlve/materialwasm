using MaterialWasm;

namespace MaterialTests;

/// <summary>
/// A keyed list keeps the rows that stay and moves only the rows that are out of
/// order, so a filter or a reorder costs a few DOM calls.
/// </summary>
public sealed class ForEachTests
{
    private sealed class Page
    {
        public Page(params string[] items)
        {
            Items = new Signal<string[]>(items);
            Parent = Dom.Div("md-list");
            List = new ForEach<string>(Parent, Items, text => text, text => Dom.Span("md-row", text));
        }

        public Signal<string[]> Items { get; }

        public DomNode Parent { get; }

        public ForEach<string> List { get; }

        public FakeElement Store => (FakeElement)Parent.Handle;

        public string[] Texts
        {
            get
            {
                var texts = new string[Store.Children.Count];
                for (var i = 0; i < texts.Length; i++) texts[i] = Store.Children[i].Text;
                return texts;
            }
        }

        public int Moves
        {
            get
            {
                var total = 0;
                foreach (var child in Store.Children) total += child.Moves;
                return total;
            }
        }
    }

    [Fact]
    public void ItBuildsOneRowForEachItem()
    {
        var page = new Page("a", "b", "c");

        Assert.Equal(3, page.List.Count);
        Assert.Equal(new[] { "a", "b", "c" }, page.Texts);
        Assert.Equal(0, page.Moves);
    }

    [Fact]
    public void TheRowsFollowTheChildrenThatWereAlreadyThere()
    {
        var parent = Dom.Div("md-list");
        var head = Dom.Span("md-list__head", "Head");
        parent.Add(head);
        var headStore = (FakeElement)head.Handle;

        var items = new Signal<string[]>(new[] { "a", "b" });
        _ = new ForEach<string>(parent, items, text => text, text => Dom.Span("md-row", text));

        var store = (FakeElement)parent.Handle;
        Assert.Equal(3, store.Children.Count);
        Assert.Same(headStore, store.Children[0]);

        // A new first row goes under the heading, not above it.
        items.Set(new[] { "c", "a", "b" });

        Assert.Equal(4, store.Children.Count);
        Assert.Same(headStore, store.Children[0]);
        Assert.Equal("c", store.Children[1].Text);
        Assert.Equal("a", store.Children[2].Text);
        Assert.Equal("b", store.Children[3].Text);
    }

    [Fact]
    public void AFilterKeepsTheRowsItHas()
    {
        var page = new Page("a", "b", "c", "d");
        var first = page.Store.Children[0];
        var second = page.Store.Children[1];
        var third = page.Store.Children[2];
        var fourth = page.Store.Children[3];

        page.Items.Set(new[] { "a", "c" });

        Assert.Equal(new[] { "a", "c" }, page.Texts);
        Assert.Same(first, page.Store.Children[0]);
        Assert.Same(third, page.Store.Children[1]);
        Assert.True(second.Removed);
        Assert.True(fourth.Removed);
        Assert.Equal(0, page.Moves);
        Assert.Equal(2, page.List.Count);
    }

    [Fact]
    public void ANewItemAddsOneRow()
    {
        var page = new Page("a", "b");
        var first = page.Store.Children[0];

        page.Items.Set(new[] { "a", "b", "c" });

        Assert.Equal(new[] { "a", "b", "c" }, page.Texts);
        Assert.Same(first, page.Store.Children[0]);
        Assert.Equal(0, page.Moves);
    }

    [Fact]
    public void AReorderMovesOnlyTheRowsOutOfOrder()
    {
        var page = new Page("a", "b", "c");
        var first = page.Store.Children[0];
        var third = page.Store.Children[2];

        page.Items.Set(new[] { "b", "c", "a" });

        Assert.Equal(new[] { "b", "c", "a" }, page.Texts);
        Assert.Same(first, page.Store.Children[2]);
        Assert.Same(third, page.Store.Children[1]);

        // The middle row keeps its place; only the two that crossed it move.
        Assert.Equal(0, page.Store.Children[1].Moves);
        Assert.Equal(2, page.Moves);
    }

    [Fact]
    public void ItFillsTheRowsFromTheItems()
    {
        var items = new Signal<string[]>(new[] { "a" });
        var parent = Dom.Div();

        _ = new ForEach<string>(
            parent,
            items,
            text => text,
            text => Dom.Span("md-row"),
            (row, text) => row.SetText("row " + text));

        var store = (FakeElement)parent.Handle;
        Assert.Equal("row a", store.Children[0].Text);

        items.Set(new[] { "a", "b" });
        Assert.Equal("row a", store.Children[0].Text);
        Assert.Equal("row b", store.Children[1].Text);
    }

    [Fact]
    public void ARemovedParentTakesTheRowsWithIt()
    {
        var page = new Page("a", "b");

        page.Parent.Remove();
        page.Items.Set(new[] { "c" });

        Assert.Equal(0, page.Store.Children.Count);
        Assert.Equal(0, page.List.Count);
    }
}
