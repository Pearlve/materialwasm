// The theme names a page may call. The pass compiles a page against these, and
// the app compiles the same calls against the real MaterialTheme in
// MaterialAOTWasm.Base. Nothing here ships to the browser.

namespace MaterialWasm;

public enum ThemeMode
{
    Light,
    Dark,
}

public enum Accent
{
    Violet,
    Blue,
    Green,
    Orange,
    Rose,
}

public static class MaterialTheme
{
    public static ThemeMode Mode => ThemeMode.Light;

    public static Accent CurrentAccent => Accent.Violet;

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
}
