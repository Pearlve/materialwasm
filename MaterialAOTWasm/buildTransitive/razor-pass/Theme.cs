// The theme names a page may call. The pass compiles a page against these, and
// the app compiles the same calls against the real MaterialTheme in
// MaterialAOTWasm.Base. Nothing here ships to the browser.

using System;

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

public enum ControlSize
{
    Small,
    Normal,
    Large,
}

public static class MaterialSize
{
    public static ControlSize Global => ControlSize.Normal;

    public static event Action<ControlSize>? Changed;

    public static void SetGlobal(ControlSize size)
    {
    }

    public static void SetGlobal(string? size)
    {
    }

    public static void Reset()
    {
    }

    public static ControlSize Parse(string? size) => size switch
    {
        "small" => ControlSize.Small,
        "large" => ControlSize.Large,
        _ => ControlSize.Normal,
    };

    public static string Name(ControlSize size) => size switch
    {
        ControlSize.Small => "small",
        ControlSize.Large => "large",
        _ => "normal",
    };

    public static ControlSize Resolve(ControlSize? local) => local ?? Global;

    public static ControlSize Resolve(string? local) => string.IsNullOrEmpty(local) ? Global : Parse(local);

    public static string Css(ControlSize? local = null) => Resolve(local) switch
    {
        ControlSize.Small => " md-size--small",
        ControlSize.Large => " md-size--large",
        _ => string.Empty,
    };

    public static string Css(string? local) => Css(Resolve(local));
}
