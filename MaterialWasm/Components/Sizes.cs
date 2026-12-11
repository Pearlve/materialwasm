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
    public static void Apply(DomNode root, ControlSize size)
    {
        // The old class must go, or a control that changes size at run time
        // would carry two size classes and the sheet order would decide.
        root.RemoveClass("md-size--small")
            .RemoveClass("md-size--large")
            .RemoveClass("md-size--normal");

        root.Class(size switch
        {
            ControlSize.Small => "md-size--small",
            ControlSize.Large => "md-size--large",
            _ => "md-size--normal",
        });
    }
}
