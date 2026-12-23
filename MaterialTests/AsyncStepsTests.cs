using System;
using System.Collections.Generic;
using System.Reflection;
using System.Threading.Tasks;
using MaterialWasm;
using Microsoft.AspNetCore.Components;
using Microsoft.AspNetCore.Components.Rendering;

namespace MaterialTests;

/// <summary>
/// A copied Blazor control can write the async version of a step only. The model
/// runs both versions, in the order Blazor uses, and an async clean-up that takes
/// longer is kept until it ends. The page holds a static field, so no other test
/// may leave a page mounted.
/// </summary>
[Collection("session")]
public sealed class AsyncStepsTests
{
    [Fact]
    public void AControlThatOverridesOnlyTheAsyncStepsStillRunsThem()
    {
        AsyncOnly.Raised = 0;

        var tree = new ComponentTree();
        tree.BeginPaint();
        tree.Build(new AsyncOnlyHost());

        // The setup step and the parameter step both ran, though the control
        // overrides neither sync one.
        Assert.Equal(2, AsyncOnly.Raised);
    }

    [Fact]
    public void TheStepsRunInTheOrderBlazorUses()
    {
        Steps.Reset();

        DomBackend.Created.Clear();
        var renderer = new PageRenderer(new Host());
        renderer.Mount("#app");

        Assert.Equal(
            new[] { "initialized", "initialized-async", "parameters", "parameters-async", "render:hello" },
            Steps.Seen);

        // The page leaves here, so the next test starts with no page behind it.
        renderer.Dispose();
    }

    [Fact]
    public void TheSetupStepsRunOnceAndTheParameterStepsRunOnEveryPaint()
    {
        Steps.Reset();

        DomBackend.Created.Clear();
        var renderer = new PageRenderer(new Host());
        renderer.Mount("#app");
        PageRenderer.PaintIfMounted();
        PageRenderer.PaintIfMounted();

        Assert.Single(Steps.Seen, step => step == "initialized");
        Assert.Single(Steps.Seen, step => step == "initialized-async");

        Assert.Equal(3, Steps.Seen.FindAll(step => step == "parameters").Count);
        Assert.Equal(3, Steps.Seen.FindAll(step => step == "parameters-async").Count);
        Assert.Equal(3, Steps.Seen.FindAll(step => step.StartsWith("render:", StringComparison.Ordinal)).Count);

        renderer.Dispose();
    }

    [Fact]
    public void ACleanUpThatEndsLaterIsKeptUntilItEnds()
    {
        Steps.Reset();
        Steps.Later = new TaskCompletionSource();

        var page = new Host();
        DomBackend.Created.Clear();
        var renderer = new PageRenderer(page);
        renderer.Mount("#app");

        page.Show = false;
        PageRenderer.PaintIfMounted();

        // The clean-up reached its await, and the tree kept its task.
        Assert.Contains("stopping", Steps.Seen);
        Assert.DoesNotContain("stopped", Steps.Seen);
        Assert.Equal(1, PendingStops(renderer));

        // It ends, and the next paint lets the tree see the end and drop it.
        Steps.Later.SetResult();
        PageRenderer.PaintIfMounted();

        Assert.Contains("stopped", Steps.Seen);
        Assert.Equal(0, PendingStops(renderer));

        renderer.Dispose();
    }

    [Fact]
    public void AFailedSetupStepIsReported()
    {
        DomBackend.Messages.Clear();

        DomBackend.Created.Clear();
        var renderer = new PageRenderer(new BrokenHost());
        renderer.Mount("#app");

        // The step threw, and the page says so instead of dropping it.
        Assert.Contains(
            DomBackend.Messages,
            line => line.Contains("Broken.OnInitializedAsync") && line.Contains("boom"));

        renderer.Dispose();
    }

    [Fact]
    public void AFailedCleanUpIsReportedWhenItEnds()
    {
        Steps.Reset();
        DomBackend.Messages.Clear();

        var page = new Host();
        DomBackend.Created.Clear();
        var renderer = new PageRenderer(page);
        renderer.Mount("#app");

        page.Show = false;
        PageRenderer.PaintIfMounted();

        // The clean-up is still running, so the page has nothing to report yet.
        Assert.DoesNotContain(DomBackend.Messages, line => line.Contains("DisposeAsync"));

        Steps.Later.SetException(new InvalidOperationException("late"));
        PageRenderer.PaintIfMounted();

        Assert.Contains(
            DomBackend.Messages,
            line => line.Contains("Steps.DisposeAsync") && line.Contains("late"));

        renderer.Dispose();
    }

    /// <summary>
    /// How many async steps the page holds until they end. The two fields are
    /// private, so the test reads them the way HostTests reads a host field.
    /// </summary>
    private static int PendingStops(PageRenderer renderer)
    {
        var tree = typeof(PageRenderer)
            .GetField("_tree", BindingFlags.Instance | BindingFlags.NonPublic)!
            .GetValue(renderer)!;

        var stops = typeof(ComponentTree)
            .GetField("_pending", BindingFlags.Instance | BindingFlags.NonPublic)!
            .GetValue(tree)!;

        return ((System.Collections.ICollection)stops).Count;
    }

    /// <summary>A page that shows its control only while Show is true.</summary>
    private sealed class Host : ComponentBase
    {
        public bool Show { get; set; } = true;

        protected override void BuildRenderTree(RenderTreeBuilder builder)
        {
            builder.OpenElement(0, "div");

            if (Show)
            {
                builder.OpenComponent<Steps>(1);
                builder.AddComponentParameter(2, "Text", "hello");
                builder.CloseComponent();
            }

            builder.CloseElement();
        }
    }

    /// <summary>A control that notes every step it takes.</summary>
    private sealed class Steps : ComponentBase, IAsyncDisposable
    {
        static Steps()
        {
            Typed.Setter<Steps>((steps, name, value) =>
            {
                if (name == "Text") { steps.Text = (string)value!; return; }
                ComponentParameters.Missing(steps, name);
            });
        }

        public static readonly List<string> Seen = new();

        public static TaskCompletionSource Later = new();

        [Parameter]
        public string Text { get; set; } = string.Empty;

        public static void Reset()
        {
            Seen.Clear();
            Later = new TaskCompletionSource();
        }

        protected override void OnInitialized() => Seen.Add("initialized");

        protected override Task OnInitializedAsync()
        {
            Seen.Add("initialized-async");
            return Task.CompletedTask;
        }

        protected override void OnParametersSet() => Seen.Add("parameters");

        protected override Task OnParametersSetAsync()
        {
            Seen.Add("parameters-async");
            return Task.CompletedTask;
        }

        protected override void BuildRenderTree(RenderTreeBuilder builder)
        {
            Seen.Add("render:" + Text);
            builder.AddContent(0, Text);
        }

        public ValueTask DisposeAsync() => Stop();

        private async ValueTask Stop()
        {
            Seen.Add("stopping");
            await Later.Task;
            Seen.Add("stopped");
        }
    }

    /// <summary>A control with the async steps only.</summary>
    private sealed class AsyncOnly : ComponentBase
    {
        public static int Raised;

        protected override Task OnInitializedAsync()
        {
            Raised++;
            return Task.CompletedTask;
        }

        protected override Task OnParametersSetAsync()
        {
            Raised++;
            return Task.CompletedTask;
        }

        protected override void BuildRenderTree(RenderTreeBuilder builder) => builder.AddContent(0, "async");
    }

    /// <summary>A page that shows the control with the async steps only.</summary>
    private sealed class AsyncOnlyHost : ComponentBase
    {
        protected override void BuildRenderTree(RenderTreeBuilder builder)
        {
            builder.OpenComponent<AsyncOnly>(0);
            builder.CloseComponent();
        }
    }

    /// <summary>A control whose setup step fails.</summary>
    private sealed class Broken : ComponentBase
    {
        protected override Task OnInitializedAsync() =>
            Task.FromException(new InvalidOperationException("boom"));

        protected override void BuildRenderTree(RenderTreeBuilder builder) =>
            builder.AddContent(0, "broken");
    }

    /// <summary>A page that shows the control whose setup step fails.</summary>
    private sealed class BrokenHost : ComponentBase
    {
        protected override void BuildRenderTree(RenderTreeBuilder builder)
        {
            builder.OpenElement(0, "div");
            builder.OpenComponent<Broken>(1);
            builder.CloseComponent();
            builder.CloseElement();
        }
    }
}
