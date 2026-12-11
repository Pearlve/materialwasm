using System;
using System.Collections.Generic;
using System.IO;
using System.Text;

namespace MaterialTool;

/// <summary>
/// A copied .razor file takes its @using lines from the _Imports.razor in its
/// folder. The tool writes the lines a control needs, and leaves the lines the
/// user already has, so a top up never removes or repeats a line.
/// </summary>
internal static class Imports
{
    /// <summary>The lines a copied .razor control needs to compile.</summary>
    public static readonly string[] Usings =
    {
        "Microsoft.AspNetCore.Components",
        "Microsoft.AspNetCore.Components.Web",
    };

    /// <summary>
    /// Adds the missing lines to &lt;folder&gt;/_Imports.razor, and writes the
    /// file when at least one line was missing. Returns the path, or null when
    /// the file already had every line.
    /// </summary>
    public static string? TopUp(string root, string folder)
    {
        var path = Path.Combine(root, folder, "_Imports.razor");
        var text = File.Exists(path) ? File.ReadAllText(path) : string.Empty;

        var lines = new List<string>(text.Replace("\r\n", "\n").Split('\n'));
        var added = new List<string>();

        foreach (var name in Usings)
        {
            var line = "@using " + name;
            var seen = false;

            foreach (var existing in lines)
            {
                var trimmed = existing.Trim();
                if (trimmed == line || trimmed == line + ";")
                {
                    seen = true;
                    break;
                }
            }

            if (!seen) added.Add(line);
        }

        if (added.Count == 0) return null;

        // One blank line between the user's lines and the new ones.
        while (lines.Count > 0 && lines[lines.Count - 1].Trim().Length == 0) lines.RemoveAt(lines.Count - 1);
        if (lines.Count > 0) lines.Add(string.Empty);
        lines.AddRange(added);

        var parent = Path.GetDirectoryName(path);
        if (!string.IsNullOrEmpty(parent)) Directory.CreateDirectory(parent);

        File.WriteAllText(path, string.Join("\n", lines) + "\n", new UTF8Encoding(false));
        return path;
    }
}
