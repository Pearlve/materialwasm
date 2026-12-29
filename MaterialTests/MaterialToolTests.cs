using System;
using System.IO;
using System.IO.Compression;
using System.Security.Cryptography;
using System.Text;
using System.Text.RegularExpressions;
using MaterialTool;

namespace MaterialTests;

/// <summary>
/// The tool copies a control into a project and records what it wrote, so an
/// update replaces the files the user left alone and keeps the ones they changed.
/// </summary>
public sealed class MaterialToolTests
{
    [Fact]
    public void UpdateKeepsTheFileTheUserChanged()
    {
        var folder = Path.Combine(Path.GetTempPath(), "material-tool-" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(folder);

        var started = Directory.GetCurrentDirectory();
        try
        {
            // The tool reads the project folder from the current folder, so the
            // test gives it a scratch project instead of this repository.
            File.WriteAllText(Path.Combine(folder, "Demo.csproj"), "<Project Sdk=\"Microsoft.NET.Sdk\"></Project>");
            Directory.SetCurrentDirectory(folder);

            Assert.Equal(0, Program.Run(new[] { "add", "button" }));

            var folderOfFiles = Path.Combine(folder, "Components", "Material");
            var actions = Path.Combine(folderOfFiles, "Actions.cs");
            var feedback = Path.Combine(folderOfFiles, "Feedback.cs");

            Assert.True(File.Exists(actions), "The tool writes the file that holds Button.");
            Assert.True(File.Exists(feedback), "SplitButton opens a Menu, so the menu file comes with it.");
            Assert.True(File.Exists(Path.Combine(folder, "material.json")), "The tool records what it wrote.");

            // A page that changes a copied file must keep the change.
            var mine = File.ReadAllText(actions) + Environment.NewLine + "// mine" + Environment.NewLine;
            File.WriteAllText(actions, mine);

            Assert.Equal(0, Program.Run(new[] { "update" }));

            Assert.Equal(mine, File.ReadAllText(actions));
            Assert.DoesNotContain("// mine", File.ReadAllText(feedback), StringComparison.Ordinal);
        }
        finally
        {
            Directory.SetCurrentDirectory(started);
            if (Directory.Exists(folder)) Directory.Delete(folder, true);
        }
    }

    [Fact]
    public void AddCopiesTheRazorControlAndTopsUpImports()
    {
        var folder = Path.Combine(Path.GetTempPath(), "material-tool-" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(folder);

        var started = Directory.GetCurrentDirectory();
        try
        {
            File.WriteAllText(Path.Combine(folder, "Demo.csproj"), "<Project Sdk=\"Microsoft.NET.Sdk\"></Project>");
            Directory.SetCurrentDirectory(folder);

            Assert.Equal(0, Program.Run(new[] { "add", "button", "--razor" }));

            var copy = Path.Combine(folder, "Components", "Material");
            var razor = Path.Combine(copy, "Button.razor");
            Assert.True(File.Exists(razor), "The tool copies the .razor file.");
            Assert.Contains("@onclick", File.ReadAllText(razor), StringComparison.Ordinal);

            var imports = Path.Combine(copy, "_Imports.razor");
            Assert.True(File.Exists(imports), "A .razor control takes its @using lines from _Imports.razor.");

            var text = File.ReadAllText(imports);
            Assert.Contains("@using Microsoft.AspNetCore.Components\n", text.Replace("\r\n", "\n"), StringComparison.Ordinal);
            Assert.Contains("@using Microsoft.AspNetCore.Components.Web", text, StringComparison.Ordinal);
            Assert.DoesNotContain("_Imports.razor", File.ReadAllText(Path.Combine(folder, "material.json")), StringComparison.Ordinal);

            // A second add leaves the imports as they are: no line twice.
            Assert.Equal(0, Program.Run(new[] { "add", "button", "--razor" }));
            Assert.Equal(text, File.ReadAllText(imports));
        }
        finally
        {
            Directory.SetCurrentDirectory(started);
            if (Directory.Exists(folder)) Directory.Delete(folder, true);
        }
    }

    [Fact]
    public void NoControlUnderThatNameIsAnError()
    {
        var started = Directory.GetCurrentDirectory();
        try
        {
            var folder = Path.Combine(Path.GetTempPath(), "material-tool-" + Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(folder);
            Directory.SetCurrentDirectory(folder);

            Assert.Equal(1, Program.Run(new[] { "add", "no-such-control" }));
            Assert.False(Directory.Exists(Path.Combine(folder, "Components")));

            Directory.SetCurrentDirectory(started);
            Directory.Delete(folder, true);
        }
        finally
        {
            Directory.SetCurrentDirectory(started);
        }
    }

    [Fact]
    public void AddReplacesTheCopyTheToolWrote()
    {
        var folder = Path.Combine(Path.GetTempPath(), "material-tool-" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(folder);

        var started = Directory.GetCurrentDirectory();
        try
        {
            File.WriteAllText(Path.Combine(folder, "Demo.csproj"), "<Project Sdk=\"Microsoft.NET.Sdk\"></Project>");
            Directory.SetCurrentDirectory(folder);

            Assert.Equal(0, Program.Run(new[] { "add", "button" }));

            var actions = Path.Combine(folder, "Components", "Material", "Actions.cs");
            var carried = File.ReadAllText(actions);

            // An older copy of the tool wrote this text, and the record names it,
            // so the file is not the user's work. Add must replace it.
            var older = carried + "// older" + Environment.NewLine;
            File.WriteAllText(actions, older);

            var manifest = Path.Combine(folder, "material.json");
            var record = File.ReadAllText(manifest);
            File.WriteAllText(manifest, record.Replace(Hash(carried), Hash(older), StringComparison.Ordinal));

            Assert.Equal(0, Program.Run(new[] { "add", "button" }));

            Assert.Equal(carried, File.ReadAllText(actions));
        }
        finally
        {
            Directory.SetCurrentDirectory(started);
            if (Directory.Exists(folder)) Directory.Delete(folder, true);
        }
    }

    [Fact]
    public void AddKeepsTheCopyTheUserChanged()
    {
        var folder = Path.Combine(Path.GetTempPath(), "material-tool-" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(folder);

        var started = Directory.GetCurrentDirectory();
        try
        {
            File.WriteAllText(Path.Combine(folder, "Demo.csproj"), "<Project Sdk=\"Microsoft.NET.Sdk\"></Project>");
            Directory.SetCurrentDirectory(folder);

            Assert.Equal(0, Program.Run(new[] { "add", "button" }));

            var actions = Path.Combine(folder, "Components", "Material", "Actions.cs");
            var mine = File.ReadAllText(actions) + "// mine" + Environment.NewLine;
            File.WriteAllText(actions, mine);

            Assert.Equal(0, Program.Run(new[] { "add", "button" }));

            Assert.Equal(mine, File.ReadAllText(actions));
        }
        finally
        {
            Directory.SetCurrentDirectory(started);
            if (Directory.Exists(folder)) Directory.Delete(folder, true);
        }
    }

    [Fact]
    public void AddAndUpdateWarnWhenTheRecordIsFromAnotherTool()
    {
        var folder = Path.Combine(Path.GetTempPath(), "material-tool-" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(folder);

        var started = Directory.GetCurrentDirectory();
        try
        {
            File.WriteAllText(Path.Combine(folder, "Demo.csproj"), "<Project Sdk=\"Microsoft.NET.Sdk\"></Project>");
            Directory.SetCurrentDirectory(folder);

            Assert.Equal(0, Program.Run(new[] { "add", "button" }));

            var manifest = Path.Combine(folder, "material.json");
            var json = File.ReadAllText(manifest);

            // A record from another tool, as a stale binary leaves behind.
            string RunWithStaleRecord(params string[] args)
            {
                var stale = Regex.Replace(json, "\"version\": \"[^\"]*\"", "\"version\": \"0.0.0-stale\"");
                File.WriteAllText(manifest, stale);

                var error = new StringWriter();
                var previous = Console.Error;
                Console.SetError(error);
                try
                {
                    Assert.Equal(0, Program.Run(args));
                }
                finally
                {
                    Console.SetError(previous);
                }

                return error.ToString();
            }

            var fromAdd = RunWithStaleRecord("add", "button");
            Assert.Contains("warning", fromAdd, StringComparison.OrdinalIgnoreCase);
            Assert.Contains("0.0.0-stale", fromAdd, StringComparison.Ordinal);

            var fromUpdate = RunWithStaleRecord("update");
            Assert.Contains("warning", fromUpdate, StringComparison.OrdinalIgnoreCase);
            Assert.Contains("0.0.0-stale", fromUpdate, StringComparison.Ordinal);
        }
        finally
        {
            Directory.SetCurrentDirectory(started);
            if (Directory.Exists(folder)) Directory.Delete(folder, true);
        }
    }

    [Fact]
    public void NoWarningWhenTheRecordMatchesThisTool()
    {
        var folder = Path.Combine(Path.GetTempPath(), "material-tool-" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(folder);

        var started = Directory.GetCurrentDirectory();
        try
        {
            File.WriteAllText(Path.Combine(folder, "Demo.csproj"), "<Project Sdk=\"Microsoft.NET.Sdk\"></Project>");
            Directory.SetCurrentDirectory(folder);

            // The tool writes the record, so the record names this tool.
            Assert.Equal(0, Program.Run(new[] { "add", "button" }));

            var error = new StringWriter();
            var previous = Console.Error;
            Console.SetError(error);
            try
            {
                Assert.Equal(0, Program.Run(new[] { "add", "button" }));
                Assert.Equal(0, Program.Run(new[] { "update" }));
            }
            finally
            {
                Console.SetError(previous);
            }

            Assert.DoesNotContain("warning", error.ToString(), StringComparison.OrdinalIgnoreCase);
        }
        finally
        {
            Directory.SetCurrentDirectory(started);
            if (Directory.Exists(folder)) Directory.Delete(folder, true);
        }
    }

    [Fact]
    public void AddSaysUnchangedWhenOnlyTheLineEndingsDiffer()
    {
        var folder = Path.Combine(Path.GetTempPath(), "material-tool-" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(folder);

        var started = Directory.GetCurrentDirectory();
        try
        {
            File.WriteAllText(Path.Combine(folder, "Demo.csproj"), "<Project Sdk=\"Microsoft.NET.Sdk\"></Project>");
            Directory.SetCurrentDirectory(folder);

            Assert.Equal(0, Program.Run(new[] { "add", "button" }));

            // A Windows checkout turns the line endings into CRLF. The file is
            // still the tool's copy, so add must not call it the user's work.
            var actions = Path.Combine(folder, "Components", "Material", "Actions.cs");
            var carried = File.ReadAllText(actions);
            File.WriteAllText(actions, carried.Replace("\r\n", "\n").Replace("\n", "\r\n"));

            var output = new StringWriter();
            var previous = Console.Out;
            Console.SetOut(output);
            try
            {
                Assert.Equal(0, Program.Run(new[] { "add", "button" }));
            }
            finally
            {
                Console.SetOut(previous);
            }

            Assert.Contains("unchanged", output.ToString(), StringComparison.OrdinalIgnoreCase);
            Assert.DoesNotContain("kept", output.ToString(), StringComparison.OrdinalIgnoreCase);
        }
        finally
        {
            Directory.SetCurrentDirectory(started);
            if (Directory.Exists(folder)) Directory.Delete(folder, true);
        }
    }

    [Fact]
    public void StatusShowsEachFileAsItStands()
    {
        var folder = Path.Combine(Path.GetTempPath(), "material-tool-" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(folder);

        var started = Directory.GetCurrentDirectory();
        try
        {
            File.WriteAllText(Path.Combine(folder, "Demo.csproj"), "<Project Sdk=\"Microsoft.NET.Sdk\"></Project>");
            Directory.SetCurrentDirectory(folder);

            Assert.Equal(0, Program.Run(new[] { "add", "button", "card" }));

            var material = Path.Combine(folder, "Components", "Material");
            var actions = Path.Combine(material, "Actions.cs");
            File.WriteAllText(actions, File.ReadAllText(actions) + "// mine" + Environment.NewLine);
            File.Delete(Path.Combine(material, "Feedback.cs"));

            var output = new StringWriter();
            var previous = Console.Out;
            Console.SetOut(output);
            try
            {
                Assert.Equal(0, Program.Run(new[] { "status" }));
            }
            finally
            {
                Console.SetOut(previous);
            }

            var text = output.ToString();
            Assert.Contains("changed", text, StringComparison.OrdinalIgnoreCase);
            Assert.Contains("missing", text, StringComparison.OrdinalIgnoreCase);
            Assert.Contains("same", text, StringComparison.OrdinalIgnoreCase);
        }
        finally
        {
            Directory.SetCurrentDirectory(started);
            if (Directory.Exists(folder)) Directory.Delete(folder, true);
        }
    }

    [Fact]
    public void DryRunWritesNothing()
    {
        var folder = Path.Combine(Path.GetTempPath(), "material-tool-" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(folder);

        var started = Directory.GetCurrentDirectory();
        try
        {
            File.WriteAllText(Path.Combine(folder, "Demo.csproj"), "<Project Sdk=\"Microsoft.NET.Sdk\"></Project>");
            Directory.SetCurrentDirectory(folder);

            var output = new StringWriter();
            var previous = Console.Out;
            Console.SetOut(output);
            try
            {
                Assert.Equal(0, Program.Run(new[] { "add", "button", "--dry-run" }));
            }
            finally
            {
                Console.SetOut(previous);
            }

            Assert.Contains("would copy", output.ToString(), StringComparison.OrdinalIgnoreCase);
            Assert.False(Directory.Exists(Path.Combine(folder, "Components")), "A dry run writes no file.");
            Assert.False(File.Exists(Path.Combine(folder, "material.json")), "A dry run writes no record.");
        }
        finally
        {
            Directory.SetCurrentDirectory(started);
            if (Directory.Exists(folder)) Directory.Delete(folder, true);
        }
    }

    [Fact]
    public void ApplyWritesThePresetLinksItAndUpdatesTheProject()
    {
        var folder = Path.Combine(Path.GetTempPath(), "material-tool-" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(folder);

        var started = Directory.GetCurrentDirectory();
        try
        {
            File.WriteAllText(
                Path.Combine(folder, "Demo.csproj"),
                "<Project Sdk=\"Microsoft.NET.Sdk\">\n  <PropertyGroup>\n    <EnableDefaultContentItems>false</EnableDefaultContentItems>\n  </PropertyGroup>\n</Project>\n");
            File.WriteAllText(
                Path.Combine(folder, "index.html"),
                "<!doctype html>\n<html>\n<head>\n  <link rel=\"stylesheet\" href=\"./material.css\">\n</head>\n<body></body>\n</html>\n");
            Directory.SetCurrentDirectory(folder);

            Assert.Equal(0, Program.Run(new[] { "apply", "forest" }));

            var preset = Path.Combine(folder, "material-preset.css");
            Assert.True(File.Exists(preset), "The tool writes the token file.");
            var css = File.ReadAllText(preset);
            Assert.Contains("--md-accent: #006c4c;", css, StringComparison.Ordinal);
            Assert.Contains("--md-shape-xl: 18px;", css, StringComparison.Ordinal);

            var pagePath = Path.Combine(folder, "index.html");
            var page = File.ReadAllText(pagePath);
            var materialAt = page.IndexOf("material.css", StringComparison.Ordinal);
            var presetAt = page.IndexOf("material-preset.css", StringComparison.Ordinal);
            Assert.True(materialAt >= 0 && presetAt > materialAt, "The preset link comes after material.css.");
            Assert.Single(Regex.Matches(page, "material-preset\\.css"));

            var projectPath = Path.Combine(folder, "Demo.csproj");
            var project = File.ReadAllText(projectPath);
            Assert.Contains("<Content Include=\"material-preset.css\"", project, StringComparison.Ordinal);
            Assert.Contains("CopyToOutputDirectory=\"PreserveNewest\"", project, StringComparison.Ordinal);
            Assert.Contains("CopyToPublishDirectory=\"PreserveNewest\"", project, StringComparison.Ordinal);
            Assert.False(File.Exists(Path.Combine(folder, "material.json")), "A preset is not a copied control file.");

            // A second apply changes nothing. Another preset replaces the tokens and keeps one link.
            Assert.Equal(0, Program.Run(new[] { "apply", "forest" }));
            Assert.Single(Regex.Matches(File.ReadAllText(pagePath), "material-preset\\.css"));
            Assert.Single(Regex.Matches(File.ReadAllText(projectPath), "material-preset\\.css"));

            Assert.Equal(0, Program.Run(new[] { "apply", "ocean" }));
            var ocean = File.ReadAllText(preset);
            Assert.Contains("--md-accent: #0061a4;", ocean, StringComparison.Ordinal);
            Assert.Contains("--md-shape-xl: 40px;", ocean, StringComparison.Ordinal);
            Assert.Single(Regex.Matches(File.ReadAllText(pagePath), "material-preset\\.css"));
        }
        finally
        {
            Directory.SetCurrentDirectory(started);
            if (Directory.Exists(folder)) Directory.Delete(folder, true);
        }
    }

    [Fact]
    public void ApplyRefreshesExistingBrotliSidecars()
    {
        var folder = Path.Combine(Path.GetTempPath(), "material-tool-" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(folder);

        var started = Directory.GetCurrentDirectory();
        try
        {
            File.WriteAllText(Path.Combine(folder, "Demo.csproj"), "<Project Sdk=\"Microsoft.NET.Sdk\"></Project>");
            File.WriteAllText(
                Path.Combine(folder, "index.html"),
                "<!doctype html>\n<html>\n<head>\n  <link rel=\"stylesheet\" href=\"./material.css\">\n</head>\n<body></body>\n</html>\n");
            var pagePath = Path.Combine(folder, "index.html");
            var pageSidecar = pagePath + ".br";
            var presetPath = Path.Combine(folder, "material-preset.css");
            var presetSidecar = presetPath + ".br";
            File.WriteAllText(pageSidecar, "stale page");
            File.WriteAllText(presetSidecar, "stale preset");
            Directory.SetCurrentDirectory(folder);

            Assert.Equal(0, Program.Run(new[] { "apply", "forest" }));
            Assert.Equal(File.ReadAllText(pagePath), BrotliText(pageSidecar));
            Assert.Equal(File.ReadAllText(presetPath), BrotliText(presetSidecar));
            Assert.Contains("--md-accent: #006c4c;", BrotliText(presetSidecar), StringComparison.Ordinal);

            Assert.Equal(0, Program.Run(new[] { "apply", "ocean" }));
            Assert.Equal(File.ReadAllText(presetPath), BrotliText(presetSidecar));
            Assert.Contains("--md-accent: #0061a4;", BrotliText(presetSidecar), StringComparison.Ordinal);
            Assert.Equal(File.ReadAllText(pagePath), BrotliText(pageSidecar));
        }
        finally
        {
            Directory.SetCurrentDirectory(started);
            if (Directory.Exists(folder)) Directory.Delete(folder, true);
        }
    }

    [Fact]
    public void EveryPresetSetsTheAccentAndAllShapeTokens()
    {
        var folder = Path.Combine(Path.GetTempPath(), "material-tool-" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(folder);

        var started = Directory.GetCurrentDirectory();
        try
        {
            File.WriteAllText(Path.Combine(folder, "Demo.csproj"), "<Project Sdk=\"Microsoft.NET.Sdk\"></Project>");
            File.WriteAllText(Path.Combine(folder, "index.html"), "<!doctype html>\n<html>\n<head>\n  <link rel=\"stylesheet\" href=\"./material.css\">\n</head>\n</html>\n");
            Directory.SetCurrentDirectory(folder);

            foreach (var name in new[] { "default", "forest", "ocean", "sunset" })
            {
                Assert.Equal(0, Program.Run(new[] { "apply", name }));
                var css = File.ReadAllText(Path.Combine(folder, "material-preset.css"));
                Assert.Contains("--md-accent: #", css, StringComparison.Ordinal);
                foreach (var token in new[] { "xs", "sm", "md", "lg", "xl" })
                {
                    Assert.Contains("--md-shape-" + token + ": ", css, StringComparison.Ordinal);
                }
            }
        }
        finally
        {
            Directory.SetCurrentDirectory(started);
            if (Directory.Exists(folder)) Directory.Delete(folder, true);
        }
    }

    [Fact]
    public void ApplyDryRunWritesNothing()
    {
        var folder = Path.Combine(Path.GetTempPath(), "material-tool-" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(folder);

        var started = Directory.GetCurrentDirectory();
        try
        {
            var project = "<Project Sdk=\"Microsoft.NET.Sdk\"></Project>\n";
            var page = "<!doctype html>\n<html>\n<head>\n  <link rel=\"stylesheet\" href=\"./material.css\">\n</head>\n</html>\n";
            File.WriteAllText(Path.Combine(folder, "Demo.csproj"), project);
            File.WriteAllText(Path.Combine(folder, "index.html"), page);
            File.WriteAllText(Path.Combine(folder, "index.html.br"), "old compressed page");
            Directory.SetCurrentDirectory(folder);

            Assert.Equal(0, Program.Run(new[] { "apply", "forest", "--dry-run" }));

            Assert.False(File.Exists(Path.Combine(folder, "material-preset.css")));
            Assert.Equal(page, File.ReadAllText(Path.Combine(folder, "index.html")));
            Assert.Equal(project, File.ReadAllText(Path.Combine(folder, "Demo.csproj")));
            Assert.Equal("old compressed page", File.ReadAllText(Path.Combine(folder, "index.html.br")));
        }
        finally
        {
            Directory.SetCurrentDirectory(started);
            if (Directory.Exists(folder)) Directory.Delete(folder, true);
        }
    }

    [Fact]
    public void ApplyWithAnUnknownPresetIsAnError()
    {
        var folder = Path.Combine(Path.GetTempPath(), "material-tool-" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(folder);

        var started = Directory.GetCurrentDirectory();
        try
        {
            Directory.SetCurrentDirectory(folder);

            var error = new StringWriter();
            var previous = Console.Error;
            Console.SetError(error);
            try
            {
                Assert.Equal(1, Program.Run(new[] { "apply", "no-such-preset" }));
            }
            finally
            {
                Console.SetError(previous);
            }

            Assert.Contains("No preset named", error.ToString(), StringComparison.OrdinalIgnoreCase);
            Assert.False(File.Exists(Path.Combine(folder, "material-preset.css")));
        }
        finally
        {
            Directory.SetCurrentDirectory(started);
            if (Directory.Exists(folder)) Directory.Delete(folder, true);
        }
    }

    private static string BrotliText(string path)
    {
        using var input = File.OpenRead(path);
        using var brotli = new BrotliStream(input, CompressionMode.Decompress);
        using var reader = new StreamReader(brotli, Encoding.UTF8);
        return reader.ReadToEnd();
    }

    private static string Hash(string text) =>
        Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(text.Replace("\r\n", "\n")))).ToLowerInvariant();
}
