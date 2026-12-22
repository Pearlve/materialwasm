using System;

namespace MaterialWasm;

/// <summary>
/// Shows the page only to a person who signed in, and a sign-in card to
/// everybody else. A 401 or a 403 from the API signs the person out, and the
/// gate shows the card again at once.
///
/// The gate keeps the page tidy, and does not guard the API: the API checks
/// every call itself.
/// </summary>
public sealed class PageGate : IDisposable
{
    private readonly SignInCard _card;
    private DomNode? _content;
    private DomNode? _login;
    private DomNode? _shown;
    private bool _hooked;

    /// <summary>The box that holds the part the page shows now.</summary>
    public DomNode Root { get; }

    /// <summary>True when a person signed in, so the page shows.</summary>
    public bool Open { get; private set; }

    /// <summary>
    /// The card a guest sees, so the page puts its own controls in
    /// <see cref="SignInCard.Extras"/> without building a whole screen.
    /// </summary>
    public SignInCard Card => _card;

    public PageGate()
    {
        Root = Dom.Div("md-pagegate");
        ControlSizeCss.ApplyDefault(Root);

        // A guest sees this card, and the gate swaps it for the page when the
        // API lets the person in.
        _card = new SignInCard("Sign in", "Sign in").Note("Enter your email and your password.");
        _login = _card.Root;

        Open = Session.IsAuthenticated;

        // One listener for the life of the gate, so a sign-in and a sign-out
        // both show at once, and no page handler has to run.
        Session.Changed += Changed;
        _hooked = true;

        Show();
    }

    /// <summary>The page itself.</summary>
    public PageGate Add(DomNode content)
    {
        _content = content;
        Show();
        return this;
    }

    /// <summary>A sign-in screen of your own. With none, the gate makes a card.</summary>
    public PageGate Login(DomNode view)
    {
        _login = view ?? _card.Root;
        Show();
        return this;
    }

    /// <summary>A hint under the name of the default card, such as the demo account.</summary>
    public PageGate Note(string text)
    {
        _card.Note(text ?? string.Empty);
        return this;
    }

    /// <summary>
    /// Asks the API who the person is, for a page that keeps a cookie: a live
    /// cookie opens the gate after a reload, and a 401 keeps it shut.
    /// </summary>
    public PageGate Check()
    {
        if (AuthApi.BaseUrl.Length > 0) AuthApi.Me();
        return this;
    }

    /// <summary>
    /// Takes the gate off the page and stops its listener, so a gate that leaves
    /// the page leaves nothing behind.
    /// </summary>
    public PageGate Remove()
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
    /// Lets go of the listener and the page, so a gate that leaves without a call
    /// to <see cref="Remove"/> leaves nothing behind.
    /// </summary>
    public void Dispose() => Remove();

    private void Changed()
    {
        Open = Session.IsAuthenticated;

        // The next person starts with two empty fields.
        if (!Open) _card.Clear();
        Show();
    }

    /// <summary>Shows the part of the moment, and takes the other one away.</summary>
    private void Show()
    {
        Open = Session.IsAuthenticated;

        var node = Open ? _content : _login;
        if (ReferenceEquals(node, _shown)) return;

        // Detach keeps the handlers of the part, so a second sign-in works the
        // same as the first.
        _shown?.Detach();
        _shown = node;
        if (node is not null) Root.Add(node);
    }
}
