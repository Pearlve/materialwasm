// The environment calls a page may make. The pass compiles a page against these,
// and the app compiles the same calls against the real Env in
// MaterialAOTWasm.Base. Nothing here ships to the browser.

using System;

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
