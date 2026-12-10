using System;
using System.Collections.Generic;
using System.Linq;
using System.Net.Http;
using System.Runtime.InteropServices.JavaScript;
using System.Threading.Tasks;

/// <summary>
/// A small check of what the open .NET WebAssembly stack gives us:
/// environment variables, LINQ and HttpClient, with no closed toolchain.
/// </summary>
public static partial class Program
{
    private static readonly HttpClient Http = new();

    public static async Task Main()
    {
        Log("runtime", "started");

        // 1. Environment variables, supplied by the page.
        Log("env", $"APP_NAME={Env.Get("APP_NAME") ?? "(none)"}");
        Log("env", $"BUILD={Env.Get("BUILD") ?? "(none)"}");
        Log("env", $"MISSING={Env.Get("MISSING") ?? "(none)"}");

        // 2. LINQ over a small table.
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

        var newest = rows.OrderByDescending(row => row.Since).First();
        Log("linq", $"newest: {newest.Name} since {newest.Since}");

        var average = rows.Average(row => row.Since);
        Log("linq", $"average since: {average:0.00}");

        // 3. HttpClient, which the runtime maps onto the browser fetch API.
        try
        {
            using var response = await Http.GetAsync("https://api.github.com/repos/Pearlve/materialwasm");
            var body = await response.Content.ReadAsStringAsync();
            Log("http", $"{(int)response.StatusCode} {response.ReasonPhrase}, {body.Length} chars");
        }
        catch (Exception error)
        {
            Log("http", "failed: " + error.GetType().Name + " " + error.Message);
        }

        Log("done", "all checks finished");
    }

    private static void Log(string kind, string text)
    {
        Console.WriteLine($"[{kind}] {text}");
        Append("#log", $"[{kind}] {text}");
    }

    [JSImport("dom.append", "main.js")]
    internal static partial void Append(string selector, string text);
}

internal sealed record Row(string Name, string Layer, double Since);

/// <summary>Reads the name and value pairs the page puts on the global object.</summary>
internal static partial class Env
{
    private static readonly Dictionary<string, string> Values = new();

    public static string? Get(string name)
    {
        if (Values.Count == 0) Load();
        return Values.TryGetValue(name, out var value) ? value : null;
    }

    private static void Load()
    {
        var text = ReadAll();
        if (string.IsNullOrEmpty(text)) return;

        foreach (var line in text.Split('\n', StringSplitOptions.RemoveEmptyEntries))
        {
            var index = line.IndexOf('=');
            if (index <= 0) continue;
            Values[line[..index]] = line[(index + 1)..];
        }
    }

    [JSImport("env.read", "main.js")]
    private static partial string ReadAll();
}
