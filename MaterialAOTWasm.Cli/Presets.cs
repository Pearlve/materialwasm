using System;
using System.IO;

namespace MaterialTool;

/// <summary>One token preset that travels inside the tool.</summary>
internal sealed class Preset
{
    public Preset(string name, string summary)
    {
        Name = name;
        Summary = summary;
    }

    public string Name { get; }

    public string Summary { get; }
}

/// <summary>
/// The token presets from MaterialWasm/wwwroot/presets. The stylesheet reads the
/// CSS variables, so a preset restyles a page without a C# rebuild.
/// </summary>
internal static class Presets
{
    private const string Prefix = "presets/";

    /// <summary>The file name the tool writes beside the project.</summary>
    public const string OutputFileName = "material-preset.css";

    public static readonly Preset[] All =
    {
        new("default", "Violet accent and the default Material 3 shape scale."),
        new("forest", "Green accent and tight corners."),
        new("ocean", "Blue accent and round corners."),
        new("sunset", "Orange accent and default corners."),
    };

    public static Preset? Find(string name)
    {
        var wanted = Normal(name);
        foreach (var preset in All)
        {
            if (Normal(preset.Name) == wanted) return preset;
        }

        return null;
    }

    public static string? Read(string name)
    {
        var assembly = typeof(Presets).Assembly;
        using var stream = assembly.GetManifestResourceStream(Prefix + name + ".css");
        if (stream is null) return null;

        using var reader = new StreamReader(stream);
        return reader.ReadToEnd();
    }

    private static string Normal(string name) => name.Replace("-", string.Empty).Replace("_", string.Empty).ToLowerInvariant();
}
