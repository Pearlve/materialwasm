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
    private bool _mounted;
    private bool _stopped;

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
        var frames = GetCurrentRenderTreeFrames(_pageId);
        Sync(_slots, _host, frames, 0, frames.Count);

        return Task.CompletedTask;
    }

    protected override void Dispose(bool disposing)
    {
        if (disposing && !_stopped)
        {
            _stopped = true;
            Unmount();
        }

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
                    var slot = Fit(old, index, frame.ElementName, false)
                               ?? Replace(old, index, parent, frame.ElementName, false);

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
                    var slot = Fit(old, index, null, true) ?? Replace(old, index, parent, null, true);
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
                    var slot = Fit(old, index, "span", false) ?? Replace(old, index, parent, "span", false);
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

    /// <summary>The slot that stays for this place, or null when the place changed.</summary>
    private static Slot? Fit(List<Slot> old, int index, string? tag, bool isText)
    {
        if (index >= old.Count) return null;

        var slot = old[index];
        if (slot.IsText != isText) return null;
        if (isText) return slot;

        return slot.Tag == tag ? slot : null;
    }

    /// <summary>Makes a node, or replaces the node that the place held before.</summary>
    private static Slot Replace(List<Slot> old, int index, DomNode parent, string? tag, bool isText)
    {
        if (index < old.Count)
        {
            Drop(old[index]);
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
        slot.Seen.Clear();

        for (var i = start; i < end && frames.Array[i].FrameType == RenderTreeFrameType.Attribute; i++)
        {
            var frame = frames.Array[i];
            slot.Seen.Add(frame.AttributeName);

            if (frame.AttributeValue is MulticastDelegate handler)
            {
                Handlers(slot, frame.AttributeName, handler);
                continue;
            }

            var value = Text(frame.AttributeValue);
            if (value is null)
            {
                if (slot.Attributes.Remove(frame.AttributeName)) Dom.RemoveAttribute(slot.Dom.Handle, frame.AttributeName);
                continue;
            }

            if (slot.Attributes.TryGetValue(frame.AttributeName, out var was) && was == value) continue;

            slot.Attributes[frame.AttributeName] = value;
            Dom.SetAttribute(slot.Dom.Handle, frame.AttributeName, value);
        }

        // A name, or a handler, that this paint no longer has goes off the page.
        List<string>? gone = null;
        foreach (var name in slot.Attributes.Keys)
        {
            if (slot.Seen.Contains(name)) continue;
            (gone ??= new List<string>()).Add(name);
        }

        if (gone is not null)
        {
            foreach (var name in gone)
            {
                slot.Attributes.Remove(name);
                Dom.RemoveAttribute(slot.Dom.Handle, name);
            }
        }

        // A listener stays while its name stays, and reads the handler of this paint.
        List<string>? quiet = null;
        foreach (var name in slot.Handlers.Keys)
        {
            if (slot.Seen.Contains(name)) continue;
            (quiet ??= new List<string>()).Add(name);
        }

        if (quiet is null) return;

        foreach (var name in quiet)
        {
            slot.Handlers.Remove(name);
            if (!slot.Listeners.Remove(name, out var listener)) continue;
            listener.Dispose();
        }
    }

    /// <summary>
    /// Keeps the handler of one name, and listens once for it. The listener reads
    /// the handler of the latest paint when it fires.
    /// </summary>
    private void Handlers(Slot slot, string attributeName, MulticastDelegate handler)
    {
        slot.Handlers[attributeName] = handler;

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

        var callback = handler is Action action
            ? EventCallback.Factory.Create(_page, action)
            : EventCallback.Factory.Create(_page, () => ((Func<Task>)handler)());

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

    private static string? Text(object? value)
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

        public Dictionary<string, string> Attributes { get; } = new(StringComparer.Ordinal);
        public Dictionary<string, MulticastDelegate> Handlers { get; } = new(StringComparer.Ordinal);
        public Dictionary<string, Subscription> Listeners { get; } = new(StringComparer.Ordinal);
        public HashSet<string> Seen { get; } = new(StringComparer.Ordinal);
        public List<Slot> Children { get; } = new();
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
