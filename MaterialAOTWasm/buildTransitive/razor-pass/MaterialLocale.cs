// The theme names a page may call. The pass compiles a page against these, and
// the app compiles the same calls against the real MaterialTheme in
// MaterialAOTWasm.Base. Nothing here ships to the browser.

using System;

namespace MaterialWasm;

public static class MaterialLocale
{
    public static string Current => "en-US";

    public static TextDirection Direction => TextDirection.Ltr;

    public static bool Use(string? locale) => false;

    public static string Number(double value, int decimals = 2) => value.ToString();

    public static string Date(DateTime date) => date.ToString();
}
