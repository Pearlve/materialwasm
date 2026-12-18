using System;
using System.Collections.Generic;

namespace MaterialWasm;

/// <summary>
/// Shows one part of the page to a person who fits the rule, and another part to
/// everybody else. A sign-in or a sign-out shows at once, because the control
/// listens to <see cref="Session.Changed"/>. This is the C# form of
/// <c>AuthorizeView</c> in ASP.NET Core.
///
/// The rule here keeps the page tidy, and does not guard the API: the API checks
/// every call itself.
/// </summary>
public sealed class AuthorizeView : IDisposable
{
    private readonly List<string> _roles = new();
    private string? _policy;
    private DomNode? _content;
    private DomNode? _other;
    private DomNode? _shown;
    private bool _hooked;

    /// <summary>The box that holds the part the page shows now.</summary>
    public DomNode Root { get; }

    /// <summary>True when the person who is signed in fits the rule now.</summary>
    public bool Allowed { get; private set; }

    public AuthorizeView()
    {
        Root = Dom.Div("md-authview");
        ControlSizeCss.ApplyDefault(Root);
        Allowed = Fits();

        // One listener for the life of the control, so every sign-in and every
        // sign-out shows at once and no page handler has to run.
        if (!_hooked)
        {
            Session.Changed += Changed;
            _hooked = true;
        }

        Show();
    }

    /// <summary>The part that a person who fits the rule sees.</summary>
    public AuthorizeView Add(DomNode content)
    {
        _content = content;
        Show();
        return this;
    }

    /// <summary>The part that the others see. With none, the box shows nothing.</summary>
    public AuthorizeView NotAuthorized(DomNode content)
    {
        _other = content;
        Show();
        return this;
    }

    /// <summary>True when any of the roles is enough.</summary>
    public AuthorizeView Roles(params string[] roles)
    {
        _roles.Clear();
        if (roles is not null)
        {
            foreach (var role in roles)
            {
                if (!string.IsNullOrEmpty(role)) _roles.Add(role);
            }
        }

        Refresh();
        return this;
    }

    /// <summary>True when the person fits the named rule, as <see cref="Policies"/> holds it.</summary>
    public AuthorizeView Policy(string? name)
    {
        _policy = string.IsNullOrEmpty(name) ? null : name;
        Refresh();
        return this;
    }

    /// <summary>Reads the session again, and shows the part it fits now.</summary>
    public AuthorizeView Refresh()
    {
        Allowed = Fits();
        Show();
        return this;
    }

    /// <summary>
    /// Takes the control off the page and stops its listener, so a page that
    /// makes one for a message leaves nothing behind.
    /// </summary>
    public AuthorizeView Remove()
    {
        if (_hooked)
        {
            Session.Changed -= Changed;
            _hooked = false;
        }

        _shown?.Detach();
        _shown = null;
        Root.Remove();
        return this;
    }

    /// <summary>
    /// Lets go of the listener and the page, so a view that leaves without a call
    /// to <see cref="Remove"/> leaves nothing behind.
    /// </summary>
    public void Dispose() => Remove();

    /// <summary>True when the person who signed in fits the roles and the rule.</summary>
    private bool Fits()
    {
        if (!Session.IsAuthenticated) return false;

        if (_roles.Count > 0)
        {
            var any = false;

            foreach (var role in _roles)
            {
                if (Session.InRole(role)) { any = true; break; }
            }

            if (!any) return false;
        }

        return _policy is null || Session.Fits(_policy);
    }

    /// <summary>Shows the part of the moment, and takes the other one away.</summary>
    private void Show()
    {
        var node = Allowed ? _content : _other;
        if (ReferenceEquals(node, _shown)) return;

        // Detach keeps the handlers of the part, so a second sign-in works the
        // same as the first.
        _shown?.Detach();
        _shown = node;
        if (node is not null) Root.Add(node);
    }

    private void Changed()
    {
        Allowed = Fits();
        Show();
    }
}
