// The route link a page may use. The pass compiles a page against this, and the
// app compiles the same markup against the real RouteLink in
// MaterialAOTWasm.RealRenderer. Nothing here ships to the browser.

using Microsoft.AspNetCore.Components;

namespace MaterialWasm.Real;

/// <summary>A stub of RouteLink, so a page that links to a route compiles in the pass.</summary>
public sealed class RouteLink : ComponentBase
{
    [Parameter] public string? Href { get; set; }

    [Parameter] public RenderFragment? ChildContent { get; set; }

    [Parameter] public string? Text { get; set; }

    [Parameter] public string? ClassName { get; set; }

    [Parameter] public string ActiveClass { get; set; } = "md-route-link--active";
}
