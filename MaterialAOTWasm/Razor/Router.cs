using System;
using System.Collections.Generic;
using System.Globalization;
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
    private readonly RoutePart[] _parts;
    private readonly bool _valid;

    public RouteEntry(string template, string? layout, Func<IReadOnlyDictionary<string, object>, RenderFragment> render)
    {
        Template = NormalizeTemplate(template);
        Layout = layout;
        Render = render ?? throw new ArgumentNullException(nameof(render));
        _valid = TryParse(Template, out _parts);
        Specificity = CountLiteral(_parts);
    }

    /// <summary>The route template, such as "/orders/{id:int}" or "/files/{*path}".</summary>
    public string Template { get; }

    /// <summary>The number of literal segments, so a literal route wins over a parameter route.</summary>
    public int Specificity { get; }

    /// <summary>The full name of the layout type, or null when the page has none.</summary>
    public string? Layout { get; }

    /// <summary>Makes the page fragment from the route values.</summary>
    public Func<IReadOnlyDictionary<string, object>, RenderFragment> Render { get; }

    /// <summary>True when the path fits this template, with the values it holds.</summary>
    public bool TryMatch(string path, out Dictionary<string, object> values)
    {
        values = new Dictionary<string, object>(StringComparer.OrdinalIgnoreCase);
        if (!_valid) return false;

        var actual = Segments(path);

        var catchAll = -1;
        for (var i = 0; i < _parts.Length; i++)
        {
            if (!_parts[i].CatchAll) continue;
            if (i != _parts.Length - 1) return false;
            catchAll = i;
        }

        if (catchAll >= 0)
        {
            if (actual.Length < catchAll) return false;

            for (var i = 0; i < catchAll; i++)
            {
                if (!Match(_parts[i], actual[i], values)) return false;
            }

            values[_parts[catchAll].Name!] = catchAll == actual.Length
                ? string.Empty
                : string.Join("/", actual, catchAll, actual.Length - catchAll);
            return true;
        }

        var required = _parts.Length;
        while (required > 0 && _parts[required - 1].Optional) required--;
        if (actual.Length < required || actual.Length > _parts.Length) return false;

        for (var i = 0; i < actual.Length; i++)
        {
            if (!Match(_parts[i], actual[i], values)) return false;
        }

        return true;
    }

    private static bool Match(RoutePart part, string text, Dictionary<string, object> values)
    {
        if (part.Name is null)
            return string.Equals(part.Literal, text, StringComparison.OrdinalIgnoreCase);

        if (!TryValue(part.Constraint, text, out var value)) return false;
        values[part.Name] = value!;
        return true;
    }

    private static bool TryValue(string constraint, string text, out object? value)
    {
        value = text;
        switch (constraint)
        {
            case "":
                return true;
            case "int":
                if (!int.TryParse(text, NumberStyles.AllowLeadingSign, CultureInfo.InvariantCulture, out var number)) return false;
                value = number;
                return true;
            case "long":
                if (!long.TryParse(text, NumberStyles.AllowLeadingSign, CultureInfo.InvariantCulture, out var big)) return false;
                value = big;
                return true;
            case "bool":
                if (!bool.TryParse(text, out var flag)) return false;
                value = flag;
                return true;
            case "double":
                if (!double.TryParse(text, NumberStyles.Float, CultureInfo.InvariantCulture, out var real)) return false;
                value = real;
                return true;
            case "decimal":
                if (!decimal.TryParse(text, NumberStyles.Number, CultureInfo.InvariantCulture, out var money)) return false;
                value = money;
                return true;
            case "guid":
                if (!Guid.TryParse(text, out var id)) return false;
                value = id;
                return true;
            default:
                return false;
        }
    }

    private static bool IsConstraint(string constraint) =>
        constraint.Length == 0 || constraint == "int" || constraint == "long" || constraint == "bool" ||
        constraint == "double" || constraint == "decimal" || constraint == "guid";

    private static string[] TemplateSegments(string template)
    {
        var text = template;
        if (text.StartsWith("/", StringComparison.Ordinal)) text = text.Substring(1);
        if (text.EndsWith("/", StringComparison.Ordinal)) text = text.Substring(0, text.Length - 1);
        return text.Length == 0 ? Array.Empty<string>() : text.Split('/');
    }

    private static bool TryParse(string template, out RoutePart[] parts)
    {
        var segments = TemplateSegments(template);
        var list = new List<RoutePart>(segments.Length);
        var optionalSeen = false;

        for (var i = 0; i < segments.Length; i++)
        {
            var segment = segments[i];
            if (segment.Length == 0) return Invalid(out parts);

            if (segment[0] != '{' && segment[^1] != '}')
            {
                if (segment.IndexOf('{') >= 0 || segment.IndexOf('}') >= 0) return Invalid(out parts);
                if (optionalSeen) return Invalid(out parts);
                list.Add(new RoutePart(segment, null, string.Empty, false, false));
                continue;
            }

            if (segment[0] != '{' || segment[^1] != '}' || segment.Length < 3) return Invalid(out parts);

            var body = segment.Substring(1, segment.Length - 2).Trim();
            if (body.Length == 0 || body.IndexOf('{') >= 0 || body.IndexOf('}') >= 0) return Invalid(out parts);

            var catchAll = body[0] == '*';
            if (catchAll) body = body.Substring(1).Trim();

            var optional = body.EndsWith("?", StringComparison.Ordinal);
            if (optional) body = body.Substring(0, body.Length - 1).Trim();
            if (catchAll && optional) return Invalid(out parts);

            var colon = body.IndexOf(':');
            var name = colon < 0 ? body : body.Substring(0, colon).Trim();
            var constraint = colon < 0 ? string.Empty : body.Substring(colon + 1).Trim();
            if (constraint.IndexOf(':') >= 0) return Invalid(out parts);
            if (name.Length == 0) return Invalid(out parts);

            foreach (var c in name)
            {
                if (!char.IsLetterOrDigit(c) && c != '_') return Invalid(out parts);
            }

            if (!IsConstraint(constraint)) return Invalid(out parts);

            if (catchAll)
            {
                if (optionalSeen || constraint.Length > 0 || i != segments.Length - 1) return Invalid(out parts);
                list.Add(new RoutePart(string.Empty, name, string.Empty, false, true));
                continue;
            }

            if (optional) optionalSeen = true;
            else if (optionalSeen) return Invalid(out parts);

            list.Add(new RoutePart(string.Empty, name, constraint, optional, false));
        }

        parts = list.ToArray();
        return true;
    }

    private static bool Invalid(out RoutePart[] parts)
    {
        parts = Array.Empty<RoutePart>();
        return false;
    }

    private static int CountLiteral(RoutePart[] parts)
    {
        var count = 0;
        foreach (var part in parts)
        {
            if (part.Name is null) count++;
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

    private readonly struct RoutePart
    {
        public RoutePart(string literal, string? name, string constraint, bool optional, bool catchAll)
        {
            Literal = literal;
            Name = name;
            Constraint = constraint;
            Optional = optional;
            CatchAll = catchAll;
        }

        public string Literal { get; }
        public string? Name { get; }
        public string Constraint { get; }
        public bool Optional { get; }
        public bool CatchAll { get; }
    }

    /// <summary>
    /// Adds the query values of a path, such as "?sort=name", as strings. A value
    /// that is missing, or has no "=", is empty. A repeated key keeps its first
    /// value, and a name that is already present, such as a route value, wins.
    /// </summary>
    internal static void AddQueryValues(string path, Dictionary<string, object> values)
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

/// <summary>What a guard decides for one page request.</summary>
public enum NavigationStep
{
    /// <summary>Shows the page.</summary>
    Allow,
    /// <summary>Stops the page before it renders.</summary>
    Stop,
    /// <summary>Sends the page to another path.</summary>
    Redirect,
}

/// <summary>The result of a navigation guard: allow, stop, or redirect.</summary>
public readonly struct NavigationResult
{
    private NavigationResult(NavigationStep step, string? path)
    {
        Step = step;
        Path = path;
    }

    /// <summary>The decision of the guard.</summary>
    public NavigationStep Step { get; }

    /// <summary>The new path for <see cref="NavigationStep.Redirect"/>.</summary>
    public string? Path { get; }

    /// <summary>Lets the page render.</summary>
    public static NavigationResult Allow => new(NavigationStep.Allow, null);

    /// <summary>Stops the page before it renders.</summary>
    public static NavigationResult Stop => new(NavigationStep.Stop, null);

    /// <summary>Sends the browser to another path, such as "/sign-in".</summary>
    public static NavigationResult Redirect(string path) =>
        new(NavigationStep.Redirect, Router.PathFor(path));
}

/// <summary>
/// Decides what happens to a page before it renders. The path has its query,
/// and the values hold the route values and the query values.
/// </summary>
public delegate NavigationResult NavigationGuard(string path, IReadOnlyDictionary<string, object> values);

/// <summary>
/// The hash router of the component model this repository owns. It reads the
/// current hash, matches a route, wraps the page in its layout, and shows the
/// result. A change of the hash moves to the new page, and the renderer
/// disposes the old one. The same source also compiles on the real model.
/// </summary>
public sealed partial class Router : ComponentBase, IDisposable
{
    private const int MaxRedirects = 10;
    private IDisposable? _subscription;
    private RenderFragment? _view;
    private string? _route;
    private string? _shownPath;
    private bool _suppressHash;
    private bool _stopped;

    /// <summary>The generated route table of the app.</summary>
    [Parameter] public IReadOnlyList<RouteEntry> Routes { get; set; } = Array.Empty<RouteEntry>();

    /// <summary>The generated layout table of the app.</summary>
    [Parameter] public Func<string?, RenderFragment, RenderFragment>? Layouts { get; set; }

    /// <summary>The content of a path that no route matches.</summary>
    [Parameter] public RenderFragment? NotFound { get; set; }

    /// <summary>The content shown when a guard stops a page.</summary>
    [Parameter] public RenderFragment? Stopped { get; set; }

    /// <summary>Old paths and the paths they send the browser to.</summary>
    [Parameter] public IReadOnlyDictionary<string, string>? Redirects { get; set; }

    /// <summary>
    /// Guards that run before a page renders. A guard returns Allow, Stop or
    /// Redirect. The first guard that is not Allow decides the result.
    /// </summary>
    [Parameter] public IReadOnlyList<NavigationGuard>? Guards { get; set; }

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
        if (_suppressHash) return;

        var path = PathFromHash(Dom.CurrentHash());
        if (!_stopped && path is not null && string.Equals(path, _shownPath, StringComparison.Ordinal)) return;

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

    private static string PathKey(string path)
    {
        var query = path.IndexOf('?');
        var route = query < 0 ? path : path.Substring(0, query);
        while (route.Length > 1 && route.EndsWith("/", StringComparison.Ordinal)) route = route.Substring(0, route.Length - 1);
        return route.Length == 0 ? "/" : route;
    }

    private static string RedirectPath(string target, string from)
    {
        var next = PathFor(target);
        if (next.IndexOf('?') >= 0) return next;
        var query = from.IndexOf('?');
        return query < 0 ? next : next + from.Substring(query);
    }

    private string? RedirectTarget(string path)
    {
        if (Redirects is null || Redirects.Count == 0) return null;
        var key = PathKey(path);
        foreach (var pair in Redirects)
        {
            if (string.IsNullOrEmpty(pair.Value)) continue;
            if (string.Equals(PathKey(PathFor(pair.Key)), key, StringComparison.OrdinalIgnoreCase))
                return pair.Value;
        }

        return null;
    }

    private RouteEntry? Match(string path, out Dictionary<string, object> values)
    {
        RouteEntry? match = null;
        values = new Dictionary<string, object>();
        var best = -1;
        foreach (var route in Routes)
        {
            if (!route.TryMatch(path, out var candidate)) continue;
            if (route.Specificity <= best) continue;
            match = route;
            values = candidate;
            best = route.Specificity;
        }

        return match;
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

        var redirected = false;
        var steps = 0;
        _stopped = false;

        while (true)
        {
            var target = RedirectTarget(path);
            if (target is not null)
            {
                if (++steps > MaxRedirects)
                {
                    _view = NotFound ?? Missing();
                    break;
                }

                path = RedirectPath(target, path);
                redirected = true;
                continue;
            }

            var match = Match(path, out var matchValues);
            if (match is null)
            {
                _view = NotFound ?? Missing();
                break;
            }

            // The guard sees the route values and the query values.
            RouteEntry.AddQueryValues(path, matchValues);

            var stop = false;
            var go = false;
            if (Guards is not null)
            {
                foreach (var guard in Guards)
                {
                    var result = guard(path, matchValues);
                    if (result.Step == NavigationStep.Allow) continue;

                    if (result.Step == NavigationStep.Redirect && result.Path is not null)
                    {
                        if (++steps > MaxRedirects)
                        {
                            _view = NotFound ?? Missing();
                            stop = true;
                            break;
                        }

                        path = RedirectPath(result.Path, path);
                        redirected = true;
                        go = true;
                        break;
                    }

                    _view = Stopped ?? NotFound ?? Missing();
                    _stopped = true;
                    stop = true;
                    break;
                }
            }

            if (stop) break;
            if (go) continue;

            var page = match.Render(matchValues);
            _view = Layouts is null ? page : Layouts(match.Layout, page);
            break;
        }

        var query = path.IndexOf('?');
        _route = query < 0 ? path : path.Substring(0, query);
        _shownPath = path;

        if (redirected)
        {
            var hash = "#" + path;
            if (!string.Equals(Dom.CurrentHash(), hash, StringComparison.Ordinal))
            {
                _suppressHash = true;
                try { Dom.SetHash(hash); }
                finally { _suppressHash = false; }
            }
        }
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
public sealed partial class RouteLink : ComponentBase, IDisposable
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
