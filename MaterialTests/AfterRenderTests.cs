using System;
using System.Collections.Generic;
using System.Threading.Tasks;
using MaterialWasm;
using Microsoft.AspNetCore.Components;
using Microsoft.AspNetCore.Components.Rendering;

namespace MaterialTests;

/// <summary>
/// The steps a copied Blazor control uses around a paint: ShouldRender keeps a
/// tree the control does not want to change, OnAfterRender reads the page after
/// the new tree is in place, and an async clean-up runs when the control leaves.
/// The page holds a static field, so no other test may leave a page mounted.
/// </summary>
[Collection("session")]
public sealed class AfterRenderTests
{
    [Fact]
    public void AControlThatRefusesAPaintKeepsTheTreeItShowed()
    {
        Measurer.Reset();

        DomBackend.Created.Clear();
        new PageRenderer(new Host()).Mount("#app");

        Assert.Equal(1, Measurer.Renders);
        Assert.Equal(1, Measurer.After);
        Assert.Equal("first", Text());

        // The control says no, so the page keeps the tree of the last paint, and
        // the control gets no after-render step.
        Measurer.Allow = false;
        PageRenderer.PaintIfMounted();

        Assert.Equal(1, Measurer.Renders);
        Assert.Equal(1, Measurer.After);
        Assert.Equal("first", Text());

        // The control says yes again, so the page paints its new tree.
        Measurer.Allow = true;
        PageRenderer.PaintIfMounted();

        Assert.Equal(2, Measurer.Renders);
        Assert.Equal(2, Measurer.After);
    }

    [Fact]
    public void OnAfterRenderRunsAfterThePageHoldsTheNewTree()
    {
        Measurer.Reset();

        DomBackend.Created.Clear();
        new PageRenderer(new Host()).Mount("#app");

        // The control read the page in its after-render step, so the text of this
        // paint was already there. A control measures an element here.
        Assert.Equal("first", Measurer.SeenText);
        Assert.True(Measurer.FirstSeen);

        PageRenderer.PaintIfMounted();

        Assert.Equal(2, Measurer.After);
        Assert.False(Measurer.LastFirst);
    }

    [Fact]
    public void ARepaintAskedForInTheAfterRenderStepPaintsAgain()
    {
        Measurer.Reset();
        Measurer.Update = true;

        DomBackend.Created.Clear();
        new PageRenderer(new Host()).Mount("#app");

        // The first pass drew "first", and the after-render step asked for a
        // second one with what it read. The page shows the second tree.
        Assert.Equal(2, Measurer.Renders);
        Assert.Equal("measured", Text());
    }

    [Fact]
    public void AControlThatLeavesRunsItsAsyncCleanUp()
    {
        AsyncGuest.Reset();

        var page = new GuestPage();
        DomBackend.Created.Clear();
        new PageRenderer(page).Mount("#app");

        Assert.Equal(0, AsyncGuest.Stopped);

        page.Show = false;
        PageRenderer.PaintIfMounted();

        // A control that takes an async clean-up uses that one, once.
        Assert.Equal(1, AsyncGuest.Stopped);
        Assert.Equal(0, AsyncGuest.SyncStopped);

        PageRenderer.PaintIfMounted();
        Assert.Equal(1, AsyncGuest.Stopped);
    }

    /// <summary>The text the page shows for the control. The renderer puts the
    /// text of a child control in a span of its own.</summary>
    private static string Text() =>
        DomBackend.Created.FindLast(item => item.Tag == "span")?.Text ?? "<none>";

    /// <summary>A page that shows one measured control inside a box.</summary>
    private sealed class Host : ComponentBase
    {
        protected override void BuildRenderTree(RenderTreeBuilder builder)
        {
            builder.OpenElement(0, "div");
            builder.OpenComponent<Measurer>(1);
            builder.CloseComponent();
            builder.CloseElement();
        }
    }

    /// <summary>A control that measures the page after a paint.</summary>
    private sealed class Measurer : ComponentBase
    {
        public static int Renders;
        public static int After;
        public static bool Allow = true;
        public static bool Update;
        public static bool FirstSeen;
        public static bool LastFirst;
        public static string? SeenText;

        private bool _asked;

        public static void Reset()
        {
            Renders = 0;
            After = 0;
            Allow = true;
            Update = false;
            FirstSeen = false;
            LastFirst = false;
            SeenText = null;
        }

        protected override bool ShouldRender() => Allow;

        protected override void BuildRenderTree(RenderTreeBuilder builder)
        {
            Renders++;
            builder.AddContent(0, _asked ? "measured" : "first");
        }

        protected override void OnAfterRender(bool firstRender)
        {
            After++;
            LastFirst = firstRender;
            if (After == 1) FirstSeen = firstRender;

            // The page holds the tree of this paint already, so the text the
            // control rendered is there to measure.
            SeenText = DomBackend.Created.FindLast(item => item.Tag == "span")?.Text;

            if (!Update || _asked) return;

            // A control that measured the page asks for a paint with what it read.
            _asked = true;
            StateHasChanged();
        }
    }

    /// <summary>A page that shows its guest only while Show is true.</summary>
    private sealed class GuestPage : ComponentBase
    {
        public bool Show { get; set; } = true;

        protected override void BuildRenderTree(RenderTreeBuilder builder)
        {
            builder.OpenElement(0, "div");

            if (Show)
            {
                builder.OpenComponent<AsyncGuest>(1);
                builder.CloseComponent();
            }

            builder.CloseElement();
        }
    }

    /// <summary>A control with an async clean-up, and the sync one as well.</summary>
    private sealed class AsyncGuest : ComponentBase, IAsyncDisposable, IDisposable
    {
        public static int Stopped;
        public static int SyncStopped;

        public static void Reset()
        {
            Stopped = 0;
            SyncStopped = 0;
        }

        public void Dispose() => SyncStopped++;

        public ValueTask DisposeAsync()
        {
            Stopped++;
            return default;
        }

        protected override void BuildRenderTree(RenderTreeBuilder builder) =>
            builder.AddContent(0, "guest");
    }
}
