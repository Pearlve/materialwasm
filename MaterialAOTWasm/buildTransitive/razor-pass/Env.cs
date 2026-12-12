// The environment calls a page may make. The pass compiles a page against these,
// and the app compiles the same calls against the real Env in
// MaterialAOTWasm.Base. Nothing here ships to the browser.

using System;
using System.Collections.Generic;

namespace MaterialWasm;

public static class Env
{
    public const string Development = "development";

    public const string Production = "production";

    public static string Mode => Development;

    public static bool IsDevelopment => true;

    public static bool IsProduction => false;

    public static bool Is(string mode) => string.Equals(Mode, mode, StringComparison.OrdinalIgnoreCase);

    public static bool Has(string key) => false;

    public static string? Get(string key) => null;

    public static string Get(string key, string fallback) => fallback;

    public static bool GetBool(string key, bool fallback = false) => fallback;

    public static int GetInt(string key, int fallback = 0) => fallback;

    public static string Require(string key) =>
        throw new InvalidOperationException("The page does not set " + key + ".");

    public static T Choose<T>(T development, T production) => development;
}

// The sign-in part, in the same file as Env: a pass always compiles this file.


/// <summary>One person who signed in: an id, a name, the roles and the claims.</summary>
public sealed class User
{
    public User(string name, string id = "", IEnumerable<string>? roles = null)
    {
        Name = name;
        Id = id;
    }

    public string Name { get; }

    public string Id { get; }

    public IReadOnlyList<string> Roles { get; } = Array.Empty<string>();

    public IReadOnlyDictionary<string, string> Claims { get; } = new Dictionary<string, string>();

    public bool InRole(string role) => false;

    public string? Claim(string name) => null;

    public static User? FromToken(string? token) => null;

    public static User? FromJson(string? text) => null;
}

/// <summary>Who is signed in, and for how long.</summary>
public static class Session
{
    public static User? Current => null;

    public static string? Token => null;

    public static DateTimeOffset? Expires => null;

    public static bool IsAuthenticated => false;

    public static string? Authorization => null;

    public static IReadOnlyList<string> Roles => Array.Empty<string>();

    public static event Action? Changed;

    public static void SignIn(User user, string? token = null)
    {
    }

    public static bool SignInToken(string? token) => false;

    public static void SignOut()
    {
    }

    public static bool InRole(string role) => false;

    public static bool Fits(string? policy) => false;

    public static bool EndsSoon(int minutes = 1) => false;
}

/// <summary>The rules a page may name.</summary>
public static class Policies
{
    public static IReadOnlyCollection<string> Names => Array.Empty<string>();

    public static void Add(string name, Func<User?, bool> rule)
    {
    }

    public static bool Fits(string? name, User? user) => false;

    public static void Remove(string name)
    {
    }

    public static void Clear()
    {
    }
}

// The sign-in part, in the same file as Env: a pass always compiles this file.


/// <summary>How the API keeps the session of the person who signed in.</summary>
public enum AuthMode
{
    Cookie,
    Token,
}

/// <summary>What the API said.</summary>
public sealed class AuthAnswer
{
    public int Status { get; init; }

    public string Body { get; init; } = string.Empty;

    public bool Ok => Status >= 200 && Status < 300;
}

/// <summary>One call to the API.</summary>
public sealed class AuthRequest
{
    public string Method { get; init; } = "GET";

    public string Url { get; init; } = string.Empty;

    public string? Body { get; init; }

    public bool Cookie { get; init; }

    public string? Token { get; init; }
}

/// <summary>The calls that sign a person in and out.</summary>
public static class AuthApi
{
    public static string BaseUrl { get; set; } = string.Empty;

    public static AuthMode Mode => AuthMode.Cookie;

    public static string LoginPath { get; set; } = "/auth/login";

    public static string MePath { get; set; } = "/auth/me";

    public static string LogoutPath { get; set; } = "/auth/logout";

    public static Action<AuthRequest, Action<AuthAnswer>> Send { get; set; } = (request, done) => { };

    public static string Base => string.Empty;

    public static void UseCookie()
    {
    }

    public static void UseToken()
    {
    }

    public static void SignIn(string email, string password, Action<AuthAnswer>? done = null)
    {
    }

    public static void Me(Action<AuthAnswer>? done = null)
    {
    }

    public static void SignOut(Action<AuthAnswer>? done = null)
    {
    }

    public static bool Refused(AuthAnswer answer) => false;
}
