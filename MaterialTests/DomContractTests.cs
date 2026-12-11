using System;
using System.Collections.Generic;
using System.IO;
using System.Text.RegularExpressions;

namespace MaterialTests;

/// <summary>
/// Every DOM call exists twice: once for the NetWasm build and once for the
/// ahead-of-time build. The test reads both back ends and their JavaScript and
/// fails when a call in one of them is missing from the other, so a drift shows
/// in CI and not only in one browser build.
/// </summary>
public sealed class DomContractTests
{
    private const string NetWasmSource = "MaterialWasm/Dom/DomNetWasm.cs";
    private const string NetWasmModule = "MaterialWasm/wwwroot/material.dom.mjs";
    private const string AotSource = "MaterialAOTWasm/Dom/DomBackendAot.cs";
    private const string AotLibrary = "MaterialAOTWasm/Dom/dom.js";

    // The form of a call in each file: group 1 is the name, group 2 the arguments.
    private const string NetWasmImport =
        "\\[JSC\\.JSImport\\(\"([^\"]+)\", Module\\)\\]\\s*private static extern [^(]*\\(([^)]*)\\);";

    private const string ModuleExport = "^export function (\\w+)\\(([^)]*)\\)";

    private const string AotImport =
        "\\[DllImport\\(Library, EntryPoint = \"([^\"]+)\"\\)\\]\\s*private static extern [^(]*\\(([^)]*)\\);";

    private const string LibraryExport = "^\\s*(dom_\\w+): function \\(([^)]*)\\)";

    /// <summary>
    /// The ahead-of-time calls that have no NetWasm call: the bridge itself, the
    /// string buffer, the handle release and the listener table.
    /// </summary>
    private static readonly string[] AotOnlyCalls =
    {
        "dom_error",
        "dom_init",
        "dom_log",
        "dom_needed",
        "dom_off",
        "dom_release",
        "dom_set_start",
    };

    [Fact]
    public void EveryNetWasmCallHasOneFunctionInTheModule()
    {
        var calls = Calls(Source(NetWasmSource), NetWasmImport);
        var functions = Calls(Source(NetWasmModule), ModuleExport);

        Assert.NotEmpty(calls);
        AssertSame("DomNetWasm.cs", calls, "material.dom.mjs", functions);
    }

    [Fact]
    public void EveryAheadOfTimeCallHasOneFunctionInTheLibrary()
    {
        var calls = Calls(Source(AotSource), AotImport);
        var functions = Calls(Source(AotLibrary), LibraryExport);

        Assert.NotEmpty(calls);
        AssertSame("DomBackendAot.cs", calls, "dom.js", functions);
    }

    [Fact]
    public void TheTwoBackEndsCarryTheSameCalls()
    {
        var netWasm = Calls(Source(NetWasmSource), NetWasmImport);
        var aheadOfTime = Calls(Source(AotSource), AotImport);

        foreach (var name in netWasm.Keys)
        {
            var entry = "dom_" + name;
            if (!aheadOfTime.ContainsKey(entry))
                Assert.Fail($"The NetWasm back end calls {name}, but DomBackendAot.cs has no {entry}.");
        }

        foreach (var entry in aheadOfTime.Keys)
        {
            if (Array.IndexOf(AotOnlyCalls, entry) >= 0) continue;

            var name = entry.Substring("dom_".Length);
            if (!netWasm.ContainsKey(name))
                Assert.Fail($"The ahead-of-time back end calls {entry}, but DomNetWasm.cs has no {name}.");
        }
    }

    /// <summary>
    /// Reports the first call that one side lacks, or the first call whose
    /// arguments the two sides count differently.
    /// </summary>
    private static void AssertSame(
        string callerFile,
        Dictionary<string, int> caller,
        string otherFile,
        Dictionary<string, int> other)
    {
        foreach (var pair in caller)
        {
            if (!other.TryGetValue(pair.Key, out var count))
                Assert.Fail($"{callerFile} calls {pair.Key}, but {otherFile} has no such function.");

            if (count != pair.Value)
                Assert.Fail($"{callerFile} passes {pair.Value} arguments to {pair.Key}, but {otherFile} takes {count}.");
        }

        foreach (var pair in other)
        {
            if (!caller.ContainsKey(pair.Key))
                Assert.Fail($"{otherFile} offers {pair.Key}, but {callerFile} has no such call.");
        }
    }

    /// <summary>Reads the calls of one file, with the number of arguments each takes.</summary>
    private static Dictionary<string, int> Calls(string text, string pattern)
    {
        var calls = new Dictionary<string, int>(StringComparer.Ordinal);

        foreach (Match match in Regex.Matches(text, pattern, RegexOptions.Multiline))
        {
            var name = match.Groups[1].Value;
            if (!calls.ContainsKey(name)) calls[name] = Count(match.Groups[2].Value);
        }

        return calls;
    }

    /// <summary>
    /// Counts the arguments in one list. It walks the angle brackets, so
    /// <c>delegate* unmanaged&lt;int, byte*, void&gt;</c> counts as one argument.
    /// </summary>
    private static int Count(string list)
    {
        if (list.Trim().Length == 0) return 0;

        var depth = 0;
        var count = 1;
        foreach (var c in list)
        {
            if (c == '<') depth++;
            else if (c == '>') depth--;
            else if (c == ',' && depth == 0) count++;
        }

        return count;
    }

    private static string Source(string relative) => File.ReadAllText(Path.Combine(Repository(), relative));

    /// <summary>Finds the repository root above the test output folder.</summary>
    private static string Repository()
    {
        var directory = new DirectoryInfo(AppContext.BaseDirectory);
        while (directory is not null)
        {
            if (File.Exists(Path.Combine(directory.FullName, NetWasmSource))) return directory.FullName;
            directory = directory.Parent;
        }

        throw new InvalidOperationException($"The repository root is not above {AppContext.BaseDirectory}.");
    }
}
