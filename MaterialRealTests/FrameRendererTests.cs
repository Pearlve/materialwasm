using System;
using System.Collections.Generic;
using System.Linq;
using MaterialWasm;
using MaterialWasm.Real;
using Microsoft.AspNetCore.Components;
using Microsoft.AspNetCore.Components.Rendering;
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

    private static FrameRenderer Mount(ComponentBase page)
    {
        DomBackend.Created.Clear();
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
