using System;
using MaterialWasm;

namespace MaterialTests;

/// <summary>
/// A binding writes into its node, and stops when that node is removed.
/// </summary>
public sealed class BindingTests
{
    private static FakeElement Store(DomNode node) => (FakeElement)node.Handle;

    [Fact]
    public void TextWritesAtOnceAndFollowsTheSignal()
    {
        var count = new Signal<int>(2);
        var label = Dom.Span("md-text-sm");

        Binding.Text(count, label, number => "doubled: " + (number * 2));

        Assert.Equal("doubled: 4", Store(label).Text);

        count.Set(3);

        Assert.Equal("doubled: 6", Store(label).Text);
    }

    [Fact]
    public void TextStopsWhenTheNodeIsRemoved()
    {
        var name = new Signal<string>("Ada");
        var label = Dom.Span();
        Binding.Text(name, label);

        var store = Store(label);
        var writes = store.Writes;
        Assert.Equal("Ada", store.Text);

        label.Remove();
        name.Set("Grace");

        Assert.True(store.Removed);
        Assert.Equal("Ada", store.Text);
        Assert.Equal(writes, store.Writes);
    }

    [Fact]
    public void ShowWritesTheHiddenClassAndStops()
    {
        var open = new Signal<bool>(false);
        var panel = Dom.Div();
        Binding.Show(open, panel);

        var store = Store(panel);
        Assert.True(store.HasClass("md-hidden"));

        open.Set(true);
        Assert.False(store.HasClass("md-hidden"));

        panel.Remove();
        open.Set(false);

        Assert.False(store.HasClass("md-hidden"));
    }

    [Fact]
    public void StyleStopsWhenTheNodeIsRemoved()
    {
        var radius = new Signal<int>(16);
        var card = Dom.Div("md-card");
        Binding.Style(radius, card, "border-radius", number => number + "px");

        var store = Store(card);
        Assert.Equal("16px", store.Styles["border-radius"]);

        card.Remove();
        radius.Set(30);

        Assert.Equal("16px", store.Styles["border-radius"]);
    }

    [Fact]
    public void DisposeStopsTheBindingAndKeepsTheNode()
    {
        var name = new Signal<string>("Ada");
        var label = Dom.Span();
        var binding = Binding.Text(name, label);

        binding.Dispose();
        name.Set("Grace");

        var store = Store(label);
        Assert.False(store.Removed);
        Assert.Equal("Ada", store.Text);
    }

    [Fact]
    public void AComputedDropsItsSignalsWhenDisposed()
    {
        var count = new Signal<int>(2);
        var doubled = new Computed<string>(() => "doubled: " + (count.Value * 2));
        var label = Dom.Span();
        Binding.Text(doubled, label);

        var store = Store(label);
        Assert.Equal("doubled: 4", store.Text);
        Assert.Equal(1, count.ObserverCount);

        // The part of the page goes, then the value it owned goes.
        label.Remove();
        doubled.Dispose();

        Assert.Equal(0, count.ObserverCount);

        var writes = store.Writes;
        count.Set(5);
        Assert.Equal(writes, store.Writes);
        Assert.Throws<ObjectDisposedException>(() => { _ = doubled.Value; });
    }

    [Fact]
    public void AValueMadeOnANodeGoesWithTheNode()
    {
        var count = new Signal<int>(2);
        var label = Dom.Span();
        var doubled = label.Computed(() => "doubled: " + (count.Value * 2));
        Binding.Text(doubled, label);

        var store = Store(label);
        Assert.Equal("doubled: 4", store.Text);
        Assert.Equal(1, count.ObserverCount);

        label.Remove();

        Assert.Equal(0, count.ObserverCount);
        Assert.Throws<ObjectDisposedException>(() => { _ = doubled.Value; });
    }

    [Fact]
    public void AComputedValueWritesItsNode()
    {
        var count = new Signal<int>(2);
        var doubled = new Computed<string>(() => "doubled: " + (count.Value * 2));
        var label = Dom.Span();
        Binding.Text(doubled, label);

        var store = Store(label);
        Assert.Equal("doubled: 4", store.Text);

        count.Set(5);

        Assert.Equal("doubled: 10", store.Text);
    }
}
