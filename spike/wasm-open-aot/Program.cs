using System;
using System.Linq;
using System.Net.Http;

/// <summary>
/// The same three checks as the Mono spike, compiled ahead of time with NativeAOT-LLVM.
/// The page sets Module.ENV and reads the lines from Module.print.
/// </summary>
public static class Program
{
    private static readonly HttpClient Http = new();

    public static void Main()
    {
        Log("runtime", "started");

        Log("env", "APP_NAME=" + Show("APP_NAME"));
        Log("env", "BUILD=" + Show("BUILD"));
        Log("env", "MISSING=" + Show("MISSING"));
        Log("env", "PATH=" + Show("PATH"));
        try
        {
            Log("env", "count=" + Environment.GetEnvironmentVariables().Count);
        }
        catch (Exception error)
        {
            Log("env", "count failed: " + error.GetType().Name);
        }

        var rows = new[]
        {
            new Row("Button", "Actions", 0.1),
            new Row("Table", "Data", 0.4),
            new Row("Dialog", "Overlay", 0.2),
            new Row("Tabs", "Navigation", 0.3),
            new Row("Tooltip", "Overlay", 0.5),
        };

        var byLayer = rows
            .GroupBy(row => row.Layer)
            .Select(group => $"{group.Key} ({group.Count()})")
            .OrderBy(text => text);

        Log("linq", string.Join(", ", byLayer));
        Log("linq", "newest: " + rows.OrderByDescending(row => row.Since).First().Name);
        Log("linq", $"average since: {rows.Average(row => row.Since):0.00}");

        try
        {
            var request = Http.GetAsync("https://api.github.com/repos/Pearlve/materialwasm");
            if (!request.Wait(8000))
            {
                Log("http", "no answer after 8 s (status " + request.Status + ")");
            }
            else if (request.IsCompletedSuccessfully)
            {
                using var response = request.Result;
                var body = response.Content.ReadAsStringAsync().GetAwaiter().GetResult();
                Log("http", $"{(int)response.StatusCode} {response.ReasonPhrase}, {body.Length} chars");
            }
            else
            {
                Log("http", "failed: " + request.Exception?.GetType().Name + " " + request.Exception?.Message);
            }
        }
        catch (Exception error)
        {
            Log("http", "failed: " + error.GetType().Name + " " + error.Message);
        }

        Log("done", "all checks finished");
    }

    private static string Show(string name) =>
        Environment.GetEnvironmentVariable(name) ?? "(none)";

    private static void Log(string kind, string text) => Console.WriteLine($"[{kind}] {text}");
}

internal sealed record Row(string Name, string Layer, double Since);
