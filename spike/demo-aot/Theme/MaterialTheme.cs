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

/// <summary>Applies Material Design color-scheme tokens to the page.</summary>
public static class MaterialTheme
{
    public static ThemeMode Mode { get; private set; } = ThemeMode.Light;

    public static Accent CurrentAccent { get; private set; } = Accent.Violet;

    public static event Action? Changed;

    public static void Apply(ThemeMode mode, Accent accent = Accent.Violet)
    {
        Mode = mode;
        CurrentAccent = accent;
        Dom.SetTheme(mode == ThemeMode.Dark ? "dark" : "light");
        Dom.SetAccent(accent.ToString().ToLowerInvariant());
        Changed?.Invoke();
    }

    public static void SetMode(ThemeMode mode) => Apply(mode, CurrentAccent);

    public static void SetAccent(Accent accent) => Apply(Mode, accent);

    public static void ToggleMode() =>
        SetMode(Mode == ThemeMode.Light ? ThemeMode.Dark : ThemeMode.Light);
}
