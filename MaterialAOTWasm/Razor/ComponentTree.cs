using System;
using System.Collections.Generic;
using System.Reflection;
using Microsoft.AspNetCore.Components;
using Microsoft.AspNetCore.Components.Rendering;

namespace MaterialWasm;

/// <summary>
/// Turns what a page asked to render into one list of nodes: static markup
/// becomes real nodes, and a child component becomes the nodes it renders. The
/// instance of a child is kept between builds, so its own state stays, and its
/// parameters go in by name through the property the control marks for them.
/// </summary>
public sealed class ComponentTree
{
    // A child component keeps its instance between builds, so its own state stays.
    private readonly Dictionary<string, ComponentBase> _children = new(StringComparer.Ordinal);

    // The controls the page visited in this paint. A control that no paint uses
    // has left the page, so its clean-up runs and the page drops it.
    private readonly HashSet<string> _used = new(StringComparer.Ordinal);

    // The parameters of each type, found once. The lookup walks the list because
    // an ahead-of-time build has no name index for GetProperty(name).
    private static readonly Dictionary<Type, Parameters> Writable = new();

    // The nodes of each block of markup, read once. The markup of a page does not
    // change between paints, so a paint reads no markup again. A control that
    // builds markup from data, such as a chart, makes a new string on each paint,
    // so the table stops at a limit and reads the rest without keeping it.
    private static readonly Dictionary<string, List<RenderNode>> Parsed = new(StringComparer.Ordinal);

    /// <summary>The most blocks of markup the table keeps.</summary>
    private const int ParsedLimit = 1024;

    /// <summary>
    /// Starts a paint. Every control that the paint renders is marked as used.
    /// A control under an element is rendered while the page is filled, not in
    /// <see cref="Build"/>, so the mark must last for the whole paint.
    /// </summary>
    public void BeginPaint() => _used.Clear();

    /// <summary>
    /// Ends a paint. A control that the paint did not use has left the page: its
    /// clean-up runs once and the page drops it, so a listener or a timer of a
    /// dead control does not stay.
    /// </summary>
    public void EndPaint()
    {
        if (_used.Count == _children.Count) return;

        List<string>? gone = null;
        foreach (var pair in _children)
        {
            if (_used.Contains(pair.Key)) continue;
            (gone ??= new List<string>()).Add(pair.Key);
        }

        if (gone is null) return;

        foreach (var key in gone)
        {
            if (!_children.Remove(key, out var instance)) continue;
            if (instance is IDisposable disposable) disposable.Dispose();
        }
    }

    /// <summary>
    /// Runs the clean-up of every child control and drops them all, for a page
    /// that leaves the screen. The instances are copied first, because a
    /// clean-up may ask for a paint, and the tree must not change while it is
    /// walked.
    /// </summary>
    public void Dispose()
    {
        if (_children.Count == 0)
        {
            _used.Clear();
            return;
        }

        var instances = new List<ComponentBase>(_children.Values);
        _children.Clear();
        _used.Clear();

        foreach (var instance in instances)
        {
            if (instance is IDisposable disposable) disposable.Dispose();
        }
    }

    /// <summary>Builds the page and gives back the nodes it renders.</summary>
    public List<RenderNode> Build(ComponentBase root)
    {
        var builder = new RenderTreeBuilder();
        root.Render(builder);

        var nodes = new List<RenderNode>();
        Flatten(builder.Root, nodes, string.Empty);
        return nodes;
    }

    /// <summary>
    /// The path of a node is its place in the tree, which keeps the right child
    /// instance across builds.
    /// </summary>
    public void Flatten(IReadOnlyList<RenderNode> nodes, List<RenderNode> into, string path)
    {
        for (var i = 0; i < nodes.Count; i++)
        {
            var node = nodes[i];

            switch (node)
            {
                case MarkupNode markup:
                    if (!Blank(markup.Markup)) Flatten(ParseOnce(markup.Markup), into, path + "/" + i);
                    break;

                case TextNode text:
                    if (!Blank(text.Text)) into.Add(text);
                    break;

                case ComponentNode component:
                {
                    // Only a control needs its place in the tree, so a plain node
                    // of the page costs no string.
                    var here = path + "/" + i;
                    Flatten(Rendered(component, here), into, here);
                    break;
                }

                default:
                    into.Add(node);
                    break;
            }
        }
    }

    /// <summary>The nodes of one block of markup, read on the first paint only.</summary>
    private static List<RenderNode> ParseOnce(string markup)
    {
        if (Parsed.TryGetValue(markup, out var found)) return found;

        found = MarkupParser.Parse(markup);
        if (Parsed.Count >= ParsedLimit) return found;

        Parsed[markup] = found;
        return found;
    }

    /// <summary>
    /// The nodes of a run of children, with the path they sit under, written into
    /// a list the caller gives. The renderer keeps one list for each depth, so a
    /// paint makes no list for each element.
    /// </summary>
    public void Flattened(List<RenderNode> nodes, string path, List<RenderNode> into)
    {
        into.Clear();
        Flatten(nodes, into, path);
    }

    /// <summary>Gives the component its parameters and asks it to render.</summary>
    private IReadOnlyList<RenderNode> Rendered(ComponentNode node, string path)
    {
        // The path alone is not enough: a control and the first control it renders
        // can sit at the same place in the page, so one would overwrite the other
        // on every paint and both would start again. The type and the sequence of
        // the node make the key its own, and both stay the same between paints.
        var key = path + "|" + node.Type.Name + "|" + node.Sequence;
        _used.Add(key);

        var known = _children.TryGetValue(key, out var instance);
        if (!known || instance!.GetType() != node.Type)
        {
            instance = node.Create();
            _children[key] = instance;
        }

        var properties = Properties(node);
        foreach (var parameter in node.Parameters) Set(instance, properties, parameter.Key, parameter.Value);

        // A control sets up once, here: a listener for the session, a timer, a
        // call to the API. The step runs one time for each instance.
        instance.NotifyInitialized();

        // A control that keeps a copy of a parameter, such as a field's value, reads
        // it here. Without this step the control shows the default it started with.
        instance.NotifyParametersSet();

        var builder = new RenderTreeBuilder();
        instance.Render(builder);
        return builder.Root;
    }

    /// <summary>The parameters of a component's type, found once.</summary>
    private static Parameters Properties(ComponentNode node)
    {
        if (Writable.TryGetValue(node.Type, out var found)) return found;

        found = new Parameters();
        foreach (var item in node.Properties())
        {
            if (!item.CanWrite) continue;

            // The property that takes every name the control does not know, as
            // [Parameter(CaptureUnmatchedValues = true)] marks it.
            var attribute = item.GetCustomAttribute<ParameterAttribute>();
            if (attribute is not null && attribute.CaptureUnmatchedValues)
            {
                found.Capture = item;
                continue;
            }

            found.Named[item.Name] = item;
        }

        Writable[node.Type] = found;
        return found;
    }

    /// <summary>
    /// Writes one parameter into the property the control marks for it. A name
    /// that no property takes goes to the property that captures the rest, as an
    /// attribute on the control. A control with no such property stops the build,
    /// because the value would otherwise vanish.
    /// </summary>
    private static void Set(ComponentBase instance, Parameters parameters, string name, object? value)
    {
        if (parameters.Named.TryGetValue(name, out var property))
        {
            if (value is null && property.PropertyType.IsValueType) return;
            property.SetValue(instance, value);
            return;
        }

        if (parameters.Capture is null)
        {
            throw new InvalidOperationException(
                "The component " + instance.GetType().Name + " has no parameter named \"" + name + "\".");
        }

        Capture(instance, parameters.Capture, name, value);
    }

    /// <summary>Adds one name to the attributes the control captures, and keeps the rest.</summary>
    private static void Capture(ComponentBase instance, PropertyInfo property, string name, object? value)
    {
        var attributes = new Dictionary<string, object>(StringComparer.Ordinal);

        if (property.GetValue(instance) is IReadOnlyDictionary<string, object> current)
        {
            foreach (var pair in current) attributes[pair.Key] = pair.Value;
        }

        attributes[name] = value!;
        property.SetValue(instance, attributes);
    }

    /// <summary>What a component's type takes: the named parameters and the one that captures the rest.</summary>
    private sealed class Parameters
    {
        public Dictionary<string, PropertyInfo> Named { get; } = new(StringComparer.Ordinal);

        public PropertyInfo? Capture { get; set; }
    }

    private static bool Blank(string text)
    {
        foreach (var c in text)
        {
            if (!char.IsWhiteSpace(c)) return false;
        }

        return true;
    }
}
