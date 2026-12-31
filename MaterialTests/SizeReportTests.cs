using System;
using System.ComponentModel;
using System.Diagnostics;
using System.IO;

namespace MaterialTests;

/// <summary>
/// The exact size checks and the SIZE.md block parser. The tests run with node
/// and the script in <c>scripts/size-report.test.mjs</c>.
/// </summary>
public sealed class SizeReportTests
{
    [Fact]
    public void TheSizeReportChecksExactSizesAndParsesTheSizeBlock()
    {
        var root = Repository();
        var script = Path.Combine(root, "scripts", "size-report.test.mjs");

        var start = new ProcessStartInfo("node")
        {
            WorkingDirectory = root,
            RedirectStandardOutput = true,
            RedirectStandardError = true,
            UseShellExecute = false,
        };

        start.ArgumentList.Add("--test");
        start.ArgumentList.Add(script);

        Process process;
        try
        {
            process = Process.Start(start)!;
        }
        catch (Win32Exception error)
        {
            Assert.Fail("The size report test needs node on PATH: " + error.Message);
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
            if (File.Exists(Path.Combine(directory.FullName, "scripts", "size-report.mjs")))
                return directory.FullName;
            directory = directory.Parent;
        }

        throw new InvalidOperationException("The repository folder is above the test binary.");
    }
}
