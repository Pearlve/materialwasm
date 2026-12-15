using System;
using System.Collections.Generic;

namespace MaterialWasm;

/// <summary>
/// Who is signed in, and for how long. A page reads <see cref="Current"/> and
/// the roles, and a control that must show a change listens to
/// <see cref="Changed"/>. The API says who the person is; this class only holds
/// the answer, and the token when the app uses one.
/// </summary>
public static class Session
{
    private static readonly List<string> NoRoles = new();

    /// <summary>The person who signed in, or null for a guest.</summary>
    public static User? Current { get; private set; }

    /// <summary>The token the API gave, or null when the API keeps a cookie.</summary>
    public static string? Token { get; private set; }

    /// <summary>The moment the token ends, or null when it says nothing.</summary>
    public static DateTimeOffset? Expires { get; private set; }

    /// <summary>True when a person signed in.</summary>
    public static bool IsAuthenticated => Current is not null;

    /// <summary>The header a call to the API carries, or null when the API keeps a cookie.</summary>
    public static string? Authorization => Token is null ? null : "Bearer " + Token;

    /// <summary>Runs after every sign-in and every sign-out.</summary>
    public static event Action? Changed;

    /// <summary>Signs a person in, with the token the API gave when there is one.</summary>
    public static void SignIn(User user, string? token = null)
    {
        if (user is null) return;

        Current = user;
        Token = string.IsNullOrEmpty(token) ? null : token;
        Expires = ReadExpiry(user);

        Changed?.Invoke();
    }

    /// <summary>
    /// Signs a person in from a token, and says whether the token named one. The
    /// signature is not checked here: the API checks it on every call.
    /// </summary>
    public static bool SignInToken(string? token)
    {
        var user = User.FromToken(token);
        if (user is null) return false;

        SignIn(user, token);
        return true;
    }

    /// <summary>Forgets the person. The page drops the token and the roles with it.</summary>
    public static void SignOut()
    {
        if (Current is null && Token is null) return;

        Current = null;
        Token = null;
        Expires = null;

        Changed?.Invoke();
    }

    /// <summary>True when the person who signed in has the role.</summary>
    public static bool InRole(string role) => Current?.InRole(role) ?? false;

    /// <summary>True when the person who signed in fits the named rule.</summary>
    public static bool Fits(string? policy) => Policies.Fits(policy, Current);

    /// <summary>True when the token is past its end, or ends within the given minutes.</summary>
    public static bool EndsSoon(int minutes = 1)
    {
        if (Expires is null) return false;
        return Expires.Value <= DateTimeOffset.UtcNow.AddMinutes(minutes);
    }

    /// <summary>The roles of the person who signed in, or an empty list for a guest.</summary>
    public static IReadOnlyList<string> Roles => Current?.Roles ?? NoRoles;

    /// <summary>The end of the token, from the <c>exp</c> claim, in seconds.</summary>
    private static DateTimeOffset? ReadExpiry(User user)
    {
        var text = user.Claim("exp");
        if (text is null) return null;

        if (!long.TryParse(text, out var seconds)) return null;
        if (seconds <= 0) return null;

        try
        {
            return DateTimeOffset.FromUnixTimeSeconds(seconds);
        }
        catch (ArgumentOutOfRangeException)
        {
            return null;
        }
    }
}
