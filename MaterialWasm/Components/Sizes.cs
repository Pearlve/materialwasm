using System;

namespace MaterialWasm;

/// <summary>The three control heights: small, normal and large.</summary>
public enum ControlSize
{
    Small,
    Normal,
    Large,
}

/// <summary>
/// The global control size. Every control with a Size API uses it unless that
/// control sets its own size. A change updates the controls that are already on
/// the page and the controls made after it.
/// </summary>
public static class MaterialSize
{
    /// <summary>The size that controls use when they set no size of their own.</summary>
    public static ControlSize Global { get; private set; } = ControlSize.Normal;

    /// <summary>Runs with the new global size after a call of <see cref="SetGlobal(ControlSize)"/> changes it.</summary>
    public static event Action<ControlSize>? Changed;

    /// <summary>Sets the global size and updates every control that has no size of its own.</summary>
    public static void SetGlobal(ControlSize size)
    {
        if (Global == size) return;
        Global = size;
        Dom.SetControlSize(Name(size));
        Changed?.Invoke(size);
    }

    /// <summary>Sets the global size from a name: "small", "normal" or "large".</summary>
    public static void SetGlobal(string? size) => SetGlobal(Parse(size));

    /// <summary>Sets the global size back to normal.</summary>
    public static void Reset() => SetGlobal(ControlSize.Normal);

    /// <summary>The enum value of a size name. An unknown name is normal.</summary>
    public static ControlSize Parse(string? size) => size switch
    {
        "small" => ControlSize.Small,
        "large" => ControlSize.Large,
        _ => ControlSize.Normal,
    };

    /// <summary>The size name of an enum value: "small", "normal" or "large".</summary>
    public static string Name(ControlSize size) => size switch
    {
        ControlSize.Small => "small",
        ControlSize.Large => "large",
        _ => "normal",
    };

    /// <summary>A control size when one is given, or the global size when it is null.</summary>
    public static ControlSize Resolve(ControlSize? local) => local ?? Global;

    /// <summary>A control size name when one is given, or the global size when it is empty.</summary>
    public static ControlSize Resolve(string? local) =>
        string.IsNullOrEmpty(local) ? Global : Parse(local);

    /// <summary>The size class for a control size, or for the global size when none is given.</summary>
    public static string Css(ControlSize? local = null) => Resolve(local) switch
    {
        ControlSize.Small => " md-size--small",
        ControlSize.Large => " md-size--large",
        _ => string.Empty,
    };

    /// <summary>The size class for a size name, or for the global size when the name is empty.</summary>
    public static string Css(string? local) => Css(Resolve(local));
}

/// <summary>Writes the size class that the token sheet scales a control with.</summary>
public static class ControlSizeCss
{
    /// <summary>Marks the root as a control that follows the global size.</summary>
    public static void ApplyDefault(DomNode root)
    {
        root.SetAttr("data-md-size-auto", "true");
        if (MaterialSize.Global != ControlSize.Normal) ApplyClass(root, MaterialSize.Global);
    }

    /// <summary>Sets a size of its own, which the global size no longer changes.</summary>
    public static void Apply(DomNode root, ControlSize size)
    {
        root.RemoveAttr("data-md-size-auto");
        ApplyClass(root, size);
    }

    private static void ApplyClass(DomNode root, ControlSize size)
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
