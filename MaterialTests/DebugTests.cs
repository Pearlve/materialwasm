using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Text.Json;
using System.Text.RegularExpressions;

namespace MaterialTests;

/// <summary>
/// Release keeps the AOT one-wasm path. Debug defaults to the standard Mono
/// browser-wasm runtime for C# debugging. The tests evaluate the MSBuild targets
/// and read the template launch files.
/// </summary>
public sealed class DebugTests
{
    [Fact]
    public void ADebugBuildDefaultsToMonoAndAReleaseBuildKeepsAotStripped()
    {
        var debug = Evaluate("Debug");
        Assert.Equal("Mono", debug["MaterialAOTWasmRuntime"]);
        Assert.Equal("portable", debug["DebugType"]);
        Assert.Equal("true", debug["DebugSymbols"]);
        Assert.Equal("", debug["NativeDebugSymbols"]);
        Assert.Equal("", debug["StackTraceSupport"]);

        var release = Evaluate("Release");
        Assert.Equal("Aot", release["MaterialAOTWasmRuntime"]);
        Assert.Equal("", release["MaterialAOTWasmDebug"]);
        Assert.Equal("false", release["NativeDebugSymbols"]);
        Assert.Equal("false", release["StackTraceSupport"]);
    }

    [Fact]
    public void AnAotDebugBuildCanStillOptIntoNativeDebugInfo()
    {
        var debug = Evaluate("Debug", "-p:MaterialAOTWasmRuntime=Aot");
        Assert.Equal("Aot", debug["MaterialAOTWasmRuntime"]);
        Assert.Equal("true", debug["MaterialAOTWasmDebug"]);
        Assert.Equal("portable", debug["DebugType"]);
        Assert.Equal("true", debug["DebugSymbols"]);
        Assert.Equal("true", debug["NativeDebugSymbols"]);
        Assert.Equal("true", debug["StackTraceSupport"]);

        var debugOff = Evaluate("Debug", "-p:MaterialAOTWasmRuntime=Aot", "-p:MaterialAOTWasmDebug=false");
        Assert.Equal("false", debugOff["MaterialAOTWasmDebug"]);
        Assert.Equal("false", debugOff["NativeDebugSymbols"]);
        Assert.Equal("false", debugOff["StackTraceSupport"]);
    }

    [Fact]
    public void TheLineTableOnlySwitchForcesThePortablePdbWithoutStackTraceNames()
    {
        var info = Evaluate("Release", "-p:MaterialAOTWasmRuntime=Aot", "-p:MaterialAOTWasmDebugInfo=true");
        Assert.Equal("portable", info["DebugType"]);
        Assert.Equal("true", info["DebugSymbols"]);
        Assert.NotEqual("false", info["NativeDebugSymbols"]);
        Assert.Equal("false", info["StackTraceSupport"]);
    }

    [Fact]
    public void TheTemplateEditorConfigsLaunchMonoDebugging()
    {
        var root = Root();
        var templates = Path.Combine(root, "MaterialAOTWasm.Templates", "templates");

        foreach (var name in new[] { "mataot", "mataotrazor", "matcontrols" })
        {
            var folder = Path.Combine(templates, name, ".vscode");
            var launch = JsonDocument.Parse(File.ReadAllText(Path.Combine(folder, "launch.json"))).RootElement;
            var configurations = launch.GetProperty("configurations").EnumerateArray().ToArray();

            Assert.Contains(configurations, config =>
                config.GetProperty("type").GetString() == "chrome" &&
                config.GetProperty("url").GetString()!.StartsWith("http://localhost:", StringComparison.Ordinal) &&
                config.GetProperty("preLaunchTask").GetString() == "run");
            Assert.Contains(configurations, config =>
                config.GetProperty("type").GetString() == "msedge" &&
                config.GetProperty("url").GetString()!.StartsWith("http://localhost:", StringComparison.Ordinal) &&
                config.GetProperty("preLaunchTask").GetString() == "run");

            var tasks = JsonDocument.Parse(File.ReadAllText(Path.Combine(folder, "tasks.json"))).RootElement;
            var task = tasks.GetProperty("tasks").EnumerateArray().Single(item =>
                item.GetProperty("label").GetString() == "run");
            Assert.Equal("process", task.GetProperty("type").GetString());
            Assert.True(task.GetProperty("isBackground").GetBoolean());

            var args = task.GetProperty("args").EnumerateArray().Select(arg => arg.GetString()).ToArray();
            Assert.Contains("run", args);
            Assert.Contains("Debug", args);

            var ends = task.GetProperty("problemMatcher").GetProperty("background").GetProperty("endsPattern").GetString()!;
            Assert.Contains("App url:", ends, StringComparison.Ordinal);

            var extensions = JsonDocument.Parse(File.ReadAllText(Path.Combine(folder, "extensions.json"))).RootElement;
            Assert.Contains(extensions.GetProperty("recommendations").EnumerateArray(), item =>
                item.GetString() == "ms-dotnettools.csharp");

            var settings = JsonDocument.Parse(File.ReadAllText(Path.Combine(templates, name, "Properties", "launchSettings.json")).Replace("\uFEFF", "")).RootElement;
            Assert.True(settings.TryGetProperty("profiles", out var profiles));
            Assert.True(profiles.TryGetProperty("http", out var profile));
            Assert.StartsWith("http://localhost:", profile.GetProperty("applicationUrl").GetString(), StringComparison.Ordinal);
        }
    }

    /// <summary>Runs the debug targets of a scratch project and returns the properties they set.</summary>
    private static Dictionary<string, string> Evaluate(string configuration, params string[] extra)
    {
        var root = Path.Combine(Path.GetTempPath(), "material-debug-" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(root);

        try
        {
            var targets = Path.Combine(Root(), "MaterialAOTWasm", "buildTransitive", "MaterialAOTWasm.targets");
            File.WriteAllText(Path.Combine(root, "Demo.csproj"), $"""
                <Project>
                  <Import Project="{targets}" />
                  <Target Name="PrintDebugProperties">
                    <Message Importance="high" Text="DEBUG|MaterialAOTWasmRuntime=$(MaterialAOTWasmRuntime)|MaterialAOTWasmDebug=$(MaterialAOTWasmDebug)|DebugType=$(DebugType)|DebugSymbols=$(DebugSymbols)|NativeDebugSymbols=$(NativeDebugSymbols)|StackTraceSupport=$(StackTraceSupport)" />
                  </Target>
                </Project>
                """);

            var info = new ProcessStartInfo("dotnet")
            {
                WorkingDirectory = root,
                RedirectStandardOutput = true,
                RedirectStandardError = true,
                UseShellExecute = false,
            };
            info.ArgumentList.Add("msbuild");
            info.ArgumentList.Add("Demo.csproj");
            info.ArgumentList.Add("-nologo");
            info.ArgumentList.Add("-nodeReuse:false");
            info.ArgumentList.Add("-p:RuntimeIdentifier=browser-wasm");
            info.ArgumentList.Add("-p:Configuration=" + configuration);
            info.ArgumentList.Add("-t:MaterialAOTWasmDebugSymbols;MaterialAOTWasmNoDebugInfo;PrintDebugProperties");
            foreach (var arg in extra) info.ArgumentList.Add(arg);

            using var process = Process.Start(info)!;
            var output = process.StandardOutput.ReadToEnd() + process.StandardError.ReadToEnd();
            process.WaitForExit(120_000);

            Assert.True(process.ExitCode == 0, "MSBuild failed:\n" + output);

            var line = output.Split('\n')
                .Select(text => text.Trim())
                .SingleOrDefault(text => text.StartsWith("DEBUG|", StringComparison.Ordinal));
            Assert.True(line is not null, "The debug target printed no properties:\n" + output);

            return line!.Split('|')
                .Skip(1)
                .Select(pair => pair.Split('=', 2))
                .ToDictionary(parts => parts[0], parts => parts[1]);
        }
        finally
        {
            try { Directory.Delete(root, true); } catch (IOException) { }
        }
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
