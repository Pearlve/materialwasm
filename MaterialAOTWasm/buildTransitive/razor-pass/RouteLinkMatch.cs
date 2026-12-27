// The route link a page may use. The pass compiles a page against this, and the
// app compiles the same markup against the RouteLink in MaterialWasm. Nothing
// here ships to the browser.

using Microsoft.AspNetCore.Components;

namespace MaterialWasm;

/// <summary>How a route link finds its active state.</summary>
public enum RouteLinkMatch
{
    Exact,
    Prefix,
}
