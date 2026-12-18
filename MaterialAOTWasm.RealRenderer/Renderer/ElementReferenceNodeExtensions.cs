using System;
using System.Collections.Generic;
using MaterialWasm;
using Microsoft.AspNetCore.Components;

namespace MaterialWasm;

/// <summary>Maps the id of a real ElementReference to the DOM node of its element.</summary>
public static class ElementReferenceNodeExtensions
{
    private static readonly Dictionary<string, DomNode> Nodes = new(StringComparer.Ordinal);

    internal static void Set(string id, DomNode node) => Nodes[id] = node;

    public static DomNode Node(this ElementReference element) =>
        Nodes.TryGetValue(element.Id, out var node)
            ? node
            : throw new InvalidOperationException("The element reference has no DOM node yet.");
}
