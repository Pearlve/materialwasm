using System;
using System.Collections.Generic;
using System.Globalization;
using System.Text;
using Microsoft.AspNetCore.Components;
using Microsoft.AspNetCore.Components.Rendering;

namespace MaterialWasm;

/// <summary>
/// Writes a render tree into the page through the Dom layer, binds the events it
/// finds, and paints again when a handler changes a value. A paint compares the
/// new tree with the last one and changes only what differs, so a field keeps
/// its focus and its caret while the user types.
/// </summary>
public sealed class PageRenderer : IDisposable
{
    private readonly ComponentBase _component;
    private readonly DomNode _host;
    private readonly List<Slot> _slots = new();

    // One list of nodes for each depth of the page. A paint uses them again, so
    // it makes no list for each element it walks.
    private readonly List<List<RenderNode>> _scratch = new();

    // The page as one list of nodes, with the child components it holds.
    private readonly ComponentTree _tree = new();

    // The page on screen, so a timer's handler can ask for a paint of its own.
    private static PageRenderer? _current;

    // True while a paint runs, which stops a control's StateHasChanged from
    // starting another one.
    private bool _painting;

    // True when a control asked for a paint during the paint. The paint that is
    // running finishes first, so a control that measures the page in its
    // after-render step sees the new tree.
    private bool _again;

    // True while the after-render step runs, which is the only part of a paint
    // where a request for another paint is honoured.
    private bool _after;

    // The paints one call makes. A control that asks for a paint in every
    // after-render step would never stop, so the page stops after these.
    private const int MaxPasses = 8;

    // True from Mount until Dispose. A renderer that is not on the page paints
    // nothing, so a timer of an old page cannot change the page. One renderer
    // serves one page: the next Mount puts this page away first.
    private bool _mounted;

    private bool _disposed;


    public PageRenderer(ComponentBase component)
    {
        _component = component;
        _host = Dom.Div();
    }

    /// <summary>
    /// Paints the page again when a control asks for it outside an event, such
    /// as from the handler of a timer. An event paints by itself.
    /// </summary>
    public static void PaintIfMounted()
    {
        if (_current is null) return;

        if (_current._painting)
        {
            // A control that measured the page asks from its after-render step,
            // and that request paints once more, as Blazor does. A control that
            // asks while the tree is still built gets nothing: the tree of this
            // paint is already set, and a control that asks on every parameter
            // step would paint for ever.
            if (_current._after) _current._again = true;
            return;
        }

        _current.Paint();
    }

    /// <summary>
    /// Puts the page under a selector and paints it once. Only one page is on
    /// screen at a time, so the page that was there leaves first: its controls
    /// run their clean-up and its elements go back to the page.
    /// </summary>
    public void Mount(string selector)
    {
        if (_disposed) throw new ObjectDisposedException(nameof(PageRenderer));

        if (_current is not null && !ReferenceEquals(_current, this)) _current.Dispose();

        _current = this;
        _mounted = true;
        Dom.Mount(selector, _host);

        // The page itself sets up before its first paint, as a child does.
        _tree.Start(_component);
        Paint();
    }

    /// <summary>Builds the tree again and updates the page to match.</summary>
    public void Paint()
    {
        // A page that left the screen paints nothing, even when a timer of one
        // of its controls still asks for a paint.
        if (!_mounted) return;

        for (var pass = 0; pass < MaxPasses; pass++)
        {
            _again = false;
            _painting = true;
            try
            {
                _tree.BeginPaint();
                Sync(_host, _slots, _tree.Build(_component), string.Empty, 0);
                _tree.EndPaint();

                // The after-render step runs while the paint still holds, so a
                // paint it asks for waits for this one.
                _after = true;
                _tree.AfterPaint();
            }
            finally
            {
                _after = false;
                _painting = false;
            }

            if (!_again || !_mounted) return;
        }
    }

    /// <summary>
    /// Takes the page off the screen and lets go of it: its listeners stop, its
    /// controls run their clean-up, and its elements leave the page. A page that
    /// is gone cannot paint again, and makes no paint for the page that follows.
    /// </summary>
    public void Dispose()
    {
        if (_disposed) return;
        _disposed = true;
        _mounted = false;

        // The static field goes first, so a clean-up that asks for a paint finds
        // no page and paints nothing.
        if (ReferenceEquals(_current, this)) _current = null;

        foreach (var slot in _slots) Release(slot);
        _slots.Clear();

        // A control under the page lets go of its listener or its timer here, once.
        _tree.Dispose();
        if (_component is IDisposable page) page.Dispose();

        // The page's own node leaves the document. The back end gives its handles
        // back as part of the same call.
        _host.Dispose();
        Dom.Remove(_host.Handle);
    }

    /// <summary>The list of nodes of one depth, cleared and ready for a paint.</summary>
    private List<RenderNode> Scratch(int depth)
    {
        while (_scratch.Count <= depth) _scratch.Add(new List<RenderNode>());
        var list = _scratch[depth];
        list.Clear();
        return list;
    }

    private void Sync(DomNode parent, List<Slot> old, List<RenderNode> nodes, string path, int depth)
    {
        for (var i = 0; i < nodes.Count; i++)
        {
            var node = nodes[i];
            var slot = i < old.Count && Fits(old[i], node) ? old[i] : null;

            if (slot is null)
            {
                slot = Create(node);
                var reference = i > 0 ? old[i - 1].Dom : null;
                if (reference is null) Dom.Prepend(parent.Handle, slot.Dom.Handle);
                else Dom.InsertAfter(parent.Handle, slot.Dom.Handle, reference.Handle);

                if (i < old.Count) old.Insert(i, slot);
                else old.Add(slot);
            }

            Fill(slot, node, path, i, depth);
        }

        // The page has more children than the tree: drop the extra ones.
        while (old.Count > nodes.Count)
        {
            var last = old[old.Count - 1];
            Release(last);
            Dom.Remove(last.Dom.Handle);
            old.RemoveAt(old.Count - 1);
        }
    }

    /// <summary>True when the page holds the same kind of item, so it can stay.</summary>
    private static bool Fits(Slot slot, RenderNode node)
    {
        return node switch
        {
            ElementNode element => !slot.IsText && slot.Tag == element.Tag,
            TextNode => slot.IsText,
            _ => false,
        };
    }

    private Slot Create(RenderNode node)
    {
        if (node is ElementNode element)
        {
            var dom = Dom.Create(element.Tag);
            return new Slot { Dom = dom, Tag = element.Tag };
        }

        // Text beside other content needs a node of its own.
        return new Slot { Dom = Dom.Span(string.Empty), IsText = true };
    }

    private void Fill(Slot slot, RenderNode node, string path, int index, int depth)
    {
        if (node is TextNode text)
        {
            if (slot.Text == text.Text) return;
            slot.Text = text.Text;
            Dom.SetText(slot.Dom.Handle, text.Text);
            return;
        }

        var element = (ElementNode)node;

        // @ref on the element gives the page its DOM node, as Blazor does.
        element.Capture?.Invoke(new ElementReference(slot.Dom));

        SyncAttributes(slot, element);

        // A text-only element keeps one text, so the page reads like the markup.
        var only = TextOf(element.Children);
        if (only is not null)
        {
            DropChildren(slot);
            if (slot.Text == only) return;
            slot.Text = only;
            Dom.SetText(slot.Dom.Handle, only);
            return;
        }

        // The element had one text and now holds children: the text must go.
        if (slot.Text is not null)
        {
            slot.Text = null;
            Dom.SetText(slot.Dom.Handle, string.Empty);
        }

        // An element with no children on the page and none in the tree needs no
        // list and no path.
        var children = slot.HeldChildren;
        if (children is null && element.Children.Count == 0) return;

        var here = path + "/" + index;
        var nodes = Scratch(depth + 1);
        _tree.Flattened(element.Children, here, nodes);
        children ??= slot.Children;
        Sync(slot.Dom, children, nodes, here, depth + 1);

        // A select takes its value only after its options exist. The value went in
        // before them, so it goes in again now, or the page shows the first option.
        if (element.Tag == "select" && slot.HeldAttributes is not null &&
            slot.HeldAttributes.TryGetValue("value", out var chosen) && chosen is not null)
        {
            slot.Dom.SetAttr("value", chosen);
        }
    }

    private static void DropChildren(Slot slot)
    {
        var children = slot.HeldChildren;
        if (children is null) return;

        foreach (var child in children)
        {
            Release(child);
            Dom.Remove(child.Dom.Handle);
        }

        children.Clear();
    }

    /// <summary>
    /// Lets the page and the callback table go of a subtree that leaves the
    /// page, so a removed control does not stay in memory.
    /// </summary>
    private static void Release(Slot slot)
    {
        if (slot.HeldChildren is not null)
        {
            foreach (var child in slot.HeldChildren) Release(child);
        }

        if (slot.HeldBindings is not null)
        {
            foreach (var binding in slot.HeldBindings.Values) binding.Subscription.Dispose();
            slot.HeldBindings.Clear();
        }

        if (slot.HeldEvents is not null) slot.HeldEvents.Clear();
    }

    /// <summary>
    /// Puts the attributes of the tree on the page, and takes off the ones the
    /// tree no longer has. It walks the two lists and makes nothing, so a paint
    /// of a large page costs no memory for its attributes.
    /// </summary>
    private void SyncAttributes(Slot slot, ElementNode element)
    {
        var attributes = element.Attributes;

        foreach (var attribute in attributes)
        {
            if (attribute.Value is IEventCallback callback)
            {
                Bind(slot, attribute.Name, callback);
                continue;
            }

            var value = attribute.Value switch
            {
                null => null,
                bool flag => flag ? "true" : null,
                string literal => literal,
                _ => Convert.ToString(attribute.Value, CultureInfo.InvariantCulture),
            };

            if (value is null)
            {
                if (slot.HeldAttributes is not null && slot.HeldAttributes.Remove(attribute.Name))
                {
                    slot.Dom.RemoveAttr(attribute.Name);
                }

                continue;
            }

            if (slot.HeldAttributes is not null &&
                slot.HeldAttributes.TryGetValue(attribute.Name, out var was) && was == value) continue;

            slot.Dom.SetAttr(attribute.Name, value);
            slot.Attributes[attribute.Name] = value;
        }

        // A name the element no longer has goes off the page. The scan makes no
        // list, and the list of names is made only when one must go.
        // A handler the tree no longer has goes first: a button often carries no
        // plain attribute, so this must not wait for one.
        DropGoneHandlers(slot, attributes);

        var held = slot.HeldAttributes;
        if (held is null || held.Count == 0) return;

        List<string>? stale = null;
        foreach (var name in held.Keys)
        {
            if (HasValue(attributes, name)) continue;
            (stale ??= new List<string>()).Add(name);
        }

        if (stale is not null)
        {
            foreach (var name in stale)
            {
                slot.Dom.RemoveAttr(name);
                held.Remove(name);
            }
        }

    }

    /// <summary>
    /// Drops the listener and the callback of an event the tree no longer has. A
    /// control that loses a handler would otherwise keep its listener, and the
    /// callback would hold the control for the life of the page.
    /// </summary>
    private static void DropGoneHandlers(Slot slot, List<AttributeEntry> attributes)
    {
        var events = slot.HeldEvents;
        if (events is null || events.Count == 0) return;

        List<string>? gone = null;
        foreach (var name in events.Keys)
        {
            if (HasHandler(attributes, name)) continue;
            (gone ??= new List<string>()).Add(name);
        }

        if (gone is null) return;

        foreach (var name in gone)
        {
            events.Remove(name);
            if (slot.HeldBindings is not null && slot.HeldBindings.Remove(name, out var binding))
            {
                binding.Subscription.Dispose();
            }
        }
    }

    /// <summary>True when the element still carries this name as a plain value.</summary>
    private static bool HasValue(List<AttributeEntry> attributes, string name)
    {
        foreach (var attribute in attributes)
        {
            if (attribute.Name != name) continue;
            return attribute.Value is not IEventCallback;
        }

        return false;
    }

    /// <summary>True when the element still carries this name as a handler.</summary>
    private static bool HasHandler(List<AttributeEntry> attributes, string name)
    {
        foreach (var attribute in attributes)
        {
            if (attribute.Name != name) continue;
            return attribute.Value is IEventCallback;
        }

        return false;
    }

    /// <summary>
    /// Points the listener of one event at the callback of this paint. The slot
    /// stays between paints, and a new element, or a new instance of a control,
    /// can take the slot: a listener that kept the first callback would act on a
    /// control that the page no longer shows. The listener is made once and
    /// reads the callback of the slot when it fires.
    /// </summary>
    private void Bind(Slot slot, string name, IEventCallback callback)
    {
        slot.Events[name] = callback;

        // Razor names the attribute "onclick"; the page listens to "click".
        var eventName = name.StartsWith("on", StringComparison.Ordinal) ? name.Substring(2) : name;

        // A @bind callback, and a change handler, want the field text; any other
        // callback wants only the event.
        var kind = callback.IsTextBinder || callback.WantsText ? HandlerKind.Text
            : callback.WantsKey ? HandlerKind.Key
            : eventName == "toggle" && callback.WantsOpen ? HandlerKind.Open
            : eventName == "submit" ? HandlerKind.Submit
            : HandlerKind.Click;

        if (slot.Bindings.TryGetValue(name, out var was))
        {
            if (was.Kind == kind) return;

            // The same attribute now takes a different event path, so the old
            // listener cannot serve it.
            was.Subscription.Dispose();
        }

        Subscription subscription = kind switch
        {
            HandlerKind.Text => Dom.OnValue(slot.Dom.Handle, eventName, text => FireText(slot, name, text)),
            HandlerKind.Key => Dom.OnKey(slot.Dom.Handle, key => FireKey(slot, name, key)),
            // A details element changes itself, so the event carries the state
            // the element has now, and the handler needs no guess.
            HandlerKind.Open => Dom.OnOpen(slot.Dom.Handle, eventName, open => FireOpen(slot, name, open)),
            // A form's submit must not reload the page, so it takes the submit path.
            HandlerKind.Submit => Dom.OnSubmit(slot.Dom.Handle, () => FireClick(slot, name)),
            _ => Dom.OnEvent(slot.Dom.Handle, eventName, () => FireClick(slot, name)),
        };

        slot.Bindings[name] = new Binding(kind, subscription);
    }

    private void FireClick(Slot slot, string name)
    {
        if (!slot.Events.TryGetValue(name, out var callback)) return;
        callback.Fire();
        Paint();
    }

    private void FireText(Slot slot, string name, string? text)
    {
        if (!slot.Events.TryGetValue(name, out var callback)) return;
        callback.FireText(text);
        Paint();
    }

    private void FireKey(Slot slot, string name, string? key)
    {
        if (!slot.Events.TryGetValue(name, out var callback)) return;
        callback.FireKey(key);
        Paint();
    }

    private void FireOpen(Slot slot, string name, bool open)
    {
        if (!slot.Events.TryGetValue(name, out var callback)) return;
        callback.FireOpen(open);
        Paint();
    }

    /// <summary>All the text of a run of text children, or null when a child is not text.</summary>
    private static string? TextOf(List<RenderNode> children)
    {
        // Most elements hold no text, or one run of it, and neither needs a
        // builder.
        if (children.Count == 0) return null;
        if (children.Count == 1 && children[0] is TextNode single) return single.Text;

        var text = new StringBuilder();
        var any = false;

        foreach (var child in children)
        {
            if (child is MarkupNode blank && Blank(blank.Markup)) continue;
            if (child is not TextNode item) return null;

            text.Append(item.Text);
            any = true;
        }

        return any ? text.ToString() : null;
    }

    private static bool Blank(string text)
    {
        foreach (var c in text)
        {
            if (!char.IsWhiteSpace(c)) return false;
        }

        return true;
    }

    /// <summary>
    /// What the page holds for one item of the tree. Most items hold no handler
    /// and no child, so each map and list is made on its first use.
    /// </summary>
    private sealed class Slot
    {
        private Dictionary<string, string?>? _attributes;
        private Dictionary<string, IEventCallback>? _events;
        private Dictionary<string, Binding>? _bindings;
        private List<Slot>? _children;

        public DomNode Dom = null!;

        public string? Tag;

        public bool IsText;

        public string? Text;

        /// <summary>The attributes on the page, made on the first one.</summary>
        public Dictionary<string, string?> Attributes => _attributes ??= new(StringComparer.Ordinal);

        /// <summary>The attributes on the page, or null when it holds none.</summary>
        public Dictionary<string, string?>? HeldAttributes => _attributes;

        /// <summary>The callback of each event, as the latest paint gave it.</summary>
        public Dictionary<string, IEventCallback> Events => _events ??= new(StringComparer.Ordinal);

        /// <summary>The callbacks, or null when the page holds none.</summary>
        public Dictionary<string, IEventCallback>? HeldEvents => _events;

        /// <summary>The listener of each event, and the path it took.</summary>
        public Dictionary<string, Binding> Bindings => _bindings ??= new(StringComparer.Ordinal);

        /// <summary>The listeners, or null when the page holds none.</summary>
        public Dictionary<string, Binding>? HeldBindings => _bindings;

        /// <summary>The children on the page, made on the first one.</summary>
        public List<Slot> Children => _children ??= new();

        /// <summary>The children on the page, or null when it holds none.</summary>
        public List<Slot>? HeldChildren => _children;
    }

    /// <summary>How a listener reads its event.</summary>
    private enum HandlerKind
    {
        Click,
        Text,
        Key,
        Open,
        Submit,
    }

    /// <summary>A listener the page holds, kept so a change can drop it.</summary>
    private sealed class Binding
    {
        public Binding(HandlerKind kind, Subscription subscription)
        {
            Kind = kind;
            Subscription = subscription;
        }

        public HandlerKind Kind { get; }

        public Subscription Subscription { get; }
    }
}
