using System;
using System.Collections.Generic;
using System.Text;

namespace MaterialWasm;

/// <summary>How the API keeps the session of the person who signed in.</summary>
public enum AuthMode
{
    /// <summary>The API sets a cookie, and the browser sends it. No token reaches the page.</summary>
    Cookie,

    /// <summary>The API gives a token, and the page keeps it in memory and sends it.</summary>
    Token,
}

/// <summary>What the API said.</summary>
public sealed class AuthAnswer
{
    public int Status { get; init; }

    public string Body { get; init; } = string.Empty;

    /// <summary>True for a status from 200 to 299.</summary>
    public bool Ok => Status >= 200 && Status < 300;
}

/// <summary>One call to the API.</summary>
public sealed class AuthRequest
{
    public string Method { get; init; } = "GET";

    public string Url { get; init; } = string.Empty;

    public string? Body { get; init; }

    /// <summary>True sends the cookie of the page, for an API that keeps the session.</summary>
    public bool Cookie { get; init; }

    /// <summary>The header of the token, <c>Bearer …</c>, or null.</summary>
    public string? Token { get; init; }
}

/// <summary>
/// The calls that sign a person in and out. The API decides who the person is;
/// this class only sends the form, reads the answer and fills
/// <see cref="Session"/>. The address comes from <see cref="BaseUrl"/>, or from
/// <c>API_URL</c> in the settings of the page.
/// </summary>
public static class AuthApi
{
    /// <summary>The address of the API. Empty reads <c>API_URL</c> from the page.</summary>
    public static string BaseUrl { get; set; } = string.Empty;

    /// <summary>How the API keeps the session. A cookie, unless the app says a token.</summary>
    public static AuthMode Mode { get; private set; } = AuthMode.Cookie;

    public static string LoginPath { get; set; } = "/auth/login";

    public static string MePath { get; set; } = "/auth/me";

    public static string LogoutPath { get; set; } = "/auth/logout";

    /// <summary>
    /// Sends one call and gives the answer to a handler. A page with its own
    /// way to reach the API sets this once, and every call goes through it.
    /// </summary>
    public static Action<AuthRequest, Action<AuthAnswer>> Send { get; set; } = Browser;

    public static void UseCookie() => Mode = AuthMode.Cookie;

    public static void UseToken() => Mode = AuthMode.Token;

    /// <summary>The address the calls go to.</summary>
    public static string Base => BaseUrl.Length > 0 ? BaseUrl : Env.Get("API_URL", string.Empty);

    /// <summary>
    /// Sends the email and the password. A good answer signs the person in and
    /// fills the session. A cookie-based API answers with the person, or with
    /// nothing, and then the page asks who it is.
    /// </summary>
    public static void SignIn(string email, string password, Action<AuthAnswer>? done = null)
    {
        var body = "{\"email\":" + Quote(email ?? string.Empty) +
                   ",\"password\":" + Quote(password ?? string.Empty) + "}";

        var request = new AuthRequest
        {
            Method = "POST",
            Url = Join(LoginPath),
            Body = body,
            Cookie = Mode == AuthMode.Cookie,
            Token = Session.Authorization,
        };

        Send(request, answer =>
        {
            if (!answer.Ok)
            {
                Refused(answer);
                done?.Invoke(answer);
                return;
            }

            var user = User.FromJson(answer.Body);
            if (user is not null)
            {
                Session.SignIn(user, TokenIn(answer.Body));
                done?.Invoke(answer);
                return;
            }

            // The cookie carries the session, so the page asks who it is.
            Me(done);
        });
    }

    /// <summary>Asks the API who the person is, and fills the session.</summary>
    public static void Me(Action<AuthAnswer>? done = null)
    {
        var request = new AuthRequest
        {
            Method = "GET",
            Url = Join(MePath),
            Cookie = Mode == AuthMode.Cookie,
            Token = Session.Authorization,
        };

        Send(request, answer =>
        {
            if (answer.Ok)
            {
                var user = User.FromJson(answer.Body);
                if (user is not null)
                {
                    Session.SignIn(user, TokenIn(answer.Body));
                    done?.Invoke(answer);
                    return;
                }
            }

            // A person the API does not know is a guest, so the page shows less.
            Refused(answer);
            done?.Invoke(answer);
        });
    }

    /// <summary>Tells the API to end the session, and forgets the person here.</summary>
    public static void SignOut(Action<AuthAnswer>? done = null)
    {
        var request = new AuthRequest
        {
            Method = "POST",
            Url = Join(LogoutPath),
            Cookie = Mode == AuthMode.Cookie,
            Token = Session.Authorization,
        };

        // The page forgets the person whatever the answer: a page that waits for
        // the API keeps a signed-in look when the API is away.
        Send(request, answer =>
        {
            Session.SignOut();
            done?.Invoke(answer);
        });
    }

    /// <summary>
    /// True when the answer is a 401 or a 403, and the page forgets the person.
    /// A page calls it after a call of its own, so a session that ended in the
    /// API returns the shell to the sign-in card at once.
    /// </summary>
    public static bool Refused(AuthAnswer answer)
    {
        if (answer.Status != 401 && answer.Status != 403) return false;

        Session.SignOut();
        return true;
    }

    /// <summary>Sends the call through the browser, with the cookie or the token.</summary>
    private static void Browser(AuthRequest request, Action<AuthAnswer> done) =>
        Dom.Fetch(
            request.Method,
            request.Url,
            request.Body,
            request.Cookie,
            request.Token,
            (status, body) => done(new AuthAnswer { Status = status, Body = body }));

    private static string Join(string path)
    {
        var address = Base;
        if (address.Length == 0) return path;

        var end = address[address.Length - 1] == '/';
        var start = path.Length > 0 && path[0] == '/';

        if (end && start) return address + path.Substring(1);
        if (!end && !start) return address + "/" + path;
        return address + path;
    }

    /// <summary>The token in the answer of the API, or null.</summary>
    private static string? TokenIn(string? body)
    {
        if (string.IsNullOrEmpty(body)) return null;

        var trimmed = body!.TrimStart();
        if (trimmed.Length == 0) return null;
        if (trimmed[0] != '{') return trimmed.IndexOf('.') > 0 ? trimmed : null;

        var claims = Json.ReadObject(trimmed);
        if (claims is null) return null;

        if (claims.TryGetValue("token", out var tokens) && tokens.Count > 0) return tokens[0];
        if (claims.TryGetValue("access_token", out var access) && access.Count > 0) return access[0];

        return null;
    }

    /// <summary>A text that a JSON body may hold, with the quotes and the marks escaped.</summary>
    private static string Quote(string text)
    {
        var builder = new StringBuilder(text.Length + 2);
        builder.Append('"');

        foreach (var c in text)
        {
            switch (c)
            {
                case '"': builder.Append("\\\""); break;
                case '\\': builder.Append("\\\\"); break;
                case '\n': builder.Append("\\n"); break;
                case '\r': builder.Append("\\r"); break;
                case '\t': builder.Append("\\t"); break;
                default:
                    builder.Append(c < ' ' ? ' ' : c);
                    break;
            }
        }

        builder.Append('"');
        return builder.ToString();
    }
}
