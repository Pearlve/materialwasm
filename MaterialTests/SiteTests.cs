using System;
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
        var count = Directory.GetFiles(Path.Combine(root, "MaterialAOTWasm.Web", "Razor"), "*.razor").Length - 1;
        var info = File.ReadAllText(Path.Combine(root, "MaterialAotRazorSite", "SiteInfo.cs"));
        var match = Regex.Match(info, @"ControlCount\s*=\s*(\d+)");

        Assert.True(match.Success, "SiteInfo.cs names the control count.");
        Assert.Equal(count, int.Parse(match.Groups[1].Value));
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
