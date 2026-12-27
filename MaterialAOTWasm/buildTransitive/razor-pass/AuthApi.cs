// Razor pass stub for MaterialWasm.AuthApi. Nothing here ships to the browser.

using System;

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
