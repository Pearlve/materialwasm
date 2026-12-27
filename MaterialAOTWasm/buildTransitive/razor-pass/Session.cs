// The session and API calls a page may make. The pass compiles a page against
// these, and the app compiles the same calls against the real types in
// MaterialAOTWasm.Base. Nothing here ships to the browser.

using System;
using System.Collections.Generic;

namespace MaterialWasm;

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
