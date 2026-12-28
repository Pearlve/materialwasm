using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.RegularExpressions;

namespace MaterialTests;

/// <summary>
/// One stylesheet serves both paths: a control of either path draws the md-*
/// classes that material.css styles. These tests read the classes of the .razor
/// controls and of their C# partners, so a control that changes a class name
/// without the stylesheet fails here instead of losing its look on the page.
/// </summary>
public sealed class StyleParityTests
{
    /// <summary>
    /// The classes a control draws that the stylesheet gives no rule of its own,
    /// and no rule of a name that starts with it. The block rule sets the look of
    /// the part, so a rule of its own would only repeat it.
    /// </summary>
    private static readonly string[] NoRuleOfItsOwn =
    {
        // A part inside a block. The block rule sets the layout and the text, so
        // a rule for the part would repeat it.
        "md-bottom-nav__label",
        "md-chip__label",
        "md-combo__item-label",
        "md-element",
        "md-fab__icon",
        "md-menu__item-label",
        "md-menu__surface",
        "md-navmenu__title",
        "md-pagination__label",
        "md-palette__label",
        "md-rail__footer",
        "md-rail__header",
        "md-segmented__label",
        "md-shell__rail-slot",
        "md-speed-dial__label",
        "md-split__anchor",
        "md-tab__label",
        "md-table__cell",
        "md-table__sort-label",
        "md-timeline__content",
        "md-tree__label",
        "md-vlist__text",
        "md-wizard__steps",

        // A footer button. The footer gap spaces it, and the class marks the
        // export button for tests and page checks.
        "md-datagrid__export",

        // A clear button or an icon of a control, whose size and colour come
        // from the rule of the control around it.
        "md-field__clear",
        "md-otp__clear",
        "md-table__expand-icon",
        "md-table__sort-icon",

        // A marker where the base block is already the look: the outlined field
        // is the base field, the normal size is the base size.
        "md-chart--area",
        "md-chart--bar",
        "md-datagrid--details",
        "md-field--disabled",
        "md-field--outlined",
        "md-range--reversed",
        "md-size--normal",
        "md-table--details",

        // A state that the code draws with an inline style or with a class that
        // the stylesheet already has on the parent.
        "md-table__cell--editing",
        "md-toast--gone",
    };

    [Fact]
    public void EachClassOfAControlIsInTheStylesheet()
    {
        var styled = StylesheetClasses();
        var used = new SortedDictionary<string, SortedSet<string>>(StringComparer.Ordinal);

        Collect(RazorClasses(), used);
        Collect(CsharpClasses(), used);

        // A scan that finds nothing proves nothing: an empty set needs no style,
        // so the two paths must give names. A stylesheet scan that goes wrong
        // fails on its own, because then every name is unknown.
        Assert.True(used.Count > 0, "The scan found no md-* class in a control.");

        var unknown = used.Keys
            .Where(name => !Styled(name, styled))
            .Except(NoRuleOfItsOwn, StringComparer.Ordinal)
            .OrderBy(name => name, StringComparer.Ordinal)
            .ToArray();

        Assert.True(
            unknown.Length == 0,
            "These classes come from a control and material.css has no rule for them. Add the rule, or " +
            "add the name to NoRuleOfItsOwn with its reason:\n" +
            string.Join("\n", unknown.Select(name => "  " + name + " in " + string.Join(", ", used[name]))));

        // A name that gains a rule, or that no control draws any more, must leave
        // the list, because a stale entry would hide the next lost style.
        var stale = NoRuleOfItsOwn
            .Where(name => Styled(name, styled) || !used.ContainsKey(name))
            .OrderBy(name => name, StringComparer.Ordinal)
            .ToArray();

        Assert.True(
            stale.Length == 0,
            "These names need no entry in NoRuleOfItsOwn any more: " +
            string.Join(", ", stale) + ". Remove each one that now has a rule or that no control draws.");
    }

    /// <summary>
    /// True when the stylesheet names the class, or names a class that starts
    /// with it and a dash: .md-hide--above-small proves that .md-hide is the
    /// class of the stylesheet, and the modifier draws the look.
    /// </summary>
    private static bool Styled(string name, HashSet<string> styled)
    {
        return styled.Contains(name) ||
               styled.Any(other => other.Length > name.Length && other.StartsWith(name, StringComparison.Ordinal) &&
                                   (other[name.Length] == '-' || other[name.Length] == '_'));
    }

    private static void Collect(Dictionary<string, string[]> source, SortedDictionary<string, SortedSet<string>> into)
    {
        foreach (var pair in source)
        {
            foreach (var name in pair.Value)
            {
                if (!into.TryGetValue(name, out var files)) into[name] = files = new SortedSet<string>(StringComparer.Ordinal);
                files.Add(pair.Key);
            }
        }
    }

    /// <summary>The md-* classes that material.css gives a rule to, by name.</summary>
    private static HashSet<string> StylesheetClasses()
    {
        var text = File.ReadAllText(Path.Combine(Root(), "MaterialWasm", "wwwroot", "material.css"));

        return new HashSet<string>(Regex.Matches(text, @"\.(md-[A-Za-z0-9_-]+)").Select(m => m.Groups[1].Value),
            StringComparer.Ordinal);
    }

    /// <summary>The classes each .razor control draws, under the file name.</summary>
    private static Dictionary<string, string[]> RazorClasses()
    {
        return Sources(Path.Combine(Root(), "MaterialAOTWasm.Web", "Razor"), "*.razor", whole: true);
    }

    /// <summary>The classes each C# source file draws, under the file name.</summary>
    private static Dictionary<string, string[]> CsharpClasses()
    {
        return Sources(Path.Combine(Root(), "MaterialWasm"), "*.cs", whole: false);
    }

    /// <summary>
    /// The md-* classes of a set of files. A .razor file is markup and code, so
    /// the whole text counts. A C# file holds the classes in words, so only the
    /// words inside a string literal count.
    /// </summary>
    private static Dictionary<string, string[]> Sources(string folder, string pattern, bool whole)
    {
        var found = new Dictionary<string, string[]>(StringComparer.Ordinal);

        foreach (var file in Directory.GetFiles(folder, pattern, SearchOption.AllDirectories))
        {
            var name = Path.GetFileName(file);

            // bin and obj hold what the build wrote, not a control.
            if (file.Contains(@"\bin\", StringComparison.OrdinalIgnoreCase) ||
                file.Contains(@"\obj\", StringComparison.OrdinalIgnoreCase)) continue;

            var text = File.ReadAllText(file);

            if (whole)
            {
                found[name] = Classes(text);
                continue;
            }

            // A name of an event of the page starts with md- too, as the events
            // of the menu do, so it is not a class and the scan leaves it out.
            var literals = Regex.Replace(
                text, @"\.?On(?:Value|Checked|Submit|Enter|Key|KeyDown)?\(\s*""[^""]*""", "On(\"\")");
            var words = Regex.Matches(literals, @"""(?:[^""\\\n]|\\.)*""")
                .Select(match => match.Value)
                .ToArray();

            found[name] = words.SelectMany(Classes).ToArray();
        }

        return found;
    }

    /// <summary>The md-* class names of a text, without a prefix that holds more of the name.</summary>
    private static string[] Classes(string text)
    {
        var names = new List<string>();

        // The lookbehind leaves out a custom property, as --md-accent is.
        foreach (Match match in Regex.Matches(text, @"(?<![-\w])md-[A-Za-z0-9_-]+"))
        {
            var name = match.Value;

            // A name that stops at a dash is a prefix, and the code adds the rest,
            // as "md-menu--" + kind does. No rule can cover half a name.
            if (name.EndsWith("-", StringComparison.Ordinal) || name.EndsWith("_", StringComparison.Ordinal)) continue;

            names.Add(name);
        }

        return names.ToArray();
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
