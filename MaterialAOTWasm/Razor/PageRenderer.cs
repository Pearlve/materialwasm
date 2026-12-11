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
public sealed class PageRenderer
{
    private readonly ComponentBase _component;
    private readonly DomNode _host;
    private readonly List<Slot> _slots = new();

    public PageRenderer(ComponentBase component)
    {
        _component = component;
        _host = Dom.Div();
    }

    /// <summary>Puts the page under a selector and paints it once.</summary>
    public void Mount(string selector)
    {
        Dom.Mount(selector, _host);
        Paint();
    }

    /// <summary>Builds the tree again and updates the page to match.</summary>
    public void Paint()
    {
        var builder = new RenderTreeBuilder();
        _component.Render(builder);

        var nodes = new List<RenderNode>();
        Flatten(builder.Root, nodes);
        Sync(_host, _slots, nodes);
    }

    /// <summary>Static markup becomes real nodes, so it can be compared like any other.</summary>
    private static void Flatten(IReadOnlyList<RenderNode> nodes, List<RenderNode> into)
    {
        foreach (var node in nodes)
        {
            switch (node)
            {
                case MarkupNode markup:
                    if (!Blank(markup.Markup)) Flatten(MarkupParser.Parse(markup.Markup), into);
                    break;

                case TextNode text:
                    if (!Blank(text.Text)) into.Add(text);
                    break;

                default:
                    into.Add(node);
                    break;
            }
        }
    }

    private void Sync(DomNode parent, List<Slot> old, List<RenderNode> nodes)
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

            Fill(slot, node);
        }

        // The page has more children than the tree: drop the extra ones.
        while (old.Count > nodes.Count)
        {
            var last = old[old.Count - 1];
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

    private void Fill(Slot slot, RenderNode node)
    {
        if (node is TextNode text)
        {
            if (slot.Text == text.Text) return;
            slot.Text = text.Text;
            Dom.SetText(slot.Dom.Handle, text.Text);
            return;
        }

        var element = (ElementNode)node;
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

        Sync(slot.Dom, slot.Children, Flattened(element.Children));
    }

    private static void DropChildren(Slot slot)
    {
        foreach (var child in slot.Children)
        {
            Dom.Remove(child.Dom.Handle);
        }

        slot.Children.Clear();
    }

    private void SyncAttributes(Slot slot, ElementNode element)
    {
        var wanted = new Dictionary<string, string?>(StringComparer.Ordinal);

        foreach (var attribute in element.Attributes)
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

            if (value is not null) wanted[attribute.Name] = value;
        }

        foreach (var pair in wanted)
        {
            if (slot.Attributes.TryGetValue(pair.Key, out var was) && was == pair.Value) continue;
            slot.Dom.SetAttr(pair.Key, pair.Value);
            slot.Attributes[pair.Key] = pair.Value;
        }

        foreach (var name in new List<string>(slot.Attributes.Keys))
        {
            if (wanted.ContainsKey(name)) continue;
            slot.Dom.RemoveAttr(name);
            slot.Attributes.Remove(name);
        }
    }

    private void Bind(Slot slot, string name, IEventCallback callback)
    {
        if (slot.Listeners.Contains(name)) return;
        slot.Listeners.Add(name);

        // Razor names the attribute "onclick"; the page listens to "click".
        var eventName = name.StartsWith("on", StringComparison.Ordinal) ? name.Substring(2) : name;

        // A @bind callback wants the field text; any other wants only the event.
        if (callback.IsTextBinder)
        {
            Dom.OnValue(slot.Dom.Handle, eventName, text => Binder(callback, text));
        }
        else
        {
            Dom.OnEvent(slot.Dom.Handle, eventName, () => Click(callback));
        }
    }

    private void Click(IEventCallback callback)
    {
        callback.Fire();
        Paint();
    }

    private void Binder(IEventCallback callback, string text)
    {
        callback.FireText(text);
        Paint();
    }

    private static List<RenderNode> Flattened(List<RenderNode> nodes)
    {
        var list = new List<RenderNode>();
        Flatten(nodes, list);
        return list;
    }

    /// <summary>All the text of a run of text children, or null when a child is not text.</summary>
    private static string? TextOf(List<RenderNode> children)
    {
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

    /// <summary>What the page holds for one item of the tree.</summary>
    private sealed class Slot
    {
        public DomNode Dom = null!;

        public string? Tag;

        public bool IsText;

        public string? Text;

        public Dictionary<string, string?> Attributes { get; } = new(StringComparer.Ordinal);

        public HashSet<string> Listeners { get; } = new(StringComparer.Ordinal);

        public List<Slot> Children { get; } = new();
    }
}
