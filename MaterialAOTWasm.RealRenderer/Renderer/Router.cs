using System;
using System.Collections.Generic;
using Microsoft.AspNetCore.Components;
using Microsoft.AspNetCore.Components.Rendering;

namespace MaterialWasm.Real;

/// <summary>
/// One entry of the generated route table: a template, the name of the layout,
/// and a factory that makes the page fragment. The factory opens the page type
/// directly, so the page needs no run-time type lookup.
/// </summary>
public sealed class RouteEntry
{
    public RouteEntry(string template, string? layout, Func<IReadOnlyDictionary<string, string>, RenderFragment> render)
    {
        Template = NormalizeTemplate(template);
        Layout = layout;
        Render = render ?? throw new ArgumentNullException(nameof(render));
        Specificity = CountLiteral(Template);
    }

    /// <summary>The route template, such as "/orders/{id}".</summary>
    public string Template { get; }

    /// <summary>The number of literal segments, so a literal route wins over a parameter route.</summary>
    public int Specificity { get; }

    /// <summary>The full name of the layout type, or null when the page has none.</summary>
    public string? Layout { get; }

    /// <summary>Makes the page fragment from the route values.</summary>
    public Func<IReadOnlyDictionary<string, string>, RenderFragment> Render { get; }

    /// <summary>True when the path fits this template, with the values it holds.</summary>
    public bool TryMatch(string path, out Dictionary<string, string> values)
    {
        var template = Segments(Template);
        var actual = Segments(path);
        values = new Dictionary<string, string>(StringComparer.Ordinal);

        if (template.Length != actual.Length) return false;

        for (var i = 0; i < template.Length; i++)
        {
            var part = template[i];

            if (part.Length > 1 && part[0] == '{' && part[^1] == '}')
            {
                var name = part.Substring(1, part.Length - 2).Trim();
                if (name.Length == 0 || name.IndexOf(':') >= 0 || name.IndexOf('?') >= 0 || name.IndexOf('*') >= 0) return false;
                values[name] = actual[i];
                continue;
            }

            if (!string.Equals(part, actual[i], StringComparison.OrdinalIgnoreCase)) return false;
        }

        return true;
    }

    private static int CountLiteral(string template)
    {
        var count = 0;
        foreach (var part in Segments(template))
        {
            if (part.Length > 1 && part[0] == '{' && part[^1] == '}') continue;
            count++;
        }

        return count;
    }

    private static string NormalizeTemplate(string template)
    {
        var text = (template ?? string.Empty).Trim();
        if (text.Length == 0 || text[0] != '/') text = "/" + text;
        while (text.Length > 1 && text.EndsWith("/", StringComparison.Ordinal)) text = text.Substring(0, text.Length - 1);
        return text;
    }

    /// <summary>The decoded parts of a path, with no leading or trailing slash.</summary>
    internal static string[] Segments(string path)
    {
        var text = path ?? string.Empty;
        var query = text.IndexOf('?');
        if (query >= 0) text = text.Substring(0, query);
        if (text.StartsWith("/", StringComparison.Ordinal)) text = text.Substring(1);
        if (text.EndsWith("/", StringComparison.Ordinal)) text = text.Substring(0, text.Length - 1);

        if (text.Length == 0) return Array.Empty<string>();

        var parts = text.Split('/');
        for (var i = 0; i < parts.Length; i++)
        {
            try { parts[i] = Uri.UnescapeDataString(parts[i]); }
            catch (UriFormatException) { }
        }

        return parts;
    }
}

/// <summary>
/// The hash router of the real component model. It reads the current hash,
/// matches a route, wraps the page in its layout, and shows the result. A change
/// of the hash moves to the new page, and the renderer disposes the old one.
/// </summary>
public sealed class Router : ComponentBase, IDisposable
{
    private IDisposable? _subscription;
    private RenderFragment? _view;

    /// <summary>The generated route table of the app.</summary>
    [Parameter] public IReadOnlyList<RouteEntry> Routes { get; set; } = Array.Empty<RouteEntry>();

    /// <summary>The generated layout table of the app.</summary>
    [Parameter] public Func<string?, RenderFragment, RenderFragment>? Layouts { get; set; }

    /// <summary>The content of a path that no route matches.</summary>
    [Parameter] public RenderFragment? NotFound { get; set; }

    protected override void OnInitialized()
    {
        _subscription = Dom.OnHashChange(Changed);
    }

    protected override void OnParametersSet()
    {
        Show();
    }

    protected override void BuildRenderTree(RenderTreeBuilder builder)
    {
        _view?.Invoke(builder);
    }

    /// <summary>Moves the page to another hash path, such as "/orders/42".</summary>
    public static void Navigate(string path)
    {
        var text = (path ?? string.Empty).Trim();
        if (text.Length == 0) text = "/";
        if (text[0] == '#') text = text.Substring(1);
        if (text.Length == 0 || text[0] != '/') text = "/" + text;
        Dom.SetHash("#" + text);
    }

    private void Changed()
    {
        _ = InvokeAsync(() =>
        {
            Show();
            StateHasChanged();
        });
    }

    private void Show()
    {
        var hash = Dom.CurrentHash() ?? string.Empty;

        // Only a hash path such as "#/orders/42" is a route. A plain anchor
        // such as "#details" keeps the page it belongs to.
        if (!hash.StartsWith("#/", StringComparison.Ordinal) && hash.Length > 0)
        {
            if (_view is not null) return;
            hash = "#/";
        }

        var path = hash.StartsWith("#/", StringComparison.Ordinal) ? hash.Substring(1) : "/";

        RouteEntry? match = null;
        Dictionary<string, string>? matchValues = null;
        var best = -1;
        foreach (var route in Routes)
        {
            if (!route.TryMatch(path, out var values)) continue;
            if (route.Specificity <= best) continue;
            match = route;
            matchValues = values;
            best = route.Specificity;
        }

        if (match is not null)
        {
            var page = match.Render(matchValues!);
            _view = Layouts is null ? page : Layouts(match.Layout, page);
            return;
        }

        _view = NotFound ?? Missing();
    }

    private static RenderFragment Missing() => builder =>
    {
        builder.OpenElement(0, "p");
        builder.AddAttribute(1, "class", "md-text");
        builder.AddContent(2, "No page matches this address.");
        builder.CloseElement();
    };

    public void Dispose()
    {
        _subscription?.Dispose();
        _subscription = null;
    }
}
