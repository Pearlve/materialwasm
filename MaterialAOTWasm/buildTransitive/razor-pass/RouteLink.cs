// Razor pass stub for MaterialWasm.RouteLink. Nothing here ships to the browser.

using Microsoft.AspNetCore.Components;

namespace MaterialWasm;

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
