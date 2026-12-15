using System;
using System.Collections.Generic;
using System.Runtime.InteropServices;
using System.Threading.Tasks;
using MaterialWasm;
using Microsoft.AspNetCore.Components;
using Microsoft.AspNetCore.Components.Rendering;
using Microsoft.AspNetCore.Components.RenderTree;
using Microsoft.Extensions.Logging.Abstractions;

namespace RealDll;

/// <summary>
/// The spike's start: a real <see cref="ComponentBase"/>, the real
/// <see cref="Renderer"/>, and a renderer of ours that writes the frames into
/// the page through dom.js.
/// </summary>
public static unsafe class App
{
    public static void Main() => DomBackend.SetStart(&Start);

    [UnmanagedCallersOnly]
    private static void Start()
    {
        try
        {
            Dom.SetTitle("Real DLL spike");
            var renderer = new DomRenderer(new Counter());
            renderer.Mount();
            Console.WriteLine("[real] mounted a real ComponentBase");
        }
        catch (Exception error)
        {
            Dom.Error("[real] start failed: " + error);
        }
    }
}

/// <summary>A page written with the real model, not ours.</summary>
public sealed class Counter : ComponentBase
{
    private int _count;

    protected override void BuildRenderTree(RenderTreeBuilder builder)
    {
        builder.OpenElement(0, "h1");
        builder.AddContent(1, "Real renderer");
        builder.CloseElement();

        builder.OpenElement(2, "p");
        builder.AddContent(3, "Count: ");
        builder.AddContent(4, _count);
        builder.CloseElement();

        // Razor hands the builder an EventCallback, and the handler goes back to
        // the renderer, which re-renders the component after it runs.
        EventCallback click = EventCallback.Factory.Create(this, () => _count++);

        builder.OpenElement(5, "button");
        builder.AddAttribute(6, "class", "md-button");
        builder.AddAttribute(7, "onclick", click);
        builder.AddContent(8, "Add");
        builder.CloseElement();
    }
}

/// <summary>
/// A renderer of ours. The real <see cref="Renderer"/> runs the lifecycle and
/// gives a batch; this class turns the frames into nodes through dom.js.
/// </summary>
public sealed class DomRenderer : Renderer
{
    private readonly DomNode _root = Dom.Div();
    private readonly List<DomNode> _shown = new();
    private readonly List<Subscription> _listeners = new();
    private readonly InlineDispatcher _dispatcher = new();
    private int _pageId;

    public DomRenderer(Counter page) : base(new NoServices(), NullLoggerFactory.Instance)
    {
        Page = page;
    }

    public Counter Page { get; }

    public override Dispatcher Dispatcher => _dispatcher;

    public void Mount()
    {
        Dom.AppendToBody(_root);
        _pageId = AssignRootComponentId(Page);

        // The first render runs through the same queue as every later one.
        _ = _dispatcher.InvokeAsync(() => RenderRootComponentAsync(_pageId));
    }

    protected override void HandleException(Exception error) =>
        Dom.Error("[real] " + error.GetBaseException().Message);

    protected override Task UpdateDisplayAsync(in RenderBatch batch)
    {
        Rebuild();
        return Task.CompletedTask;
    }

    /// <summary>
    /// Takes the frames of the page and writes them into the DOM again. A diff
    /// comes later; this proves that the frames of the real renderer reach the
    /// page at all.
    /// </summary>
    private void Rebuild()
    {
        // A listener goes before its element does, as the product's renderer does:
        // a release with a listener left on the element has nothing to call.
        foreach (var listener in _listeners) listener.Dispose();
        _listeners.Clear();

        foreach (var node in _shown) node.Remove();
        _shown.Clear();

        var frames = GetCurrentRenderTreeFrames(_pageId);
        RenderFrames(frames, 0, frames.Count, _root, true);
    }

    private void RenderFrames(ArrayRange<RenderTreeFrame> frames, int start, int end, DomNode parent, bool top)
    {
        var i = start;
        while (i < end)
        {
            var frame = frames.Array[i];

            switch (frame.FrameType)
            {
                case RenderTreeFrameType.Element:
                {
                    var element = Dom.Create(frame.ElementName);
                    parent.Add(element);
                    if (top) _shown.Add(element);

                    var next = i + frame.ElementSubtreeLength;
                    var k = i + 1;
                    for (; k < next && frames.Array[k].FrameType == RenderTreeFrameType.Attribute; k++)
                    {
                        var attribute = frames.Array[k];

                        if (attribute.AttributeValue is MulticastDelegate handler)
                        {
                            // The builder keeps the handler as a delegate. The page
                            // ties it to the component, as Blazor's diff does, so
                            // the component renders again after it runs.
                            var callback = handler is Action action
                                ? EventCallback.Factory.Create(Page, action)
                                : EventCallback.Factory.Create(Page, () => ((Func<Task>)handler)());

                            // Razor names the name "onclick"; the page listens to "click".
                            var name = attribute.AttributeName.StartsWith("on", StringComparison.Ordinal)
                                ? attribute.AttributeName.Substring(2)
                                : attribute.AttributeName;
                            _listeners.Add(Dom.OnEvent(element.Handle, name, () => _ = callback.InvokeAsync()));
                        }
                        else if (attribute.AttributeValue is bool flag)
                        {
                            if (flag) element.SetAttr(attribute.AttributeName, string.Empty);
                        }
                        else if (attribute.AttributeValue is not null)
                        {
                            element.SetAttr(attribute.AttributeName, attribute.AttributeValue.ToString() ?? string.Empty);
                        }
                    }

                    RenderFrames(frames, k, next, element, false);
                    i = next;
                    break;
                }

                case RenderTreeFrameType.Text:
                    parent.Add(Dom.Span(string.Empty, frame.TextContent));
                    i++;
                    break;

                case RenderTreeFrameType.Markup:
                    parent.Add(Dom.Create("span").SetHtml(frame.MarkupContent));
                    i++;
                    break;

                default:
                    i++;
                    break;
            }
        }
    }

    /// <summary>
    /// The page of this build is one thread, so work runs where it is asked for.
    /// A dispatcher that queues work would never run it: nothing pumps the queue.
    /// </summary>
    private sealed class InlineDispatcher : Dispatcher
    {
        public override bool CheckAccess() => true;

        public override Task InvokeAsync(Action work)
        {
            work();
            return Task.CompletedTask;
        }

        public override Task InvokeAsync(Func<Task> work) => work();

        public override Task<TResult> InvokeAsync<TResult>(Func<TResult> work) => Task.FromResult(work());

        public override Task<TResult> InvokeAsync<TResult>(Func<Task<TResult>> work) => work();
    }

    /// <summary>The spike asks the renderer for no service.</summary>
    private sealed class NoServices : IServiceProvider
    {
        public object? GetService(Type serviceType) => null;
    }
}
