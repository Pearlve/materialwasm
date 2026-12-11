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

    // The parameters of each type, found once. The lookup walks the list because
    // an ahead-of-time build has no name index for GetProperty(name).
    private static readonly Dictionary<Type, Dictionary<string, PropertyInfo>> Writable = new();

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
            var here = path + "/" + i;

            switch (node)
            {
                case MarkupNode markup:
                    if (!Blank(markup.Markup)) Flatten(MarkupParser.Parse(markup.Markup), into, here);
                    break;

                case TextNode text:
                    if (!Blank(text.Text)) into.Add(text);
                    break;

                case ComponentNode component:
                    Flatten(Rendered(component, here), into, here);
                    break;

                default:
                    into.Add(node);
                    break;
            }
        }
    }

    /// <summary>The nodes of a run of children, with the path they sit under.</summary>
    public List<RenderNode> Flattened(List<RenderNode> nodes, string path)
    {
        var list = new List<RenderNode>();
        Flatten(nodes, list, path);
        return list;
    }

    /// <summary>Gives the component its parameters and asks it to render.</summary>
    private IReadOnlyList<RenderNode> Rendered(ComponentNode node, string path)
    {
        if (!_children.TryGetValue(path, out var instance) || instance.GetType() != node.Type)
        {
            instance = node.Create();
            _children[path] = instance;
        }

        var properties = Properties(node);
        foreach (var parameter in node.Parameters) Set(instance, properties, parameter.Key, parameter.Value);

        var builder = new RenderTreeBuilder();
        instance.Render(builder);
        return builder.Root;
    }

    /// <summary>The writable properties of a component's type, found once.</summary>
    private static Dictionary<string, PropertyInfo> Properties(ComponentNode node)
    {
        if (Writable.TryGetValue(node.Type, out var found)) return found;

        found = new Dictionary<string, PropertyInfo>(StringComparer.Ordinal);
        foreach (var item in node.Properties())
        {
            if (item.CanWrite) found[item.Name] = item;
        }

        Writable[node.Type] = found;
        return found;
    }

    /// <summary>
    /// Writes one parameter into the property the control marks for it. A name
    /// that no property takes is a mistake in the markup, so it stops the build
    /// instead of leaving the control with a value it never got.
    /// </summary>
    private static void Set(ComponentBase instance, Dictionary<string, PropertyInfo> properties, string name, object? value)
    {
        if (!properties.TryGetValue(name, out var property))
        {
            throw new InvalidOperationException(
                "The component " + instance.GetType().Name + " has no parameter named \"" + name + "\".");
        }

        if (value is null && property.PropertyType.IsValueType) return;
        property.SetValue(instance, value);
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
