using System;
using System.Collections.Generic;
using System.Reflection;
using System.Threading.Tasks;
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
    // A child component keeps its instance between builds, so its own state stays,
    // with the nodes of the last paint that it showed.
    private readonly Dictionary<string, Child> _children = new(StringComparer.Ordinal);

    // The controls the page visited in this paint. A control that no paint uses
    // has left the page, so its clean-up runs and the page drops it.
    private readonly HashSet<string> _used = new(StringComparer.Ordinal);

    // The controls this paint showed, in the order the page found them. Each one
    // gets its after-render step once the page holds the new tree.
    private readonly List<ComponentBase> _rendered = new();

    // The async work that has not ended yet: a step or a clean-up. The tree keeps
    // each task, so one that ends later is checked, and its failure is reported.
    private readonly List<Pending> _pending = new();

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
    public void BeginPaint()
    {
        _used.Clear();
        _rendered.Clear();
        CheckPending();
    }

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
            if (!_children.Remove(key, out var child)) continue;
            Stop(child.Instance);
        }
    }

    /// <summary>
    /// Runs the page's own setup step, before its first paint. The page takes the
    /// step the way a child does, so a failure shows in its console as well.
    /// </summary>
    public void Start(ComponentBase page)
    {
        Watch(page.NotifyInitialized(), "OnInitializedAsync", page);
    }

    /// <summary>
    /// Runs the after-render step of every control that this paint showed,
    /// after the page holds the new tree. A control that reads an element here
    /// gets the element of this paint, as Blazor has it.
    /// </summary>
    public void AfterPaint()
    {
        if (_rendered.Count == 0) return;

        foreach (var control in _rendered)
        {
            Watch(control.NotifyAfterRender(), "OnAfterRenderAsync", control);
        }

        _rendered.Clear();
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

        var instances = new List<ComponentBase>(_children.Count);
        foreach (var child in _children.Values) instances.Add(child.Instance);

        _children.Clear();
        _used.Clear();
        _rendered.Clear();

        foreach (var instance in instances) Stop(instance);
        CheckPending();
        _pending.Clear();
    }

    /// <summary>
    /// Runs the clean-up of one control. A control that takes an async clean-up
    /// uses that one, as Blazor does. This page has no task loop, so the call
    /// runs up to its first await: keep the clean-up synchronous to be sure that
    /// all of it runs.
    /// </summary>
    private void Stop(ComponentBase instance)
    {
        if (instance is IAsyncDisposable asynchronous)
        {
            Watch(asynchronous.DisposeAsync().AsTask(), "DisposeAsync", instance);
            return;
        }

        if (instance is IDisposable disposable) disposable.Dispose();
    }

    /// <summary>
    /// Takes the task of one async step. A step that failed is reported at once,
    /// and one that is still running waits until a paint sees it end. A step that
    /// ended well needs nothing, so it costs no object and no string.
    /// </summary>
    private void Watch(Task? work, string step, ComponentBase control)
    {
        if (work is null || work.IsCompletedSuccessfully) return;

        if (!work.IsCompleted)
        {
            _pending.Add(new Pending(work, step, control));
            return;
        }

        Report(work, step, control);
    }

    /// <summary>Reports the steps that ended since the last paint.</summary>
    private void CheckPending()
    {
        if (_pending.Count == 0) return;

        for (var i = _pending.Count - 1; i >= 0; i--)
        {
            var item = _pending[i];
            if (!item.Work.IsCompleted) continue;

            _pending.RemoveAt(i);
            if (!item.Work.IsCompletedSuccessfully) Report(item.Work, item.Step, item.Control);
        }
    }

    /// <summary>
    /// Makes a failed step visible in the page's console. Without this a control
    /// that throws in an async step changes nothing, and nobody sees why.
    /// </summary>
    private static void Report(Task work, string step, ComponentBase control)
    {
        var error = work.Exception?.GetBaseException();
        var said = error is null ? "no error" : error.Message;
        Dom.Error("[page] " + control.GetType().Name + "." + step + " failed: " + said);
    }

    /// <summary>One async step that has not ended: its task and the name to report.</summary>
    private sealed class Pending
    {
        public Pending(Task work, string step, ComponentBase control)
        {
            Work = work;
            Step = step;
            Control = control;
        }

        public Task Work { get; }

        public string Step { get; }

        public ComponentBase Control { get; }
    }

    /// <summary>Builds the page and gives back the nodes it renders.</summary>
    public List<RenderNode> Build(ComponentBase root)
    {
        var builder = new RenderTreeBuilder();
        root.Render(builder);

        var nodes = new List<RenderNode>();
        Flatten(builder.Root, nodes, string.Empty);

        // The page itself has no ShouldRender: it paints on every request. Its
        // after-render step runs once for each paint.
        _rendered.Add(root);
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

        var known = _children.TryGetValue(key, out var child);
        if (!known || child!.Instance.GetType() != node.Type)
        {
            child = new Child(node.Create());
            _children[key] = child;
        }

        var instance = child.Instance;

        var properties = Properties(node);
        foreach (var parameter in node.Parameters) Set(instance, properties, parameter.Key, parameter.Value);

        // A control sets up once, here: a listener for the session, a timer, a
        // call to the API. The step runs one time for each instance.
        Watch(instance.NotifyInitialized(), "OnInitializedAsync", instance);

        // A control that keeps a copy of a parameter, such as a field's value, reads
        // it here. Without this step the control shows the default it started with.
        Watch(instance.NotifyParametersSet(), "OnParametersSetAsync", instance);

        // @ref on the control gives the page its instance, as Blazor does after
        // the control renders. The page can then call a method of the control.
        node.Capture?.Invoke(instance);

        // A control can keep the tree of its last paint, as Blazor's ShouldRender
        // does. The page then shows that tree again, and the control gets no
        // after-render step, because it did not paint.
        if (child.Nodes is not null && !instance.WantsPaint()) return child.Nodes;

        var builder = new RenderTreeBuilder();
        instance.Render(builder);
        child.Nodes = builder.Root;

        _rendered.Add(instance);
        return child.Nodes;
    }

    /// <summary>One control of the page: its instance, and the tree it showed last.</summary>
    private sealed class Child
    {
        public Child(ComponentBase instance) => Instance = instance;

        public ComponentBase Instance { get; }

        /// <summary>The nodes of the last paint, so a paint it refuses still shows them.</summary>
        public IReadOnlyList<RenderNode>? Nodes { get; set; }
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
        // A control keeps its captured attributes in one dictionary it already
        // holds, so a paint that only sets a value writes into it instead of
        // making a new dictionary and copying every pair into it. The control
        // reads the dictionary itself, so writing into it is the same as giving
        // it a new one with the same contents.
        if (property.GetValue(instance) is Dictionary<string, object> current)
        {
            current[name] = value!;
            return;
        }

        var attributes = new Dictionary<string, object>(StringComparer.Ordinal);

        if (property.GetValue(instance) is IReadOnlyDictionary<string, object> existing)
        {
            foreach (var pair in existing) attributes[pair.Key] = pair.Value;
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
