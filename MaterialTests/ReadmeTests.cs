using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.RegularExpressions;

namespace MaterialTests;

/// <summary>
/// README.md and DESIGN.md tell a new user the version, how many .razor
/// controls there are and where they live. These tests read the same facts from
/// the source, so a release or a new control cannot leave the pages behind.
/// </summary>
public sealed class ReadmeTests
{
    /// <summary>
    /// The files of the Razor folder that are not a control: the names every
    /// page imports, and the parts the controls share. SiteTests counts the same
    /// way, so the page, the site and this test agree on one number.
    /// </summary>
    private static readonly string[] Shared =
    {
        "_Imports",
        "MaterialControl",
        "DataForm",
        "ValidationMessage",
    };

    [Fact]
    public void TheVersionLineMatchesThePackageVersion()
    {
        var props = File.ReadAllText(Path.Combine(Root(), "Directory.Build.props"));
        var version = Regex.Match(props, "<Version>([^<]+)</Version>");

        Assert.True(version.Success, "Directory.Build.props names one <Version>.");

        var stated = Regex.Match(Readme(), @"\*\*Version:\*\*\s*(\S+)");

        Assert.True(stated.Success, "README.md has a line that starts with **Version:**.");
        Assert.True(
            stated.Groups[1].Value == version.Groups[1].Value,
            "README.md says version " + stated.Groups[1].Value + ", and Directory.Build.props says " +
            version.Groups[1].Value + ".");
    }

    [Fact]
    public void EveryCurrentDocumentStatesTheControlCount()
    {
        // Each sentence of a document that gives the number, and the words that
        // say which fact it is. A document that drops its sentence fails here
        // too, because a page with no number cannot fall behind: it cannot tell
        // a reader how many controls there are.
        var sentences = new Dictionary<string, string[]>
        {
            ["README.md"] = new[]
            {
                @"`MaterialAOTWasm\.Web/Razor/` has (\d+)\s+of them",
                @"takes all (\d+)\s+controls",
            },
            ["DESIGN.md"] = new[]
            {
                @"`MaterialAOTWasm\.Web/Razor/` holds (\d+) control files",
            },
        };

        var count = ControlCount().ToString();
        var missing = new List<string>();
        var wrong = new List<string>();

        foreach (var document in sentences)
        {
            var text = File.ReadAllText(Path.Combine(Root(), document.Key));

            foreach (var sentence in document.Value)
            {
                var match = Regex.Match(text, sentence);

                if (!match.Success) missing.Add(document.Key + " / " + sentence);
                else if (match.Groups[1].Value != count) wrong.Add(document.Key + " says " + match.Groups[1].Value);
            }
        }

        Assert.True(missing.Count == 0, "These documents no longer give the number of .razor controls: " +
            string.Join("; ", missing) + ".");
        Assert.True(wrong.Count == 0, "The Razor folder has " + count + " controls, and these lines say another " +
            "number: " + string.Join("; ", wrong) + ".");
    }

    [Fact]
    public void TheReadmeHasOneSectionForEachHeading()
    {
        // Two sections with one heading, as the two License sections that once
        // closed the page, put the facts of one subject in two places, and a
        // reader finds only half of them.
        var repeated = Regex.Matches(Readme(), @"^## +(.+?)\s*$", RegexOptions.Multiline)
            .Select(match => match.Groups[1].Value)
            .GroupBy(name => name, StringComparer.OrdinalIgnoreCase)
            .Where(group => group.Count() > 1)
            .Select(group => group.Key)
            .ToArray();

        Assert.True(repeated.Length == 0,
            "README.md has more than one section with these headings: " + string.Join(", ", repeated) + ".");
    }

    [Fact]
    public void TheReadmeStatesTheFolderThatHoldsTheControls()
    {
        Assert.True(Directory.Exists(Path.Combine(Root(), "MaterialAOTWasm.Web", "Razor")),
            "MaterialAOTWasm.Web/Razor holds the .razor controls.");
        Assert.Contains("`MaterialAOTWasm.Web/Razor/`", Readme(), StringComparison.Ordinal);
    }

    [Fact]
    public void TheRepositoryLayoutNamesFoldersThatExist()
    {
        // The layout draws a folder tree. A folder that moved leaves a line that
        // points a reader at nothing, as the .razor controls did when they left
        // MaterialWasm for MaterialAOTWasm.Web.
        var root = Root();
        var block = LayoutBlock();
        var missing = new List<string>();
        string? parent = null;

        foreach (var raw in block.Split('\n'))
        {
            var line = raw.TrimEnd('\r');

            var top = Regex.Match(line, @"^(\S+)/\s{2,}");
            if (top.Success)
            {
                parent = top.Groups[1].Value;
                if (!Directory.Exists(Path.Combine(root, parent))) missing.Add(parent + "/");
                continue;
            }

            var child = Regex.Match(line, @"^  (\S+)/\s{2,}");
            if (!child.Success || parent is null) continue;

            var path = Path.Combine(parent, child.Groups[1].Value);
            if (!Directory.Exists(Path.Combine(root, path))) missing.Add(path + "/");
        }

        Assert.True(missing.Count == 0,
            "README.md lists these folders in its layout, but they do not exist: " + string.Join(", ", missing));

        // A folder line proves nothing about the tree unless it found the tree.
        Assert.True(parent is not null, "README.md has a repository layout with a folder tree.");
    }

    /// <summary>The number of .razor controls, as the Razor folder holds them.</summary>
    private static int ControlCount()
    {
        return Directory.GetFiles(Path.Combine(Root(), "MaterialAOTWasm.Web", "Razor"), "*.razor")
            .Count(file => !Shared.Contains(Path.GetFileNameWithoutExtension(file), StringComparer.OrdinalIgnoreCase));
    }

    /// <summary>The folder tree of the repository layout, without the fence.</summary>
    private static string LayoutBlock()
    {
        var readme = Readme();
        var heading = readme.IndexOf("## Repository layout", StringComparison.Ordinal);

        Assert.True(heading >= 0, "README.md has a section called Repository layout.");

        var open = readme.IndexOf("```", heading, StringComparison.Ordinal);
        var close = open < 0 ? -1 : readme.IndexOf("```", open + 3, StringComparison.Ordinal);

        Assert.True(open >= 0 && close > open, "The section called Repository layout holds a folder tree in a fence.");

        return readme.Substring(open + 3, close - open - 3);
    }

    private static string Readme()
    {
        return File.ReadAllText(Path.Combine(Root(), "README.md"));
    }

    private static string Root()
    {
        for (var dir = new DirectoryInfo(AppContext.BaseDirectory); dir is not null; dir = dir.Parent)
        {
            if (Directory.Exists(Path.Combine(dir.FullName, "MaterialAOTWasm.Web", "Razor"))) return dir.FullName;
        }

        throw new InvalidOperationException("The repository folder is above the test binary.");
    }
}
