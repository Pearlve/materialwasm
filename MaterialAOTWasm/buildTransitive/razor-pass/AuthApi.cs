// The session and API calls a page may make. The pass compiles a page against
// these, and the app compiles the same calls against the real types in
// MaterialAOTWasm.Base. Nothing here ships to the browser.

using System;
using System.Collections.Generic;

namespace MaterialWasm;

/// <summary>The calls that sign a person in and out.</summary>
public static class AuthApi
{
    public static string BaseUrl { get; set; } = string.Empty;

    public static AuthMode Mode => AuthMode.Cookie;

    public static string LoginPath { get; set; } = "/auth/login";

    public static string MePath { get; set; } = "/auth/me";

    public static string LogoutPath { get; set; } = "/auth/logout";

    public static Action<AuthRequest, Action<AuthAnswer>> Send { get; set; } = (request, done) => { };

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
