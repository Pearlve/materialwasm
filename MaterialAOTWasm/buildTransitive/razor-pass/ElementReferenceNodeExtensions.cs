// The timer calls a page may make. The pass compiles a page against these, and
// the app compiles the same calls against the real Dom in MaterialAOTWasm.Base.
// Nothing here ships to the browser.

using System;
using Microsoft.AspNetCore.Components;

namespace MaterialWasm;

/// <summary>Reads the DOM node behind an element reference.</summary>
public static class ElementReferenceNodeExtensions
{
    public static DomNode Node(this ElementReference element) => null!;
}
