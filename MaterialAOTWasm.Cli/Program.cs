using System;
using System.Collections.Generic;
using System.IO;
using System.IO.Compression;
using System.Text;
using System.Text.RegularExpressions;

namespace MaterialTool;

/// <summary>
/// `material` copies the component sources into a project and keeps a record of
/// them, so the components are yours to read, change and keep.
/// </summary>
public static class Program
{
    private const string DefaultFolder = "Components/Material";

    private static int Main(string[] args) => Run(args);

    /// <summary>Runs one command, for the tool and for a test of the tool.</summary>
    public static int Run(string[] args)
    {
        if (args.Length == 0)
        {
            Help();
            return 1;
        }

        if (args[0] == "--version" || args[0] == "-v")
        {
            Console.WriteLine(Tool.Version);
            return 0;
        }

        var rest = new string[args.Length - 1];
        Array.Copy(args, 1, rest, 0, rest.Length);

        switch (args[0])
        {
            case "list":
                return List();
            case "add":
                return Add(rest);
            case "update":
                return Update(rest);
            case "apply":
                return Apply(rest);
            case "status":
                return Status();
            case "help":
            case "--help":
            case "-h":
                Help();
                return 0;
            default:
                Console.Error.WriteLine("No command named " + args[0] + ".");
                Help();
                return 1;
        }
    }

    private static void Help()
    {
        Console.WriteLine("material " + Tool.Version + " - the MaterialWasm components as source");
        Console.WriteLine();
        Console.WriteLine("  material list            the files the tool carries, with their controls");
        Console.WriteLine("  material add <name...>   copy controls into the project");
        Console.WriteLine("      --to <folder>        where they go (default " + DefaultFolder + ")");
        Console.WriteLine("      --razor              copy the .razor file, not the C# file");
        Console.WriteLine("      --dry-run            print what would change, write nothing");
        Console.WriteLine("  material update          replace the files you did not change");
        Console.WriteLine("      --dry-run            print what would change, write nothing");
        Console.WriteLine("  material apply <preset>  copy a token preset and link it after material.css");
        Console.WriteLine("      --list               list the token presets");
        Console.WriteLine("      --dry-run            print what would change, write nothing");
        Console.WriteLine("  material status          show each copied file: same, changed, old or missing");
        Console.WriteLine("  material --version       the version of the tool");
        Console.WriteLine();
        Console.WriteLine("The tool writes material.json, so a later update knows what you own.");
    }

    private static int List()
    {
        Console.WriteLine("material " + Tool.Version + " carries these files:");
        Console.WriteLine();

        foreach (var part in Catalog.Parts)
        {
            Console.WriteLine(part.File.PadRight(18) + string.Join(", ", part.Types));
        }

        Console.WriteLine();
        Console.WriteLine("Token presets (material apply <name>):");
        Console.WriteLine();
        foreach (var preset in Presets.All)
        {
            Console.WriteLine("  " + preset.Name.PadRight(10) + preset.Summary);
        }

        return 0;
    }

    private static int Add(string[] args)
    {
        var folder = DefaultFolder;
        var names = new List<string>();
        var razor = false;
        var dryRun = false;

        for (var i = 0; i < args.Length; i++)
        {
            if (args[i] == "--to" && i + 1 < args.Length)
            {
                folder = args[++i];
                continue;
            }

            if (args[i] == "--razor")
            {
                razor = true;
                continue;
            }

            if (args[i] == "--dry-run")
            {
                dryRun = true;
                continue;
            }

            if (args[i].StartsWith("--", StringComparison.Ordinal)) continue;
            names.Add(args[i]);
        }

        if (names.Count == 0)
        {
            Console.Error.WriteLine("Name one control, for example: material add button");
            return 1;
        }

        var chosen = new SortedSet<string>(StringComparer.OrdinalIgnoreCase);
        foreach (var name in names)
        {
            var part = Catalog.Find(name, razor);
            if (part is null)
            {
                Console.Error.WriteLine("No control named " + name + ". Run `material list`.");
                return 1;
            }

            Catalog.AddWithNeeds(part, chosen);
        }

        var root = ProjectRoot();
        var manifest = Manifest.Load(root);
        WarnIfStale(manifest);
        manifest.Folder = folder;

        var copiedRazor = false;

        foreach (var file in chosen)
        {
            var text = Catalog.Read(file);
            if (text is null) continue;

            if (file.EndsWith(".razor", StringComparison.OrdinalIgnoreCase)) copiedRazor = true;

            var path = Path.Combine(root, folder, file);
            var current = File.Exists(path) ? File.ReadAllText(path) : null;

            if (current is not null && Manifest.Normalize(current) == Manifest.Normalize(text))
            {
                manifest.Files[file] = Manifest.Hash(text);
                Console.WriteLine("unchanged " + Path.Combine(folder, file));
                continue;
            }

            // A copy the user changed stays, as it does for update. The record
            // keeps the hash of the copy the tool wrote, so the next add or
            // update still sees the change.
            if (current is not null
                && manifest.Files.TryGetValue(file, out var written)
                && Manifest.Hash(current) != written)
            {
                Console.WriteLine("kept " + Path.Combine(folder, file) + ": it has your changes");
                continue;
            }

            if (dryRun)
            {
                Console.WriteLine("would " + (current is null ? "copy " : "replace ") + Path.Combine(folder, file));
                continue;
            }

            Save(root, folder, file, text);
            manifest.Files[file] = Manifest.Hash(text);
            Console.WriteLine((current is null ? "copied " : "replaced ") + Path.Combine(folder, file));
        }

        if (dryRun)
        {
            Console.WriteLine("dry run: nothing was written");
            return 0;
        }

        manifest.Save(root);
        Console.WriteLine("wrote material.json");

        // A .razor file takes its @using lines from _Imports.razor, so the tool
        // writes the lines a control needs beside it and leaves the user's alone.
        if (copiedRazor)
        {
            var imports = Imports.TopUp(root, folder);
            Console.WriteLine(imports is null
                ? "_Imports.razor already has the lines the control needs"
                : "topped up " + Path.Combine(folder, "_Imports.razor"));
        }

        return 0;
    }

    private static int Update(string[] args)
    {
        var dryRun = false;
        foreach (var arg in args)
        {
            if (arg == "--dry-run") dryRun = true;
        }

        var root = ProjectRoot();
        var manifest = Manifest.Load(root);
        WarnIfStale(manifest);
        if (manifest.Files.Count == 0)
        {
            Console.Error.WriteLine("material.json lists no files. Add a control first.");
            return 1;
        }

        var replaced = 0;
        var kept = 0;
        var unchanged = 0;

        foreach (var file in new List<string>(manifest.Files.Keys))
        {
            var text = Catalog.Read(file);
            if (text is null)
            {
                manifest.Files.Remove(file);
                continue;
            }

            var path = Path.Combine(root, manifest.Folder, file);
            if (!File.Exists(path))
            {
                if (dryRun)
                {
                    Console.WriteLine("would copy " + Path.Combine(manifest.Folder, file));
                    replaced++;
                    continue;
                }

                Save(root, manifest.Folder, file, text);
                manifest.Files[file] = Manifest.Hash(text);
                replaced++;
                continue;
            }

            var current = File.ReadAllText(path);
            if (Manifest.Normalize(current) == Manifest.Normalize(text))
            {
                manifest.Files[file] = Manifest.Hash(text);
                unchanged++;
                continue;
            }

            // A file the user changed stays as it is, and the record keeps the
            // hash of the copy that was put there.
            if (Manifest.Hash(current) != manifest.Files[file])
            {
                Console.WriteLine("kept " + Path.Combine(manifest.Folder, file) + ": it has your changes");
                kept++;
                continue;
            }

            if (dryRun)
            {
                Console.WriteLine("would update " + Path.Combine(manifest.Folder, file));
                replaced++;
                continue;
            }

            Save(root, manifest.Folder, file, text);
            manifest.Files[file] = Manifest.Hash(text);
            Console.WriteLine("updated " + Path.Combine(manifest.Folder, file));
            replaced++;
        }

        if (dryRun)
        {
            Console.WriteLine("dry run: " + replaced + " would change, " + kept + " kept, " + unchanged + " unchanged");
            return 0;
        }

        manifest.Save(root);
        Console.WriteLine(replaced + " updated, " + kept + " kept, " + unchanged + " unchanged");
        return 0;
    }

    /// <summary>
    /// Writes a token preset as material-preset.css, links it after material.css
    /// in index.html, and makes the project copy it to the output. The page then
    /// changes its colors and shape scale in the browser, with no C# rebuild.
    /// </summary>
    private static int Apply(string[] args)
    {
        var dryRun = false;
        var list = false;
        var name = (string?)null;

        foreach (var arg in args)
        {
            if (arg == "--dry-run")
            {
                dryRun = true;
                continue;
            }

            if (arg == "--list" || arg == "-l")
            {
                list = true;
                continue;
            }

            if (arg.StartsWith("--", StringComparison.Ordinal)) continue;
            name ??= arg;
        }

        if (list)
        {
            ShowPresets(Console.Out);
            return 0;
        }

        if (name is null)
        {
            Console.Error.WriteLine("Name one preset, for example: material apply forest");
            ShowPresets(Console.Error);
            return 1;
        }

        var preset = Presets.Find(name);
        if (preset is null)
        {
            Console.Error.WriteLine("No preset named " + name + ".");
            ShowPresets(Console.Error);
            return 1;
        }

        var text = Presets.Read(preset.Name);
        if (text is null)
        {
            Console.Error.WriteLine("The tool is missing the preset file " + preset.Name + ".css.");
            return 1;
        }

        var root = ProjectRoot();
        var cssFile = Presets.OutputFileName;
        var cssPath = Path.Combine(root, cssFile);
        var current = File.Exists(cssPath) ? File.ReadAllText(cssPath) : null;

        if (current is not null && Manifest.Normalize(current) == Manifest.Normalize(text))
        {
            Console.WriteLine("unchanged " + cssFile);
        }
        else
        {
            if (dryRun)
            {
                Console.WriteLine("would " + (current is null ? "write " : "replace ") + cssFile + " with the " + preset.Name + " preset");
            }
            else
            {
                File.WriteAllText(cssPath, text, new UTF8Encoding(false));
                Console.WriteLine((current is null ? "wrote " : "replaced ") + cssFile + " with the " + preset.Name + " preset");
            }

            RefreshBrotliSidecar(cssPath, text, dryRun);
        }

        LinkPreset(root, cssFile, dryRun);
        AddPresetContent(root, cssFile, dryRun);

        if (dryRun)
        {
            Console.WriteLine("dry run: nothing was written");
            return 0;
        }

        Console.WriteLine("The page uses the " + preset.Name + " preset. Reload the page; no C# rebuild is needed.");
        return 0;
    }

    private static void ShowPresets(TextWriter writer)
    {
        writer.WriteLine("Token presets:");
        foreach (var preset in Presets.All)
        {
            writer.WriteLine("  " + preset.Name.PadRight(10) + preset.Summary);
        }
    }

    private static void LinkPreset(string root, string cssFile, bool dryRun)
    {
        var path = Path.Combine(root, "index.html");
        if (!File.Exists(path))
        {
            Console.WriteLine("index.html was not found. Link ./" + cssFile + " after material.css in the page.");
            return;
        }

        var text = File.ReadAllText(path);
        var newline = text.Contains("\r\n") ? "\r\n" : "\n";
        var lines = new List<string>(text.Replace("\r\n", "\n").Split('\n'));
        var link = "<link rel=\"stylesheet\" href=\"./" + cssFile + "\">";

        foreach (var line in lines)
        {
            if (Regex.IsMatch(line, "<link\\b[^>]*href\\s*=\\s*[\"'][^\"']*" + Regex.Escape(cssFile) + "[^\"']*[\"']", RegexOptions.IgnoreCase))
            {
                Console.WriteLine("index.html already links ./" + cssFile);
                return;
            }
        }

        var indent = "  ";
        var inserted = false;
        for (var i = 0; i < lines.Count; i++)
        {
            if (Regex.IsMatch(lines[i], "<link\\b[^>]*href\\s*=\\s*[\"'][^\"']*material\\.css[^\"']*[\"']", RegexOptions.IgnoreCase))
            {
                indent = Regex.Match(lines[i], "^[ \\t]*").Value;
                lines.Insert(i + 1, indent + link);
                inserted = true;
                break;
            }
        }

        if (!inserted)
        {
            for (var i = 0; i < lines.Count; i++)
            {
                if (lines[i].Contains("</head>", StringComparison.OrdinalIgnoreCase))
                {
                    indent = Regex.Match(lines[i], "^[ \\t]*").Value;
                    lines.Insert(i, indent + link);
                    inserted = true;
                    break;
                }
            }
        }

        if (!inserted)
        {
            Console.WriteLine("index.html has no </head>. Add " + link + " after material.css in the page.");
            return;
        }

        var updated = string.Join(newline, lines);
        if (dryRun)
        {
            Console.WriteLine("would link ./" + cssFile + " in index.html");
            RefreshBrotliSidecar(path, updated, dryRun);
            return;
        }

        File.WriteAllText(path, updated, new UTF8Encoding(false));
        Console.WriteLine("linked ./" + cssFile + " in index.html");
        RefreshBrotliSidecar(path, updated, dryRun);
    }

    /// <summary>
    /// A published page can sit beside a precompressed file. A static host sends
    /// that file when the browser accepts Brotli, so an edited page must replace
    /// the old sidecar too, or the browser keeps loading the old HTML or CSS.
    /// </summary>
    private static void RefreshBrotliSidecar(string path, string text, bool dryRun)
    {
        var sidecar = path + ".br";
        if (!File.Exists(sidecar)) return;

        var name = Path.GetFileName(sidecar);
        if (dryRun)
        {
            Console.WriteLine("would update " + name);
            return;
        }

        var bytes = new UTF8Encoding(false).GetBytes(text);
        using (var input = new MemoryStream(bytes))
        using (var output = File.Create(sidecar))
        using (var brotli = new BrotliStream(output, CompressionLevel.SmallestSize, leaveOpen: false))
        {
            input.CopyTo(brotli);
        }

        if (new FileInfo(sidecar).Length >= bytes.Length)
        {
            File.Delete(sidecar);
            Console.WriteLine("removed " + name + ": the new text does not get smaller");
        }
        else
        {
            Console.WriteLine("updated " + name);
        }
    }

    private static void AddPresetContent(string root, string cssFile, bool dryRun)
    {
        var projects = Directory.GetFiles(root, "*.csproj");
        if (projects.Length == 0)
        {
            Console.WriteLine("No .csproj was found. Add " + cssFile + " as Content with CopyToPublishDirectory=\"PreserveNewest\".");
            return;
        }

        if (projects.Length > 1)
        {
            Console.WriteLine("More than one .csproj was found. Add " + cssFile + " as Content to the project that builds the page.");
            return;
        }

        var project = projects[0];
        var name = Path.GetFileName(project);
        var text = File.ReadAllText(project);
        if (Regex.IsMatch(text, "<Content\\b[^>]*Include\\s*=\\s*[\"'][^\"']*" + Regex.Escape(cssFile), RegexOptions.IgnoreCase))
        {
            Console.WriteLine(name + " already copies " + cssFile);
            return;
        }

        var end = text.LastIndexOf("</Project>", StringComparison.OrdinalIgnoreCase);
        if (end < 0)
        {
            Console.WriteLine(name + " has no </Project>. Add " + cssFile + " as Content to it.");
            return;
        }

        if (dryRun)
        {
            Console.WriteLine("would add " + cssFile + " to " + name);
            return;
        }

        var newline = text.Contains("\r\n") ? "\r\n" : "\n";
        var before = text.Substring(0, end);
        var prefix = before.Length == 0 || before.EndsWith("\n", StringComparison.Ordinal) ? string.Empty : newline;
        var item =
            "  <ItemGroup>" + newline +
            "    <Content Include=\"" + cssFile + "\" CopyToOutputDirectory=\"PreserveNewest\" CopyToPublishDirectory=\"PreserveNewest\" />" + newline +
            "  </ItemGroup>" + newline;
        File.WriteAllText(project, before + prefix + item + text.Substring(end), new UTF8Encoding(false));
        Console.WriteLine("added " + cssFile + " to " + name);
    }

    /// <summary>Shows each copied file as it stands, and writes nothing.</summary>
    private static int Status()
    {
        var root = ProjectRoot();
        var manifest = Manifest.Load(root);
        WarnIfStale(manifest);

        if (manifest.Files.Count == 0)
        {
            Console.Error.WriteLine("material.json lists no files. Add a control first.");
            return 1;
        }

        var same = 0;
        var changed = 0;
        var old = 0;
        var missing = 0;

        foreach (var file in new List<string>(manifest.Files.Keys))
        {
            var shown = Path.Combine(manifest.Folder, file);
            var path = Path.Combine(root, manifest.Folder, file);

            if (!File.Exists(path))
            {
                Console.WriteLine("missing  " + shown);
                missing++;
                continue;
            }

            var current = File.ReadAllText(path);
            var text = Catalog.Read(file);

            if (text is not null && Manifest.Normalize(current) == Manifest.Normalize(text))
            {
                Console.WriteLine("same     " + shown);
                same++;
                continue;
            }

            if (manifest.Files.TryGetValue(file, out var written) && Manifest.Hash(current) == written)
            {
                Console.WriteLine("old      " + shown + ": the tool has a newer copy");
                old++;
                continue;
            }

            Console.WriteLine("changed  " + shown + ": it has your changes");
            changed++;
        }

        Console.WriteLine(same + " same, " + changed + " changed, " + old + " old, " + missing + " missing");
        return 0;
    }

    /// <summary>
    /// A record from another tool means the sources may be old, for example when
    /// a stale binary copies them. Say so before the tool writes anything.
    /// </summary>
    private static void WarnIfStale(Manifest manifest)
    {
        var recorded = manifest.RecordedVersion;
        if (recorded is null || recorded == Tool.Version) return;

        Console.Error.WriteLine("warning: material.json was written by material " + recorded
            + ", and this tool is " + Tool.Version + ". The sources it carries may be old.");
    }

    private static void Save(string root, string folder, string file, string text)
    {
        var path = Path.Combine(root, folder, file);
        var parent = Path.GetDirectoryName(path);
        if (!string.IsNullOrEmpty(parent)) Directory.CreateDirectory(parent);

        File.WriteAllText(path, text, new UTF8Encoding(false));
    }

    /// <summary>The folder of the project, found above the current folder.</summary>
    private static string ProjectRoot()
    {
        var directory = new DirectoryInfo(Directory.GetCurrentDirectory());
        while (directory is not null)
        {
            if (Directory.GetFiles(directory.FullName, "*.csproj").Length > 0) return directory.FullName;
            directory = directory.Parent;
        }

        return Directory.GetCurrentDirectory();
    }
}

/// <summary>The version of the tool, which is the version of the sources it carries.</summary>
internal static class Tool
{
    public static string Version
    {
        get
        {
            var version = typeof(Tool).Assembly.GetName().Version;
            return version is null ? "0.0.0" : version.Major + "." + version.Minor + "." + version.Build;
        }
    }
}
