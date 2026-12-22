using System;

namespace MaterialWasm;

/// <summary>
/// A card with an email field, a password field and a button, which sends them
/// to the API and fills <see cref="Session"/>. The API says whether the person
/// may come in, and whether it keeps a cookie or gives a token; this card only
/// shows the form and the answer.
/// </summary>
public sealed class SignInCard
{
    private readonly DomNode _title;
    private readonly DomNode _note;
    private readonly DomNode _email;
    private readonly DomNode _password;
    private readonly DomNode _submit;
    private readonly DomNode _error;
    private readonly DomNode _busyLine;

    private Action<User>? _signed;
    private Action<string>? _failed;
    private bool _busy;

    public DomNode Root { get; }

    /// <summary>
    /// A slot for controls of your own, such as a second way in or a link for a
    /// forgotten password. It sits under the two fields and above the button,
    /// and it takes no room while it holds nothing.
    /// </summary>
    public DomNode Extras { get; }

    /// <summary>The last text the card showed as an error, or null.</summary>
    public string? Error { get; private set; }

    /// <summary>The field of the email, for a page that fills it or a test.</summary>
    public DomNode EmailInput => _email;

    /// <summary>The field of the password, for a page that fills it or a test.</summary>
    public DomNode PasswordInput => _password;

    /// <summary>True while the card waits for the API.</summary>
    public bool Busy => _busy;

    public SignInCard(string title = "Sign in", string action = "Sign in")
    {
        Root = Dom.Div("md-signin");
        ControlSizeCss.ApplyDefault(Root);
        Root.Role("form");

        _title = Dom.Create("h2", "md-signin__title", title);
        Root.Add(_title);

        _note = Dom.Paragraph("md-signin__note", string.Empty);
        _note.SetAttr("hidden", string.Empty);
        Root.Add(_note);

        Root.Add(Field("Email", "email", "username", out _email));
        Root.Add(Field("Password", "password", "current-password", out _password));

        Extras = Dom.Div("md-signin__extras");
        Root.Add(Extras);

        _submit = Dom.Create("button", "md-button md-button--filled md-signin__submit", action);
        _submit.SetAttr("type", "button");
        _submit.On("click", () => Submit());
        Root.Add(_submit);

        _busyLine = Dom.Span("md-signin__busy", "Signing in…");
        _busyLine.SetAttr("hidden", string.Empty);
        Root.Add(_busyLine);

        _error = Dom.Create("p", "md-signin__error");
        _error.Role("alert");
        _error.SetAttr("hidden", string.Empty);
        Root.Add(_error);

        // Enter in either field sends the form, as a browser does.
        _email.OnKeyDown("Enter", () => Submit());
        _password.OnKeyDown("Enter", () => Submit());
    }

    /// <summary>The name of the card.</summary>
    public SignInCard Title(string text)
    {
        _title.SetText(text ?? string.Empty);
        return this;
    }

    /// <summary>A line under the name, for the address of the API or a hint.</summary>
    public SignInCard Note(string text)
    {
        _note.SetText(text ?? string.Empty);
        _note.SetAttr("hidden", string.IsNullOrEmpty(text) ? string.Empty : null);
        return this;
    }

    /// <summary>The name of the button.</summary>
    public SignInCard ActionLabel(string text)
    {
        _submit.SetText(text ?? string.Empty);
        return this;
    }

    /// <summary>Runs with the person when the API lets them in.</summary>
    public SignInCard OnSignIn(Action<User> done)
    {
        _signed = done;
        return this;
    }

    /// <summary>Runs with the text of the card when the API says no.</summary>
    public SignInCard OnError(Action<string> done)
    {
        _failed = done;
        return this;
    }

    /// <summary>Puts a text in the field of the email, for a page that fills it.</summary>
    public SignInCard Email(string text)
    {
        _email.Value = text ?? string.Empty;
        return this;
    }

    /// <summary>
    /// Sends the form, as a click on the button does. A page may call it from
    /// its own button, or from a test.
    /// </summary>
    public SignInCard Submit()
    {
        if (_busy) return this;

        var email = (_email.Value ?? string.Empty).Trim();
        var password = _password.Value ?? string.Empty;

        if (email.Length == 0 || password.Length == 0)
        {
            ShowError("Enter your email and your password.");
            return this;
        }

        if (AuthApi.BaseUrl.Length == 0)
        {
            ShowError("The app does not set the address of the API. Set AuthApi.BaseUrl in the app.");
            return this;
        }

        SetBusy(true);

        AuthApi.SignIn(email, password, answer =>
        {
            SetBusy(false);

            if (answer.Ok && Session.Current is not null)
            {
                ShowError(null);
                _signed?.Invoke(Session.Current);
                return;
            }

            ShowError(Message(answer));
        });

        return this;
    }

    /// <summary>Empties both fields, for a page that shows the card again.</summary>
    public SignInCard Clear()
    {
        _email.Value = string.Empty;
        _password.Value = string.Empty;
        ShowError(null);
        return this;
    }

    /// <summary>Takes the card off the page.</summary>
    public SignInCard Remove()
    {
        _submit.Dispose();
        _email.Dispose();
        _password.Dispose();
        Root.Remove();
        return this;
    }

    private void SetBusy(bool busy)
    {
        _busy = busy;
        _submit.SetDisabled(busy);
        _submit.Aria("busy", busy ? "true" : null);
        _busyLine.SetAttr("hidden", busy ? null : string.Empty);
    }

    private void ShowError(string? text)
    {
        Error = string.IsNullOrEmpty(text) ? null : text;
        _error.SetText(Error ?? string.Empty);
        _error.SetAttr("hidden", Error is null ? string.Empty : null);
        if (Error is not null) _failed?.Invoke(Error);
    }

    /// <summary>The text the card shows for an answer of the API.</summary>
    private static string Message(AuthAnswer answer)
    {
        if (answer.Status == 401 || answer.Status == 403) return "The email or the password is not right.";
        if (answer.Status == 0) return "The API did not answer.";
        if (answer.Status == 429) return "Too many tries. Wait a moment, then try again.";

        return "The API said no (" + Numbers.Digits(answer.Status) + ").";
    }

    /// <summary>One field of the form: a label, with an input inside.</summary>
    private static DomNode Field(string label, string type, string autocomplete, out DomNode input)
    {
        var wrap = Dom.Create("label", "md-field md-field--outlined md-field--fixed-label");
        var body = Dom.Div("md-field__body");

        input = Dom.Create("input", "md-field__input");
        input.SetAttr("type", type);
        input.SetAttr("autocomplete", autocomplete);
        input.Aria("label", label);

        body.Add(input);
        body.Add(Dom.Span("md-field__label", label));
        wrap.Add(body);
        return wrap;
    }
}
