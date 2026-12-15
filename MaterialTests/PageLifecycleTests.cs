using System;
using System.Collections.Generic;
using MaterialWasm;
using Microsoft.AspNetCore.Components;
using Microsoft.AspNetCore.Components.Rendering;

namespace MaterialTests;

/// <summary>
/// One page is on screen at a time. A renderer that is no longer that page lets
/// go of its controls, its listeners and its elements, and paints nothing. The
/// static field holds the page, so no other test may leave one mounted.
/// </summary>
[Collection("session")]
public sealed class PageLifecycleTests
{
    [Fact]
    public void ASecondPagePutsTheFirstPageAway()
    {
        Child.Made = 0;
        Child.Stopped = 0;

        var first = new CounterPage();
        var second = new CounterPage();

        DomBackend.Created.Clear();
        var old = new PageRenderer(first);
        old.Mount("#app");

        var host = DomBackend.Created[0];
        var made = new List<FakeElement>(DomBackend.Created);
        var button = made.Find(item => item.Tag == "button");

        Assert.Equal(1, first.Paints);
        Assert.Equal(0, first.Stopped);
        Assert.Equal(1, Child.Made);
        Assert.Single(button!.Clicks);

        // The next page takes the screen, so the first page leaves it.
        new PageRenderer(second).Mount("#app");

        Assert.Equal(1, first.Paints);
        Assert.Equal(1, first.Stopped);
        Assert.Equal(1, Child.Stopped);
        Assert.True(host.Removed);

        // The listener of the old page went with it.
        Assert.Empty(button.Clicks);

        // A paint asked for from an old control paints only the page on screen.
        PageRenderer.PaintIfMounted();
        Assert.Equal(1, first.Paints);
        Assert.Equal(2, second.Paints);

        // The old page cannot paint itself either.
        old.Paint();
        Assert.Equal(1, first.Paints);

        // A second Dispose of the old page leaves the page on screen alone.
        old.Dispose();
        PageRenderer.PaintIfMounted();
        Assert.Equal(3, second.Paints);
    }

    [Fact]
    public void ADisposedPageLetsGoAndRunsItsCleanUpOnce()
    {
        Child.Made = 0;
        Child.Stopped = 0;

        var page = new CounterPage();

        DomBackend.Created.Clear();
        var renderer = new PageRenderer(page);
        renderer.Mount("#app");

        var host = DomBackend.Created[0];
        Assert.Equal(1, page.Paints);
        Assert.Equal(1, Child.Made);

        renderer.Dispose();

        Assert.Equal(1, page.Stopped);
        Assert.Equal(1, Child.Stopped);
        Assert.True(host.Removed);

        // No page is on screen, so a paint asked for from anywhere does nothing.
        PageRenderer.PaintIfMounted();
        Assert.Equal(1, page.Paints);

        // A second Dispose runs no clean-up again, and paints nothing.
        renderer.Dispose();
        Assert.Equal(1, page.Stopped);
        Assert.Equal(1, page.Paints);
    }

    /// <summary>A page that counts its paints and its clean-up, with one child.</summary>
    private sealed class CounterPage : ComponentBase, IDisposable
    {
        public int Paints { get; private set; }

        public int Stopped { get; private set; }

        protected override void BuildRenderTree(RenderTreeBuilder builder)
        {
            Paints++;

            builder.OpenElement(0, "div");
            builder.OpenComponent<Child>(1);
            builder.CloseComponent();
            builder.CloseElement();
        }

        public void Dispose() => Stopped++;
    }

    /// <summary>A control under the page, with a listener and a count of its clean-up.</summary>
    private sealed class Child : ComponentBase, IDisposable
    {
        public static int Made;

        public static int Stopped;

        protected override void OnInitialized() => Made++;

        public void Dispose() => Stopped++;

        protected override void BuildRenderTree(RenderTreeBuilder builder)
        {
            builder.OpenElement(0, "button");
            builder.AddAttribute(1, "onclick", EventCallback.Factory.Create(this, () => { }));
            builder.CloseElement();
        }
    }
}
