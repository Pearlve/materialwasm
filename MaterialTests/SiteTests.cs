using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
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

        Assert.Contains(
            "<ProjectReference Include=\"..\\MaterialAOTWasm.Web\\MaterialAOTWasm.Web.csproj\" />",
            project,
            StringComparison.Ordinal);
        Assert.Contains("<MaterialRazorLibrary>true</MaterialRazorLibrary>", project, StringComparison.Ordinal);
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
            "DataForm",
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
        var entries = Regex.Matches(info, "\\(\"([^\"]+)\", \"([a-z_]+)\", \"([a-z0-9-]+)\"\\),");
        var ids = new HashSet<string>();

        // The C# page lists 100 cards: the 98 .razor controls, less the two the
        // C# page does not have, plus the three it has and the library does not,
        // plus the async job card that shows a timer.
        Assert.Equal(100, entries.Count);
        foreach (Match entry in entries)
        {
            Assert.True(ids.Add(entry.Groups[3].Value), "Each control has its own card id: " + entry.Groups[3].Value);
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
