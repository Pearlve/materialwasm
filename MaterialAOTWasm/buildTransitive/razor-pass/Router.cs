// The route link a page may use. The pass compiles a page against this, and the
// app compiles the same markup against the real RouteLink in
// MaterialAOTWasm.RealRenderer. Nothing here ships to the browser.

using Microsoft.AspNetCore.Components;

namespace MaterialWasm.Real;

/// <summary>How a route link finds its active state.</summary>
public enum RouteLinkMatch
{
    Exact,
    Prefix,
}

/// <summary>The router calls a page may make, so a page compiles in the pass.</summary>
public static class Router
{
    public static void Navigate(string path)
    {
    }

    public static void SetQuery(string key, string? value)
    {
    }

    public static string QueryPath(string key, string? value) => string.Empty;
}

/// <summary>A stub of RouteLink, so a page that links to a route compiles in the pass.</summary>
public sealed class RouteLink : ComponentBase
{
    [Parameter] public string? Href { get; set; }

    [Parameter] public RenderFragment? ChildContent { get; set; }

    [Parameter] public string? Text { get; set; }

    [Parameter] public string? ClassName { get; set; }

    [Parameter] public string ActiveClass { get; set; } = "md-route-link--active";

    [Parameter] public RouteLinkMatch Match { get; set; } = RouteLinkMatch.Exact;

    [Parameter] public bool KeepQuery { get; set; }
}
