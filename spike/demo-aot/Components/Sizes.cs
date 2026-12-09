namespace MaterialWasm;

/// <summary>The three control heights: small, normal and large.</summary>
public enum ControlSize
{
    Small,
    Normal,
    Large,
}

/// <summary>Writes the size class that the token sheet scales a control with.</summary>
internal static class ControlSizeCss
{
    public static void Apply(DomNode root, ControlSize size) =>
        root.Class(size switch
        {
            ControlSize.Small => "md-size--small",
            ControlSize.Large => "md-size--large",
            _ => "md-size--normal",
        });
}
