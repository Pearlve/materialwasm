using System;
using System.Collections.Generic;
using System.IO;
using System.Reflection;
using System.Text.RegularExpressions;

namespace MaterialTool;

/// <summary>One source file that travels inside the tool, with the types it declares.</summary>
internal sealed class Part
{
    public Part(string file, string[] types)
    {
        File = file;
        Types = types;
    }

    public string File { get; }

    public string[] Types { get; }

    /// <summary>A .razor file names its control by its own name, not by a type.</summary>
    public bool IsRazor => File.EndsWith(".razor", StringComparison.OrdinalIgnoreCase);
}

/// <summary>
/// The sources the tool carries. One file holds a family of controls, so a name
/// that matches any type in a file copies the whole file.
/// </summary>
internal static class Catalog
{
    private const string Prefix = "sources/";

    // A control that uses another one carries it along, so the copied set
    // compiles on its own. "file=needs,needs".
    private static readonly string[] Needs =
    {
        "inputs.cs=selection.cs,validation.cs",
        "fields.cs=selection.cs",
        "formkit.cs=selection.cs",
        "validation.cs=inputs.cs",
        "formmodel.cs=inputs.cs,selection.cs",
        "actions.cs=feedback.cs",
        "feedback.cs=layout.cs",
        "layout.cs=navigation.cs",
        "overlays.cs=feedback.cs,layout.cs",
        "appnav.cs=navigation.cs",
    };

    private static readonly Regex TypeName = new(
        @"^public (?:sealed |static |abstract |partial )*(?:class|enum|record|struct) (\w+)",
        RegexOptions.Multiline);

    private static Part[]? _parts;

    public static IReadOnlyList<Part> Parts => _parts ??= Read();

    /// <summary>
    /// Finds a file by a type name or by its own name, with or without dashes. A
    /// C# file wins when a .razor file carries the same name, so a copy that
    /// worked before still works; ask for --razor to get the .razor file.
    /// </summary>
    public static Part? Find(string name, bool razorOnly = false)
    {
        var wanted = Normal(Path.GetFileNameWithoutExtension(name));

        if (!razorOnly)
        {
            var csharp = FindIn(wanted, razor: false);
            if (csharp is not null) return csharp;
        }

        return FindIn(wanted, razor: true);
    }

    private static Part? FindIn(string wanted, bool razor)
    {
        foreach (var part in Parts)
        {
            if (part.IsRazor != razor) continue;
            if (Normal(Path.GetFileNameWithoutExtension(part.File)) == wanted) return part;
            if (razor) continue;

            foreach (var type in part.Types)
            {
                if (Normal(type) == wanted) return part;
            }
        }

        return null;
    }

    /// <summary>Adds a file and the files it needs, all the way down.</summary>
    public static void AddWithNeeds(Part part, ISet<string> chosen)
    {
        if (!chosen.Add(part.File)) return;

        foreach (var need in NeedsOf(part.File))
        {
            var other = Find(need);
            if (other is not null) AddWithNeeds(other, chosen);
        }
    }

    public static string? Read(string file)
    {
        var assembly = typeof(Catalog).Assembly;
        using var stream = assembly.GetManifestResourceStream(Prefix + file);
        if (stream is null) return null;

        using var reader = new StreamReader(stream);
        return reader.ReadToEnd();
    }

    private static IEnumerable<string> NeedsOf(string file)
    {
        foreach (var line in Needs)
        {
            var split = line.Split('=', 2);
            if (!split[0].Equals(file, StringComparison.OrdinalIgnoreCase)) continue;

            foreach (var need in split[1].Split(',')) yield return need.Trim();
        }
    }

    private static Part[] Read()
    {
        var assembly = typeof(Catalog).Assembly;
        var names = new List<string>(assembly.GetManifestResourceNames());
        names.Sort(StringComparer.OrdinalIgnoreCase);

        var parts = new List<Part>();
        foreach (var name in names)
        {
            if (!name.StartsWith(Prefix, StringComparison.Ordinal)) continue;

            var file = name.Substring(Prefix.Length);
            var text = Read(file) ?? string.Empty;
            var types = new List<string>();

            if (file.EndsWith(".razor", StringComparison.OrdinalIgnoreCase))
            {
                types.Add(Path.GetFileNameWithoutExtension(file));
            }
            else
            {
                foreach (Match match in TypeName.Matches(text)) types.Add(match.Groups[1].Value);
            }

            parts.Add(new Part(file, types.ToArray()));
        }

        return parts.ToArray();
    }

    /// <summary>Compares names without their dashes and without their case.</summary>
    private static string Normal(string name) => name.Replace("-", string.Empty).Replace("_", string.Empty).ToLowerInvariant();
}
