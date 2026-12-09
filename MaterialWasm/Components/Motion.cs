namespace MaterialWasm;

/// <summary>Small entrance animations that run when a node first appears.</summary>
public static class Motion
{
    /// <summary>Fades a node in and lifts it by a few pixels.</summary>
    public static DomNode FadeUp(DomNode node, int delayMilliseconds = 0)
    {
        node.Class("md-animate-in");
        if (delayMilliseconds > 0) node.Style("animation-delay", delayMilliseconds + "ms");
        return node;
    }

    /// <summary>Fades a node in without moving it.</summary>
    public static DomNode FadeIn(DomNode node, int delayMilliseconds = 0)
    {
        node.Class("md-animate-fade");
        if (delayMilliseconds > 0) node.Style("animation-delay", delayMilliseconds + "ms");
        return node;
    }
}
