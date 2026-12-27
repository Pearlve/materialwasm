// The route link a page may use. The pass compiles a page against this, and the
// app compiles the same markup against the RouteLink in MaterialWasm. Nothing
// here ships to the browser.

using Microsoft.AspNetCore.Components;

namespace MaterialWasm;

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
