namespace MaterialWasm;

/// <summary>
/// The theme of a part of the page: a scheme and an accent. The tokens are CSS
/// variables, so a provider scopes them to its own box.
/// </summary>
public sealed class ThemeProvider
{
    public DomNode Root { get; }

    public ThemeProvider(ThemeMode mode = ThemeMode.Light, Accent accent = Accent.Violet)
    {
        Root = Dom.Div("md-theme");
        ControlSizeCss.ApplyDefault(Root);
        Root.SetAttr("data-theme", mode == ThemeMode.Dark ? "dark" : "light");
        Root.SetAttr("data-accent", accent.ToString().ToLowerInvariant());
    }

    /// <summary>Adds content inside the themed box.</summary>
    public ThemeProvider Add(DomNode child)
    {
        Root.Add(child);
        return this;
    }

    /// <summary>Sets the size of the controls inside the box.</summary>
    public ThemeProvider Size(ControlSize size)
    {
        ControlSizeCss.Apply(Root, size);
        return this;
    }
}
