using System;
using System.Collections.Generic;
using Microsoft.AspNetCore.Components;
using Microsoft.AspNetCore.Components.Rendering;

namespace MaterialWasm;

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
        values = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);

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

    /// <summary>
    /// Adds the query values of a path, such as "?sort=name", as strings. A value
    /// that is missing, or has no "=", is empty. A repeated key keeps its first
    /// value, and a name that is already present, such as a route value, wins.
    /// </summary>
    internal static void AddQueryValues(string path, Dictionary<string, string> values)
    {
        var start = path.IndexOf('?');
        if (start < 0) return;

        foreach (var pair in path.Substring(start + 1).Split('&'))
        {
            if (pair.Length == 0) continue;
            var equals = pair.IndexOf('=');
            var key = Decode(equals < 0 ? pair : pair.Substring(0, equals));
            if (key.Length == 0 || values.ContainsKey(key)) continue;
            values[key] = Decode(equals < 0 ? string.Empty : pair.Substring(equals + 1));
        }
    }

    internal static string Decode(string text)
    {
        var plus = text.Replace('+', ' ');
        try { return Uri.UnescapeDataString(plus); }
        catch (UriFormatException) { return plus; }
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
/// The hash router of the component model this repository owns. It reads the
/// current hash, matches a route, wraps the page in its layout, and shows the
/// result. A change of the hash moves to the new page, and the renderer
/// disposes the old one. The same source also compiles on the real model.
/// </summary>
public sealed class Router : ComponentBase, IDisposable
{
    private IDisposable? _subscription;
    private RenderFragment? _view;
    private string? _route;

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
        Dom.SetHash("#" + PathFor(path));
    }

    /// <summary>
    /// Moves the page to the current path with one query value set, or removed
    /// when the value is null. The other query values stay as they are.
    /// </summary>
    public static void SetQuery(string key, string? value)
    {
        if (string.IsNullOrEmpty(key)) return;

        var next = "#" + QueryPath(key, value);
        if (Dom.CurrentHash() != next) Dom.SetHash(next);
    }

    /// <summary>
    /// The current path with one query value set, or removed when the value is
    /// null. The key matches without regard to case, the key and value are
    /// URL-encoded, and the other query values stay as they are.
    /// </summary>
    public static string QueryPath(string key, string? value)
    {
        var path = PathFromHash(Dom.CurrentHash()) ?? "/";
        if (string.IsNullOrEmpty(key)) return path;

        var start = path.IndexOf('?');
        var route = start < 0 ? path : path.Substring(0, start);
        var pairs = new List<string>();

        if (start >= 0)
        {
            foreach (var pair in path.Substring(start + 1).Split('&'))
            {
                if (pair.Length == 0) continue;
                var equals = pair.IndexOf('=');
                var name = RouteEntry.Decode(equals < 0 ? pair : pair.Substring(0, equals));
                if (string.Equals(name, key, StringComparison.OrdinalIgnoreCase)) continue;
                pairs.Add(pair);
            }
        }

        if (value is not null)
            pairs.Add(Uri.EscapeDataString(key) + "=" + Uri.EscapeDataString(value));

        return pairs.Count == 0 ? route : route + "?" + string.Join("&", pairs);
    }

    internal static string PathFor(string? path)
    {
        var text = (path ?? string.Empty).Trim();
        if (text.Length == 0) return "/";
        if (text[0] == '#') text = text.Substring(1);
        if (text.Length == 0) return "/";
        if (text[0] != '/') text = "/" + text;
        return text;
    }

    internal static string? PathFromHash(string? hash)
    {
        var text = hash ?? string.Empty;
        if (text.Length == 0) return "/";
        if (!text.StartsWith("#/", StringComparison.Ordinal)) return null;
        return text.Substring(1);
    }

    private void Changed()
    {
        _ = InvokeAsync(() =>
        {
            var previous = _route;
            Show();
            StateHasChanged();

            // A new route starts at its heading, at the top of the page. A
            // query change keeps the page, so focus and scroll stay as they are.
            if (_route is not null && !string.Equals(_route, previous, StringComparison.OrdinalIgnoreCase))
            {
                Dom.FocusHeading();
                Dom.ScrollToTop();
            }
        });
    }

    private void Show()
    {
        var path = PathFromHash(Dom.CurrentHash());

        // Only a hash path such as "#/orders/42" is a route. A plain anchor
        // such as "#details" keeps the page it belongs to.
        if (path is null)
        {
            if (_view is not null) return;
            path = "/";
        }

        var query = path.IndexOf('?');
        _route = query < 0 ? path : path.Substring(0, query);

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
            RouteEntry.AddQueryValues(path, matchValues!);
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

/// <summary>How a route link finds its active state.</summary>
public enum RouteLinkMatch
{
    /// <summary>The current path is the same as the link path.</summary>
    Exact,
    /// <summary>The current path is the link path or a page below it.</summary>
    Prefix,
}

/// <summary>
/// A link to a hash route. It sets "#/..." as the href and marks the link as
/// active while the current route matches the link path.
/// </summary>
public sealed class RouteLink : ComponentBase, IDisposable
{
    private IDisposable? _subscription;
    private string _path = "/";

    /// <summary>The route path of the link, such as "/orders/42".</summary>
    [Parameter] public string? Href { get; set; }

    /// <summary>The content of the link.</summary>
    [Parameter] public RenderFragment? ChildContent { get; set; }

    /// <summary>The text of the link, when the page passes no content.</summary>
    [Parameter] public string? Text { get; set; }

    /// <summary>Any extra class.</summary>
    [Parameter] public string? ClassName { get; set; }

    /// <summary>The class added while the link is active.</summary>
    [Parameter] public string ActiveClass { get; set; } = "md-route-link--active";

    /// <summary>
    /// Exact marks the link active on its own path only. Prefix marks it active
    /// on its path and on every page below it, such as /accounts/42 for /accounts.
    /// </summary>
    [Parameter] public RouteLinkMatch Match { get; set; } = RouteLinkMatch.Exact;

    /// <summary>
    /// True keeps the query values of the current address on the link, when the
    /// link path has no query of its own.
    /// </summary>
    [Parameter] public bool KeepQuery { get; set; }

    protected override void OnInitialized()
    {
        _path = Router.PathFromHash(Dom.CurrentHash()) ?? "/";
        _subscription = Dom.OnHashChange(Changed);
    }

    protected override void BuildRenderTree(RenderTreeBuilder builder)
    {
        var active = IsActive();
        builder.OpenElement(0, "a");
        builder.AddAttribute(1, "href", "#" + HrefPath());
        builder.AddAttribute(2, "class", Css(active));
        builder.AddAttribute(3, "aria-current", active ? "page" : null);
        if (ChildContent is not null) builder.AddContent(4, ChildContent);
        else if (Text is not null) builder.AddContent(5, Text);
        builder.CloseElement();
    }

    private string HrefPath()
    {
        var path = Router.PathFor(Href);
        if (!KeepQuery || path.IndexOf('?') >= 0) return path;

        var current = Router.PathFromHash(Dom.CurrentHash());
        var start = current?.IndexOf('?') ?? -1;
        return start < 0 ? path : path + current!.Substring(start);
    }

    private bool IsActive()
    {
        var target = RouteEntry.Segments(Router.PathFor(Href));
        var current = RouteEntry.Segments(_path);
        if (Match == RouteLinkMatch.Exact ? target.Length != current.Length : target.Length > current.Length) return false;

        for (var i = 0; i < target.Length; i++)
        {
            if (!string.Equals(target[i], current[i], StringComparison.OrdinalIgnoreCase)) return false;
        }

        return true;
    }

    private string Css(bool active)
    {
        var css = "md-route-link";
        if (active && !string.IsNullOrEmpty(ActiveClass)) css += " " + ActiveClass;
        if (!string.IsNullOrEmpty(ClassName)) css += " " + ClassName;
        return css;
    }

    private void Changed()
    {
        var path = Router.PathFromHash(Dom.CurrentHash());
        if (path is null || path == _path) return;

        _path = path;
        _ = InvokeAsync(StateHasChanged);
    }

    public void Dispose()
    {
        _subscription?.Dispose();
        _subscription = null;
    }
}
