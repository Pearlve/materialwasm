using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Text.Json;
using System.Text.RegularExpressions;

namespace MaterialTests;

/// <summary>
/// The .razor site takes the controls from the control library, and the numbers
/// the page shows must match the files the library carries.
/// </summary>
public sealed class SiteTests
{
    [Fact]
    public void TheSiteUsesTheControlLibrary()
    {
        var root = Root();
        var project = File.ReadAllText(Path.Combine(root, "MaterialAotRazorSite", "MaterialAotRazorSite.csproj"));

        // The site runs on the real component model, so it references the
        // renderer and runtime rather than the repository's own model.
        Assert.Contains(
            "<ProjectReference Include=\"..\\MaterialAOTWasm.RealRenderer\\MaterialAOTWasm.RealRenderer.csproj\" />",
            project,
            StringComparison.Ordinal);
        Assert.Contains(
            "<ProjectReference Include=\"..\\MaterialWasm.Runtime\\MaterialWasm.Runtime.csproj\" />",
            project,
            StringComparison.Ordinal);
        Assert.DoesNotContain(
            "<ProjectReference Include=\"..\\MaterialAOTWasm.Web\\MaterialAOTWasm.Web.csproj\" />",
            project,
            StringComparison.Ordinal);
        // The control files come straight from the library folder, not from
        // a project reference through the Razor pass switch.
        Assert.Contains(
            "<MaterialRazorFile Include=\"..\\MaterialAOTWasm.Web\\Razor\\*.razor\">",
            project,
            StringComparison.Ordinal);
        Assert.DoesNotContain("<MaterialRazorLibrary", project, StringComparison.Ordinal);
        Assert.False(
            Directory.Exists(Path.Combine(root, "MaterialAotRazorSite", "Components", "Material")),
            "The site takes the controls from the library, so it holds no copy.");
    }

    [Fact]
    public void TheHeroCountMatchesTheControls()
    {
        var root = Root();

        // The two files the library holds that are not a control: the names every
        // page imports, and the parts the controls share, such as their size class
        // and the rules of a data annotation form.
        var shared = new HashSet<string>(StringComparer.OrdinalIgnoreCase)
        {
            "_Imports",
            "MaterialControl",
            "MatForm",
            "ValidationMessage",
        };

        var count = 0;
        foreach (var file in Directory.GetFiles(Path.Combine(root, "MaterialAOTWasm.Web", "Razor"), "*.razor"))
        {
            if (!shared.Contains(Path.GetFileNameWithoutExtension(file))) count++;
        }

        var info = File.ReadAllText(Path.Combine(root, "MaterialAotRazorSite", "Sections", "SiteInfo.razor"));
        var match = Regex.Match(info, @"ControlCount\s*=\s*(\d+)");

        Assert.True(match.Success, "SiteInfo.razor names the control count.");
        Assert.Equal(count, int.Parse(match.Groups[1].Value));
    }

    [Fact]
    public void TheDrawerListsEveryControl()
    {
        var root = Root();
        var info = File.ReadAllText(Path.Combine(root, "MaterialAotRazorSite", "Sections", "SiteInfo.razor"));
        var entries = Regex.Matches(info, @"^\s*\(""([^""]+)"", ""([a-z_]+)"", ""([a-z0-9-]+)"", ""([^""]+)""\),", RegexOptions.Multiline);
        var ids = new HashSet<string>();
        var groups = new HashSet<string>();

        // The C# page lists 105 group cards. Five pairs share one card, such as
        // Grid and Grid item. The library holds 122 .razor controls, and the page
        // leaves some of them out and adds the helpers it draws itself, such as
        // the async job card that shows a timer.
        Assert.Equal(105, entries.Count);
        foreach (Match entry in entries)
        {
            Assert.True(ids.Add(entry.Groups[3].Value), "Each card has its own id: " + entry.Groups[3].Value);
            groups.Add(entry.Groups[4].Value);
        }

        // The drawer puts a heading above each group of CONTROLS.md, so the
        // groups of the entries must be the headings the drawer shows.
        var headings = new[]
        {
            "Actions", "Inputs", "Selection", "Navigation", "Data display",
            "Feedback", "Layout", "Pickers", "Lists", "Motion",
        };
        Assert.Equal(headings.OrderBy(name => name), groups.OrderBy(name => name));
    }

    [Fact]
    public void EveryControlCardHasAClearDescriptionAndExample()
    {
        var root = Root();
        var cards = File.ReadAllText(Path.Combine(root, "MaterialAotRazorSite", "Sections", "ControlCards.razor"));
        var info = File.ReadAllText(Path.Combine(root, "MaterialAotRazorSite", "Sections", "SiteInfo.razor"));
        var cardPattern = new Regex(@"^\s*new\(""((?:[^""\\]|\\.)*)"",\s*""((?:[^""\\]|\\.)*)"",\s*""((?:[^""\\]|\\.)*)"",\s*""((?:[^""\\]|\\.)*)""", RegexOptions.Multiline);
        var cardMatches = cardPattern.Matches(cards);
        var infoMatches = Regex.Matches(info, @"^\s*\(""([^""]+)"", ""([a-z_]+)"", ""([a-z0-9-]+)"", ""([^""]+)""\),", RegexOptions.Multiline);

        Assert.Equal(105, cardMatches.Count);
        Assert.Equal(infoMatches.Count, cardMatches.Count);
        for (var i = 0; i < cardMatches.Count; i++)
        {
            var card = cardMatches[i];
            var id = card.Groups[1].Value;
            var description = card.Groups[3].Value;
            var code = card.Groups[4].Value;

            Assert.Equal(infoMatches[i].Groups[3].Value, id);
            Assert.False(string.IsNullOrWhiteSpace(description), id + " has a description.");
            Assert.EndsWith(".", description);
            Assert.False(string.IsNullOrWhiteSpace(code), id + " has an example.");
        }
    }

    [Fact]
    public void EveryControlCardHasALivePreview()
    {
        var root = Root();
        var cards = File.ReadAllText(Path.Combine(root, "MaterialAotRazorSite", "Sections", "ControlCards.razor"));
        var preview = File.ReadAllText(Path.Combine(root, "MaterialAotRazorSite", "Sections", "Preview.razor"));
        var cardPattern = new Regex(@"^\s*new\(""((?:[^""\\]|\\.)*)"",\s*""((?:[^""\\]|\\.)*)"",\s*""((?:[^""\\]|\\.)*)"",\s*""((?:[^""\\]|\\.)*)""", RegexOptions.Multiline);
        var cardMatches = cardPattern.Matches(cards);
        var casePattern = new Regex(@"^\s*case\s+""([^""]+)""\s*:", RegexOptions.Multiline);
        var cases = casePattern.Matches(preview)
            .Select(match => match.Groups[1].Value)
            .ToHashSet(StringComparer.Ordinal);

        Assert.True(cardMatches.Count > 0, "The scan found no control cards.");
        var missing = cardMatches
            .Select(match => match.Groups[2].Value)
            .Where(name => !cases.Contains(name))
            .OrderBy(name => name, StringComparer.Ordinal)
            .ToArray();

        Assert.True(
            missing.Length == 0,
            "These control cards have no live preview in Preview.razor: " + string.Join(", ", missing));
    }

    [Fact]
    public void EveryRazorParameterHasADocComment()
    {
        var root = Root();
        var razor = Path.Combine(root, "MaterialAOTWasm.Web", "Razor");
        var parameter = new Regex(@"\[Parameter");
        var documented = new Regex(@"///\s*<summary>.*?</summary>\s*\[Parameter[^\]]*\]\s*public", RegexOptions.Singleline);

        foreach (var file in Directory.GetFiles(razor, "*.razor"))
        {
            var text = File.ReadAllText(file);
            var count = parameter.Matches(text).Count;
            Assert.True(
                documented.Matches(text).Count == count,
                Path.GetFileName(file) + " documents every [Parameter] with an XML summary.");
        }
    }

    [Fact]
    public void TheLibraryStopsTheBuildWhenBaseIsMissing()
    {
        var root = Root();
        var folder = Path.Combine(Path.GetTempPath(), "material-library-" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(folder);

        try
        {
            var props = Path.Combine(root, "MaterialAOTWasm.Web", "buildTransitive", "MaterialAOTWasm.Web.props");
            var project =
                "<Project Sdk=\"Microsoft.NET.Sdk\">\n" +
                "  <PropertyGroup>\n" +
                "    <TargetFramework>net10.0</TargetFramework>\n" +
                "    <MaterialRazorLibrary>true</MaterialRazorLibrary>\n" +
                "  </PropertyGroup>\n" +
                "  <Import Project=\"" + props + "\" />\n" +
                "</Project>\n";

            File.WriteAllText(Path.Combine(folder, "Demo.csproj"), project);

            var (code, output) = Run("dotnet", "build Demo.csproj -c Release --nologo -v:q", folder);

            Assert.NotEqual(0, code);
            Assert.Contains("does not reference MaterialAOTWasm.Base", output, StringComparison.Ordinal);
        }
        finally
        {
            if (Directory.Exists(folder)) Directory.Delete(folder, true);
        }
    }

    [Fact]
    public void TheRazorPageGetsTheControlsForIntelliSense()
    {
        var root = Root();
        var folder = Path.Combine(Path.GetTempPath(), "material-intel-" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(folder);

        try
        {
            var props = Path.Combine(root, "MaterialAOTWasm.Web", "buildTransitive", "MaterialAOTWasm.Web.props");
            var targets = Path.Combine(root, "MaterialAOTWasm", "buildTransitive", "MaterialAOTWasm.Razor.targets");
            var project =
                "<Project Sdk=\"Microsoft.NET.Sdk\">\n" +
                "  <PropertyGroup>\n" +
                "    <TargetFramework>net10.0</TargetFramework>\n" +
                "    <RootNamespace>Demo</RootNamespace>\n" +
                "    <MaterialRazorLibrary>true</MaterialRazorLibrary>\n" +
                "    <MaterialRazorPass>false</MaterialRazorPass>\n" +
                "  </PropertyGroup>\n" +
                "  <Import Project=\"" + props + "\" />\n" +
                "  <Import Project=\"" + targets + "\" />\n" +
                "</Project>\n";

            File.WriteAllText(Path.Combine(folder, "Demo.csproj"), project);
            File.WriteAllText(Path.Combine(folder, "_Imports.razor"), "@using MaterialWasm\n");
            Directory.CreateDirectory(Path.Combine(folder, "Pages"));
            File.WriteAllText(Path.Combine(folder, "Pages", "Home.razor"), "<p>Hello</p>\n");

            var (code, output) = Run(
                "dotnet",
                "msbuild Demo.csproj -t:MaterialRazorIntelligence -p:DesignTimeBuild=true " +
                "-getItem:AdditionalFiles -getItem:Analyzer -getItem:ProjectCapability -nologo",
                folder);

            Assert.True(code == 0, "The intelligence target must run.\n" + output);

            using var json = JsonDocument.Parse(output);
            var items = json.RootElement.GetProperty("Items");
            var files = items.GetProperty("AdditionalFiles");
            var button = files.EnumerateArray().Single(item =>
                item.TryGetProperty("Link", out var link) && link.GetString() == "Components\\Material\\Button.razor");

            Assert.Equal("Q29tcG9uZW50c1xNYXRlcmlhbFxCdXR0b24ucmF6b3I=", button.GetProperty("TargetPath").GetString());

            // The language server puts an app page in the project only when the
            // app's .razor files and _Imports.razor are AdditionalFiles.
            var appFiles = files.EnumerateArray()
                .Select(item => item.GetProperty("Identity").GetString()!.Replace('\\', '/'))
                .ToArray();
            Assert.Contains(appFiles, path => path.EndsWith("/_Imports.razor", StringComparison.Ordinal));
            Assert.Contains(appFiles, path => path.EndsWith("/Pages/Home.razor", StringComparison.Ordinal));

            // The Razor source generator builds the control declarations. It
            // must be a real file: a bare name resolves under the app folder and
            // loads no analyzer, so the language server finds no controls.
            var analyzers = items.GetProperty("Analyzer");
            var razorAnalyzer = analyzers.EnumerateArray().Single(item =>
                item.GetProperty("Identity").GetString()!.EndsWith("Microsoft.CodeAnalysis.Razor.Compiler.dll", StringComparison.Ordinal));
            Assert.True(
                File.Exists(razorAnalyzer.GetProperty("FullPath").GetString()),
                "The Razor analyzer must exist at its full path.");
            Assert.Contains(analyzers.EnumerateArray(), item =>
                item.GetProperty("Identity").GetString()!.EndsWith("Microsoft.AspNetCore.Razor.Utilities.Shared.dll", StringComparison.Ordinal));

            var capabilities = items.GetProperty("ProjectCapability");
            Assert.Contains(capabilities.EnumerateArray(), item =>
                item.GetProperty("Identity").GetString() == "RazorWithoutSdk");
        }
        finally
        {
            if (Directory.Exists(folder)) Directory.Delete(folder, true);
        }
    }

    [Fact]
    public void TheRazorGateTakesACardWithTheSlotOfThePage()
    {
        // The demo sites show the card on its own, so no page puts a card with the
        // slot of the page inside a gate. This check builds that pair with the Razor
        // pass, as an app does, so the gate and the card must fit each other.
        var root = Root();
        var folder = Path.Combine(Path.GetTempPath(), "material-razor-gate-" + Guid.NewGuid().ToString("N"));
        var pass = Path.Combine(root, "MaterialAOTWasm", "buildTransitive", "razor-pass");
        var razor = Path.Combine(root, "MaterialAOTWasm.Web", "Razor");

        Directory.CreateDirectory(folder);

        try
        {
            // The pass, without the bin and work folders of another build.
            foreach (var file in Directory.GetFiles(pass))
            {
                File.Copy(file, Path.Combine(folder, Path.GetFileName(file)));
            }

            // The two controls and the names every page imports.
            foreach (var name in new[] { "_Imports.razor", "PageGate.razor", "SignInCard.razor" })
            {
                File.Copy(Path.Combine(razor, name), Path.Combine(folder, name));
            }

            // The page that puts them together, with one control in the slot.
            File.Copy(
                Path.Combine(root, "MaterialTests", "Data", "SignInGate.razor"),
                Path.Combine(folder, "SignInGate.razor"));

            var (code, output) = Run("dotnet", "build RazorPass.csproj -c Release --nologo -v:q", folder);

            Assert.True(code == 0, "A card with the slot of the page must build inside a gate.\n" + output);

            // A name that finds no component falls back to plain markup with this
            // warning, so the pair must build without it.
            Assert.DoesNotContain("RZ10012", output, StringComparison.Ordinal);

            // The generated C# gives the gate its Login and the card its Extra, so
            // the one slot of the card sits inside a gate.
            var page = Directory.GetFiles(
                Path.Combine(folder, "work", "gen"), "SignInGate_razor.g.cs", SearchOption.AllDirectories);

            Assert.Single(page);

            var generated = File.ReadAllText(page[0]);
            Assert.Contains("\"Login\"", generated, StringComparison.Ordinal);
            Assert.Contains("\"Extra\"", generated, StringComparison.Ordinal);

            // The Razor pass maps its generated C# back to the original .razor
            // file, so a debugger opens the source that was written.
            Assert.Contains("#line", generated, StringComparison.Ordinal);
            Assert.Contains(Path.Combine(folder, "SignInGate.razor"), generated, StringComparison.Ordinal);
        }
        finally
        {
            if (Directory.Exists(folder)) Directory.Delete(folder, true);
        }
    }

    /// <summary>Runs a command and gives its exit code and its output.</summary>
    private static (int Code, string Output) Run(string file, string arguments, string folder)
    {
        var start = new ProcessStartInfo(file, arguments)
        {
            WorkingDirectory = folder,
            RedirectStandardOutput = true,
            RedirectStandardError = true,
            UseShellExecute = false,
        };

        using var process = Process.Start(start)!;
        var output = process.StandardOutput.ReadToEnd() + process.StandardError.ReadToEnd();
        process.WaitForExit(180_000);

        return (process.ExitCode, output);
    }

    /// <summary>The folder of the repository, found above the test binary.</summary>
    private static string Root()
    {
        var directory = new DirectoryInfo(AppContext.BaseDirectory);
        while (directory is not null)
        {
            if (Directory.Exists(Path.Combine(directory.FullName, "MaterialAOTWasm.Web", "Razor"))) return directory.FullName;
            directory = directory.Parent;
        }

        throw new InvalidOperationException("The repository folder is above the test binary.");
    }
}
