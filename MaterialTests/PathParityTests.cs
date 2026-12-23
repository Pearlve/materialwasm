using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.RegularExpressions;

namespace MaterialTests;

/// <summary>
/// A page can use the C# controls or the .razor controls, and both paths offer
/// the same set. These tests read the source of the two paths, so a control or
/// an event that leaves one path fails here, before a page finds it missing.
/// </summary>
public sealed class PathParityTests
{
    /// <summary>
    /// The classes of the C# path with no .razor file of the same name. They are
    /// not controls: the size service and its class helper, the form model, the
    /// motion helper, the group of a NavMenu, which the .razor NavMenu takes as
    /// a record, the record of a picked file, the two validation providers, and
    /// the queue behind the toasts. TreeRow is the C# row of a TreeTable; the
    /// .razor TreeTable keeps its rows in the nested TreeTable.TreeRow class.
    /// The .razor path does the same jobs with MaterialControl.SizeCss (which
    /// reads MaterialSize), MatForm, ValidationMessage, SnackbarHost and the
    /// motion of the stylesheet.
    /// </summary>
    private static readonly string[] CsharpOnly =
    {
        "ControlSizeCss",
        "MaterialSize",
        "ErrorProvider",
        "FormModel",
        "Motion",
        "NavMenuGroup",
        "PickedFile",
        "ToastQueue",
        "ValidationProvider",
        "TreeRow",
    };

    /// <summary>
    /// The .razor files with no C# class of the same name. Each does a job that
    /// the C# path does with a class of another name: MatForm, Form and
    /// FormRules hold the rules that FormModel and the providers hold; DialogHost
    /// and SnackbarHost hold the one dialog and the one snackbar that the C# path
    /// keeps itself; MaterialControl holds the sizes and the rule set;
    /// ValidationMessage shows the text that ErrorProvider shows; ThemeProvider
    /// wraps a part of the page in a scheme and an accent; PageLayout is a page
    /// frame made of named slots.
    /// </summary>
    private static readonly string[] RazorOnly =
    {
        "MatForm",
        "DialogHost",
        "Form",
        "FormRules",
        "MaterialControl",
        "PageLayout",
        "SnackbarHost",
        "ThemeProvider",
        "ValidationMessage",
    };

    /// <summary>
    /// The events that the C# path listens for and the .razor path does not. A
    /// toast of ToastQueue leaves when its bar animation ends; the .razor path
    /// shows a snackbar with no queue, so it has no such event.
    /// </summary>
    private static readonly string[] CsharpEventsOnly =
    {
        "animationend",
    };

    /// <summary>
    /// The events that the .razor path listens for and the C# path does not. The
    /// .razor FileField takes a file that lands on it, where the C# FileField
    /// reads the input only. The fields of the .razor path also read a key up,
    /// where the C# fields use a key down. The .razor virtual list and table
    /// listen for a scroll to move their row window; the C# virtual list windows
    /// rows with its own listener in dom.js.
    /// </summary>
    private static readonly string[] RazorEventsOnly =
    {
        "dragenter",
        "dragleave",
        "drop",
        "keyup",
        "scroll",
    };

    [Fact]
    public void EveryControlLivesOnBothPaths()
    {
        var csharp = CsharpControls();
        var razor = RazorControls();

        // Two empty sets are equal, so a scan that finds no file would pass.
        Assert.True(csharp.Length > 0, "The scan found no C# control. Check the folder and the pattern.");
        Assert.True(razor.Length > 0, "The scan found no .razor control. Check the folder and the pattern.");

        var missingInRazor = Apart(csharp, razor, CsharpOnly);
        var missingInCsharp = Apart(razor, csharp, RazorOnly);

        Assert.True(
            missingInRazor.Length == 0,
            "These controls live on the C# path only. Add the .razor control, or add the name to " +
            "CsharpOnly with its reason: " + string.Join(", ", missingInRazor));

        Assert.True(
            missingInCsharp.Length == 0,
            "These controls live on the .razor path only. Add the C# control, or add the name to " +
            "RazorOnly with its reason: " + string.Join(", ", missingInCsharp));

        // A list that no longer matches the source would hide a lost control, so
        // each entry must still have its side.
        var stale = CsharpOnly.Except(csharp, StringComparer.Ordinal)
            .Concat(RazorOnly.Except(razor, StringComparer.Ordinal))
            .ToArray();

        Assert.True(
            stale.Length == 0,
            "The test lists these names as one path only, but that path no longer has them: " +
            string.Join(", ", stale));
    }

    [Fact]
    public void BothPathsListenForTheSameEvents()
    {
        var csharp = CsharpEvents();
        var razor = RazorEvents();

        Assert.True(csharp.Length > 0, "The scan found no event of the C# path. Check the folder and the pattern.");
        Assert.True(razor.Length > 0, "The scan found no event of the .razor path. Check the folder and the pattern.");

        var missingInRazor = Apart(csharp, razor, CsharpEventsOnly);
        var missingInCsharp = Apart(razor, csharp, RazorEventsOnly);

        Assert.True(
            missingInRazor.Length == 0,
            "The C# path listens for these events and no .razor control does. Add the event to the " +
            "control, or add the name to CsharpEventsOnly with its reason: " + string.Join(", ", missingInRazor));

        Assert.True(
            missingInCsharp.Length == 0,
            "The .razor path listens for these events and no C# control does. Add the event to the " +
            "control, or add the name to RazorEventsOnly with its reason: " + string.Join(", ", missingInCsharp));

        var stale = CsharpEventsOnly.Except(csharp, StringComparer.Ordinal)
            .Concat(RazorEventsOnly.Except(razor, StringComparer.Ordinal))
            .ToArray();

        Assert.True(
            stale.Length == 0,
            "The test lists these events as one path only, but that path no longer listens for them: " +
            string.Join(", ", stale));
    }

    /// <summary>The names of one path that the other path and the known list do not hold.</summary>
    private static string[] Apart(IEnumerable<string> path, IEnumerable<string> other, string[] known)
    {
        return path.Except(other, StringComparer.Ordinal)
            .Except(known, StringComparer.Ordinal)
            .OrderBy(name => name, StringComparer.Ordinal)
            .ToArray();
    }

    /// <summary>The names of the public classes of the C# path.</summary>
    private static string[] CsharpControls()
    {
        var declaration = new Regex(
            @"^public\s+(?:sealed\s+|static\s+|partial\s+|abstract\s+)*class\s+(\w+)",
            RegexOptions.Multiline);

        var names = new List<string>();

        foreach (var file in Files("MaterialWasm", "Components", "*.cs"))
        {
            foreach (Match match in declaration.Matches(File.ReadAllText(file)))
            {
                names.Add(match.Groups[1].Value);
            }
        }

        return names.Distinct(StringComparer.Ordinal).OrderBy(name => name, StringComparer.Ordinal).ToArray();
    }

    /// <summary>The names of the .razor files, which are the names of the controls.</summary>
    private static string[] RazorControls()
    {
        var names = new List<string>();

        foreach (var file in Files("MaterialAOTWasm.Web", "Razor", "*.razor"))
        {
            var name = Path.GetFileNameWithoutExtension(file);

            // _Imports holds the names every page imports, not a control.
            if (name.Length == 0 || name.StartsWith("_", StringComparison.Ordinal)) continue;

            names.Add(name);
        }

        return names.Distinct(StringComparer.Ordinal).OrderBy(name => name, StringComparer.Ordinal).ToArray();
    }

    /// <summary>The DOM events that a control of the C# path listens for.</summary>
    private static string[] CsharpEvents()
    {
        var events = new List<string>();

        foreach (var file in Files("MaterialWasm", "Components", "*.cs"))
        {
            var text = File.ReadAllText(file);

            // On, OnValue and OnChecked take the name of the event as a word.
            foreach (Match match in Regex.Matches(text, "\\.On(?:Value|Checked)?\\(\"([a-z]+)\""))
            {
                events.Add(match.Groups[1].Value);
            }

            // The named helpers send an event of the DOM: a submit, or a key down.
            if (text.Contains("OnSubmit(", StringComparison.Ordinal)) events.Add("submit");
            if (text.Contains("OnEnter(", StringComparison.Ordinal)) events.Add("keydown");
            if (text.Contains("OnKey(", StringComparison.Ordinal)) events.Add("keydown");
            if (text.Contains("OnKeyDown(", StringComparison.Ordinal)) events.Add("keydown");
        }

        return events.Distinct(StringComparer.Ordinal).OrderBy(name => name, StringComparer.Ordinal).ToArray();
    }

    /// <summary>The events that a .razor control listens for, from its @on names.</summary>
    private static string[] RazorEvents()
    {
        var events = new List<string>();

        foreach (var file in Files("MaterialAOTWasm.Web", "Razor", "*.razor"))
        {
            foreach (Match match in Regex.Matches(File.ReadAllText(file), "@on([a-z]+)\\s*="))
            {
                events.Add(match.Groups[1].Value);
            }
        }

        return events.Distinct(StringComparer.Ordinal).OrderBy(name => name, StringComparer.Ordinal).ToArray();
    }

    private static IEnumerable<string> Files(string first, string second, string pattern)
    {
        var folder = Path.Combine(Root(), first, second);

        // A wrong folder or pattern gives no file, and a test on no file proves nothing.
        if (!Directory.Exists(folder))
        {
            throw new InvalidOperationException("The scan found no folder at " + folder + ".");
        }

        var files = Directory.GetFiles(folder, pattern)
            .OrderBy(path => path, StringComparer.Ordinal)
            .ToArray();

        if (files.Length == 0)
        {
            throw new InvalidOperationException("The scan found no " + pattern + " file in " + folder + ".");
        }

        return files;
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
