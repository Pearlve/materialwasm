// The theme names a page may call. The pass compiles a page against these, and
// the app compiles the same calls against the real MaterialTheme in
// MaterialAOTWasm.Base. Nothing here ships to the browser.

using System;

namespace MaterialWasm;

public static class MaterialTheme
{
    public static ThemeMode Mode => ThemeMode.Light;

    public static Accent CurrentAccent => Accent.Violet;

    public static ThemeDensity Density => ThemeDensity.Standard;

    public static ThemeShape Shape => ThemeShape.Default;

    public static TextDirection Direction => TextDirection.Ltr;

    public static string SeedColor => string.Empty;

    public static bool HasSeed => false;

    public static void Apply(ThemeMode mode, Accent accent = Accent.Violet)
    {
    }

    public static void SetMode(ThemeMode mode)
    {
    }

    public static void SetAccent(Accent accent)
    {
    }

    public static void ToggleMode()
    {
    }

    public static void SetDensity(ThemeDensity density)
    {
    }

    public static void SetShape(ThemeShape shape)
    {
    }

    public static void SetDirection(TextDirection direction)
    {
    }

    public static bool ApplySeed(string? seed) => false;

    public static void ClearSeed()
    {
    }

    public static string CssTokens() => string.Empty;

    public static event Action? Changed;
}
