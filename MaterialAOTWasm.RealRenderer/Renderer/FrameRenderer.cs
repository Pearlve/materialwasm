using System;
using System.Collections.Generic;
using System.Threading.Tasks;
using MaterialWasm;
using Microsoft.AspNetCore.Components;
using Microsoft.AspNetCore.Components.RenderTree;
using Microsoft.Extensions.Logging.Abstractions;

namespace MaterialWasm.Real;

/// <summary>
/// A renderer on the real <see cref="Renderer"/>. The real component model runs
/// the lifecycle and gives a batch; this class reads the frames of the page and
/// keeps the DOM in step with them, the way the renderer this repository owns
/// does for its own tree.
///
/// It runs behind the current path. The .razor site switches to it when its
/// tests pass for the whole page.
/// </summary>
public sealed class FrameRenderer : Renderer
{
    private readonly DomNode _host;
    private readonly IComponent _page;
    private readonly InlineDispatcher _dispatcher = new();
    private readonly List<Slot> _slots = new();

    private int _pageId;
    private int _paint;
    private bool _mounted;

    public FrameRenderer(IComponent page, DomNode host) : base(NoServices.Instance, NullLoggerFactory.Instance)
    {
        _page = page;
        _host = host;
    }

    /// <summary>
    /// The page of this build is one thread, so work runs where it is asked for.
    /// A queued dispatcher would never run: nothing pumps its queue.
    /// </summary>
    public override Dispatcher Dispatcher => _dispatcher;

    /// <summary>Puts the page under a selector and makes its first paint.</summary>
    public void Mount(string selector)
    {
        if (_mounted) throw new InvalidOperationException("The page is already on screen.");

        _mounted = true;
        Dom.Mount(selector, _host);

        _pageId = AssignRootComponentId(_page);

        // The first render runs through the same queue as every later one.
        _ = _dispatcher.InvokeAsync(() => RenderRootComponentAsync(_pageId));
    }

    /// <summary>Takes the page off the screen and lets its controls go.</summary>
    public void Unmount()
    {
        if (!_mounted) return;

        _mounted = false;
        foreach (var slot in _slots) Drop(slot);
        _slots.Clear();
        Dom.Remove(_host.Handle);
    }

    protected override void HandleException(Exception error) =>
        Dom.Error("[page] " + error.GetBaseException().Message);

    protected override Task UpdateDisplayAsync(in RenderBatch batch)
    {
        if (!_mounted) return Task.CompletedTask;

        // The frames of the page are the tree of this paint. A diff over the
        // batch comes later; the nodes stay in place, so a field keeps its caret.
        _paint++;
        var frames = GetCurrentRenderTreeFrames(_pageId);
        Sync(_slots, _host, frames, 0, frames.Count);

        return Task.CompletedTask;
    }

    protected override void Dispose(bool disposing)
    {
        if (disposing) Unmount();
        base.Dispose(disposing);
    }

    /// <summary>Makes one run of frames the children of one parent.</summary>
    private void Sync(List<Slot> old, DomNode parent, ArrayRange<RenderTreeFrame> frames, int start, int end)
    {
        var index = 0;
        var i = start;

        while (i < end)
        {
            var frame = frames.Array[i];

            switch (frame.FrameType)
            {
                case RenderTreeFrameType.Element:
                {
                    var span = frame.ElementSubtreeLength;
                    var slot = At(old, index, parent, frame.ElementName, false);
                    Attributes(slot, frames, i + 1, i + span);

                    var children = i + 1;
                    while (children < i + span && frames.Array[children].FrameType == RenderTreeFrameType.Attribute) children++;

                    Sync(slot.Children, slot.Dom, frames, children, i + span);

                    i += span;
                    index++;
                    break;
                }

                case RenderTreeFrameType.Text:
                {
                    var slot = At(old, index, parent, null, true);
                    if (slot.Text != frame.TextContent)
                    {
                        slot.Text = frame.TextContent;
                        Dom.SetText(slot.Dom.Handle, frame.TextContent);
                    }

                    i++;
                    index++;
                    break;
                }

                case RenderTreeFrameType.Markup:
                {
                    var slot = At(old, index, parent, "span", false);
                    if (slot.Markup != frame.MarkupContent)
                    {
                        slot.Markup = frame.MarkupContent;
                        Dom.SetHtml(slot.Dom.Handle, frame.MarkupContent);
                    }

                    i++;
                    index++;
                    break;
                }

                default:
                    i++;
                    break;
            }
        }

        // The page holds more nodes than the frames: the extra ones leave.
        while (old.Count > index)
        {
            var last = old[old.Count - 1];
            Drop(last);
            old.RemoveAt(old.Count - 1);
        }
    }

    /// <summary>
    /// The slot for one place. A node stays when the place holds the same kind of
    /// node, so a paint keeps the element and its caret; otherwise the node that
    /// was there goes and a new one takes its place.
    /// </summary>
    private Slot At(List<Slot> old, int index, DomNode parent, string? tag, bool isText)
    {
        if (index < old.Count)
        {
            var held = old[index];
            if (held.IsText == isText && (isText || held.Tag == tag)) return held;

            Drop(held);
            old.RemoveAt(index);
        }

        var dom = isText ? Dom.Span(string.Empty) : Dom.Create(tag!);
        var slot = new Slot(dom, tag, isText);
        parent.Add(dom);
        old.Insert(index, slot);

        return slot;
    }

    /// <summary>Puts the attributes of one element on the page, and takes the old ones off.</summary>
    private void Attributes(Slot slot, ArrayRange<RenderTreeFrame> frames, int start, int end)
    {
        for (var i = start; i < end && frames.Array[i].FrameType == RenderTreeFrameType.Attribute; i++)
        {
            var frame = frames.Array[i];

            if (frame.AttributeValue is MulticastDelegate handler)
            {
                Listen(slot, frame.AttributeName, handler);
                continue;
            }

            var value = Value(frame.AttributeValue);
            if (value is null)
            {
                if (slot.Attributes.Remove(frame.AttributeName)) Dom.RemoveAttribute(slot.Dom.Handle, frame.AttributeName);
                continue;
            }

            var written = slot.Attributes.TryGetValue(frame.AttributeName, out var was) && was.Value == value;
            slot.Attributes[frame.AttributeName] = new Mark(value, _paint);
            if (!written) Dom.SetAttribute(slot.Dom.Handle, frame.AttributeName, value);
        }

        // A name, or a handler, that this paint did not name goes off the page.
        List<string>? gone = null;
        foreach (var pair in slot.Attributes)
        {
            if (pair.Value.Paint == _paint) continue;
            (gone ??= new List<string>()).Add(pair.Key);
        }

        if (gone is not null)
        {
            foreach (var name in gone)
            {
                slot.Attributes.Remove(name);
                Dom.RemoveAttribute(slot.Dom.Handle, name);
            }
        }

        gone = null;
        foreach (var pair in slot.Handlers)
        {
            if (pair.Value.Paint == _paint) continue;
            (gone ??= new List<string>()).Add(pair.Key);
        }

        if (gone is null) return;

        foreach (var name in gone)
        {
            slot.Handlers.Remove(name);
            if (slot.Listeners.Remove(name, out var listener)) listener.Dispose();
        }
    }

    /// <summary>
    /// Keeps the handler of one name, and listens once for it. The listener reads
    /// the handler of the latest paint when it fires.
    /// </summary>
    private void Listen(Slot slot, string attributeName, MulticastDelegate handler)
    {
        slot.Handlers[attributeName] = new Handler(handler, _paint);

        if (slot.Listeners.ContainsKey(attributeName)) return;

        // Razor names the attribute "onclick"; the page listens to "click".
        var eventName = attributeName.StartsWith("on", StringComparison.Ordinal)
            ? attributeName.Substring(2)
            : attributeName;

        slot.Listeners[attributeName] = Dom.OnEvent(slot.Dom.Handle, eventName, () => Fire(slot, attributeName));
    }

    /// <summary>
    /// Runs the handler of one name as a real event: the page ties it to the
    /// control, so the control paints again after it runs.
    /// </summary>
    private void Fire(Slot slot, string attributeName)
    {
        if (!slot.Handlers.TryGetValue(attributeName, out var handler)) return;

        var callback = handler.Delegate is Action action
            ? EventCallback.Factory.Create(_page, action)
            : EventCallback.Factory.Create(_page, () => ((Func<Task>)handler.Delegate)());

        _ = callback.InvokeAsync();
    }

    /// <summary>Takes one node and its children off the page, and stops their listeners.</summary>
    private static void Drop(Slot slot)
    {
        foreach (var child in slot.Children) Drop(child);
        slot.Children.Clear();

        foreach (var listener in slot.Listeners.Values) listener.Dispose();
        slot.Listeners.Clear();

        Dom.Remove(slot.Dom.Handle);
    }

    private static string? Value(object? value)
    {
        return value switch
        {
            null => null,
            bool flag => flag ? "true" : null,
            string literal => literal,
            _ => Convert.ToString(value, System.Globalization.CultureInfo.InvariantCulture),
        };
    }

    /// <summary>What the page holds for one place in the frames.</summary>
    private sealed class Slot
    {
        public Slot(DomNode dom, string? tag, bool isText)
        {
            Dom = dom;
            Tag = tag;
            IsText = isText;
        }

        public DomNode Dom { get; }

        public string? Tag { get; }

        public bool IsText { get; }

        public string? Text;
        public string? Markup;

        public Dictionary<string, Mark> Attributes { get; } = new(StringComparer.Ordinal);
        public Dictionary<string, Handler> Handlers { get; } = new(StringComparer.Ordinal);
        public Dictionary<string, Subscription> Listeners { get; } = new(StringComparer.Ordinal);
        public List<Slot> Children { get; } = new();
    }

    /// <summary>One attribute on the page, and the paint that put it there.</summary>
    private readonly struct Mark
    {
        public Mark(string value, int paint)
        {
            Value = value;
            Paint = paint;
        }

        public string Value { get; }

        public int Paint { get; }
    }

    /// <summary>One event handler, and the paint that gave it.</summary>
    private readonly struct Handler
    {
        public Handler(MulticastDelegate @delegate, int paint)
        {
            Delegate = @delegate;
            Paint = paint;
        }

        public MulticastDelegate Delegate { get; }

        public int Paint { get; }
    }

    /// <summary>The page asks this renderer for no service.</summary>
    private sealed class NoServices : IServiceProvider
    {
        public static readonly NoServices Instance = new();

        public object? GetService(Type serviceType) => null;
    }

    /// <summary>A dispatcher that runs its work where it is asked for.</summary>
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
}
