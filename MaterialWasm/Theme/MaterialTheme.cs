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
    Teal,
    Indigo,
    Lime,
}

/// <summary>The spacing of the controls. Standard is the default.</summary>
public enum ThemeDensity
{
    Compact,
    Standard,
    Comfortable,
}

/// <summary>The corner scale of the controls. Default is the Material 3 scale.</summary>
public enum ThemeShape
{
    Small,
    Default,
    Large,
}

/// <summary>The text direction of the page.</summary>
public enum TextDirection
{
    Ltr,
    Rtl,
}

/// <summary>Applies Material Design color-scheme tokens to the page.</summary>
public static class MaterialTheme
{
    public static ThemeMode Mode { get; private set; } = ThemeMode.Light;

    public static Accent CurrentAccent { get; private set; } = Accent.Violet;

    /// <summary>The density of the controls on the page.</summary>
    public static ThemeDensity Density { get; private set; } = ThemeDensity.Standard;

    /// <summary>The corner scale of the controls on the page.</summary>
    public static ThemeShape Shape { get; private set; } = ThemeShape.Default;

    /// <summary>The text direction of the page.</summary>
    public static TextDirection Direction { get; private set; } = TextDirection.Ltr;

    /// <summary>The custom seed color in lowercase hex, or empty for an accent.</summary>
    public static string SeedColor { get; private set; } = string.Empty;

    public static bool HasSeed => SeedColor.Length > 0;

    public static event Action? Changed;

    public static void Apply(ThemeMode mode, Accent accent = Accent.Violet)
    {
        Mode = mode;
        CurrentAccent = accent;
        SeedColor = string.Empty;
        Dom.SetTheme(mode == ThemeMode.Dark ? "dark" : "light");
        Dom.SetAccent(accent.ToString().ToLowerInvariant());
        Dom.SetThemeOption("seed", string.Empty);
        Changed?.Invoke();
    }

    public static void SetMode(ThemeMode mode)
    {
        Mode = mode;
        Dom.SetTheme(mode == ThemeMode.Dark ? "dark" : "light");
        Changed?.Invoke();
    }

    public static void SetAccent(Accent accent)
    {
        CurrentAccent = accent;
        SeedColor = string.Empty;
        Dom.SetAccent(accent.ToString().ToLowerInvariant());
        Dom.SetThemeOption("seed", string.Empty);
        Changed?.Invoke();
    }

    public static void ToggleMode() =>
        SetMode(Mode == ThemeMode.Light ? ThemeMode.Dark : ThemeMode.Light);

    /// <summary>Sets the control density: compact, standard or comfortable.</summary>
    public static void SetDensity(ThemeDensity density)
    {
        Density = density;
        Dom.SetThemeOption("density", density.ToString().ToLowerInvariant());
        Changed?.Invoke();
    }

    /// <summary>Sets the corner scale: small, default or large.</summary>
    public static void SetShape(ThemeShape shape)
    {
        Shape = shape;
        Dom.SetThemeOption("shape", shape == ThemeShape.Default ? "default" : shape.ToString().ToLowerInvariant());
        Changed?.Invoke();
    }

    /// <summary>Sets the text direction of the page: left to right or right to left.</summary>
    public static void SetDirection(TextDirection direction)
    {
        Direction = direction;
        Dom.SetThemeOption("direction", direction == TextDirection.Rtl ? "rtl" : "ltr");
        Changed?.Invoke();
    }

    /// <summary>
    /// Uses a seed color for the accent. A seed is #rgb or #rrggbb; an invalid
    /// text leaves the theme as it was and returns false. The derived colour
    /// roles follow the seed through the CSS color-mix tokens.
    /// </summary>
    public static bool ApplySeed(string? seed)
    {
        if (!TrySeed(seed, out var hex)) return false;

        SeedColor = hex;
        Dom.SetThemeOption("seed", hex);
        Changed?.Invoke();
        return true;
    }

    /// <summary>Drops the custom seed color and goes back to the selected accent.</summary>
    public static void ClearSeed()
    {
        SeedColor = string.Empty;
        Dom.SetThemeOption("seed", string.Empty);
        Changed?.Invoke();
    }

    /// <summary>
    /// The CSS tokens of the current theme, as text a page can copy into its
    /// own stylesheet. The values follow the scheme, accent, seed and shape.
    /// </summary>
    public static string CssTokens()
    {
        var seed = SeedColor.Length > 0 ? SeedColor : AccentHex(CurrentAccent);
        var dark = Mode == ThemeMode.Dark;
        var primary = dark ? "color-mix(in srgb, var(--md-accent) 55%, #ffffff)" : "var(--md-accent)";
        var surface = dark
            ? "color-mix(in srgb, var(--md-accent) 5%, #141218)"
            : "color-mix(in srgb, var(--md-accent) 5%, #ffffff)";
        var container = dark
            ? "color-mix(in srgb, var(--md-accent) 5%, #222222)"
            : "color-mix(in srgb, var(--md-accent) 5%, #f7f7f7)";

        string xs, sm, md, lg, xl;
        if (Shape == ThemeShape.Small)
        {
            xs = "2px"; sm = "4px"; md = "6px"; lg = "10px"; xl = "18px";
        }
        else if (Shape == ThemeShape.Large)
        {
            xs = "6px"; sm = "12px"; md = "18px"; lg = "24px"; xl = "40px";
        }
        else
        {
            xs = "4px"; sm = "8px"; md = "12px"; lg = "16px"; xl = "28px";
        }

        return "/* density: " + Density.ToString().ToLowerInvariant()
            + ", shape: " + (Shape == ThemeShape.Default ? "default" : Shape.ToString().ToLowerInvariant())
            + ", direction: " + (Direction == TextDirection.Rtl ? "rtl" : "ltr") + " */\n"
            + ":root {\n"
            + "  color-scheme: " + (dark ? "dark" : "light") + ";\n"
            + "  --md-accent: " + seed + ";\n"
            + "  --md-primary: " + primary + ";\n"
            + "  --md-surface: " + surface + ";\n"
            + "  --md-surface-container: " + container + ";\n"
            + "  --md-shape-xs: " + xs + ";\n"
            + "  --md-shape-sm: " + sm + ";\n"
            + "  --md-shape-md: " + md + ";\n"
            + "  --md-shape-lg: " + lg + ";\n"
            + "  --md-shape-xl: " + xl + ";\n"
            + "}\n";
    }

    private static string AccentHex(Accent accent)
    {
        return accent switch
        {
            Accent.Blue => "#0061a4",
            Accent.Green => "#006c4c",
            Accent.Orange => "#8b5000",
            Accent.Rose => "#9a4058",
            Accent.Teal => "#006a6a",
            Accent.Indigo => "#4355b9",
            Accent.Lime => "#4c6b00",
            _ => "#6750a4",
        };
    }

    private static bool TrySeed(string? text, out string hex)
    {
        hex = string.Empty;
        if (string.IsNullOrWhiteSpace(text)) return false;

        var value = text!.Trim();
        if (value.StartsWith("#")) value = value.Substring(1);
        if (value.Length == 3)
        {
            value = new string(new[] { value[0], value[0], value[1], value[1], value[2], value[2] });
        }
        if (value.Length != 6) return false;

        var chars = value.ToCharArray();
        for (var i = 0; i < chars.Length; i++)
        {
            var c = chars[i];
            var ok = (c >= '0' && c <= '9') || (c >= 'a' && c <= 'f') || (c >= 'A' && c <= 'F');
            if (!ok) return false;
            chars[i] = char.ToLowerInvariant(c);
        }

        hex = "#" + new string(chars);
        return true;
    }
}
