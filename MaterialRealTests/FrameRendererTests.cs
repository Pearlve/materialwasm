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

    private static FrameRenderer Mount(Counter page)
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
}
