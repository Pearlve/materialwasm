using System;
using System.Collections.Generic;
using System.IO;
using System.Text.RegularExpressions;

namespace MaterialTests;

/// <summary>
/// The C# side calls the page through <c>dom.js</c>. The test reads the back end
/// and the library and fails when a call has no function, or when the two count
/// the arguments differently, so a drift shows in CI and not only in the
/// browser.
/// </summary>
public sealed class DomContractTests
{
    private const string AotSource = "MaterialAOTWasm/Dom/DomBackendAot.cs";
    private const string AotLibrary = "MaterialAOTWasm/Dom/dom.js";

    // The form of a call in each file: group 1 is the name, group 2 the arguments.
    private const string AotImport =
        "\\[DllImport\\(Library, EntryPoint = \"([^\"]+)\"\\)\\]\\s*private static extern [^(]*\\(([^)]*)\\);";

    private const string LibraryExport = "^\\s*(dom_\\w+): function \\(([^)]*)\\)";

    [Fact]
    public void EveryAheadOfTimeCallHasOneFunctionInTheLibrary()
    {
        var calls = Calls(Source(AotSource), AotImport);
        var functions = Calls(Source(AotLibrary), LibraryExport);

        Assert.NotEmpty(calls);
        AssertSame("DomBackendAot.cs", calls, "dom.js", functions);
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
            if (File.Exists(Path.Combine(directory.FullName, AotSource))) return directory.FullName;
            directory = directory.Parent;
        }

        throw new InvalidOperationException($"The repository root is not above {AppContext.BaseDirectory}.");
    }
}
