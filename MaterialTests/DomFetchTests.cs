using System;
using System.ComponentModel;
using System.Diagnostics;
using System.IO;

namespace MaterialTests;

/// <summary>
/// The streamed fetch of <c>dom.js</c>: headers, body chunks, cancellation and
/// failure. Only the page can prove these, so this test runs the real library
/// with node and the script in <c>MaterialTests/Data/dom-fetch.mjs</c>.
/// </summary>
public sealed class DomFetchTests
{
    [Fact]
    public void ThePageStreamsHeadersBodyCancelAndFailure()
    {
        var root = Repository();
        var script = Path.Combine(root, "MaterialTests", "Data", "dom-fetch.mjs");
        var library = Path.Combine(root, "MaterialAOTWasm", "Dom", "dom.js");

        var start = new ProcessStartInfo("node")
        {
            WorkingDirectory = root,
            RedirectStandardOutput = true,
            RedirectStandardError = true,
            UseShellExecute = false,
        };

        start.ArgumentList.Add(script);
        start.ArgumentList.Add(library);

        Process process;
        try
        {
            process = Process.Start(start)!;
        }
        catch (Win32Exception error)
        {
            Assert.Fail("The dom.js fetch test needs node on PATH: " + error.Message);
            return;
        }

        using (process)
        {
            var output = process.StandardOutput.ReadToEnd() + process.StandardError.ReadToEnd();
            process.WaitForExit(60_000);

            Assert.True(process.ExitCode == 0, "node said:" + Environment.NewLine + output);
        }
    }

    /// <summary>The folder of the repository, found above the test binary.</summary>
    private static string Repository()
    {
        var directory = new DirectoryInfo(AppContext.BaseDirectory);
        while (directory is not null)
        {
            if (File.Exists(Path.Combine(directory.FullName, "MaterialAOTWasm", "Dom", "dom.js")))
                return directory.FullName;
            directory = directory.Parent;
        }

        throw new InvalidOperationException("The repository folder is above the test binary.");
    }
}
