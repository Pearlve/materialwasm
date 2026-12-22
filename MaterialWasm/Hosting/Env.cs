using System;
using System.Collections.Generic;
using System.IO;
using System.Net.Http;
using System.Text;
using System.Threading.Tasks;
using Microsoft.Extensions.Configuration;

namespace MaterialWasm;

/// <summary>
/// An app-side helper for one deployment. The app reads <c>appsettings.json</c>,
/// then the file of the mode, through <see cref="HttpClient"/> and the .NET JSON
/// configuration provider. <see cref="Mode"/> is <c>development</c> on a local
/// host and <c>production</c> everywhere else. The controls package does not
/// include this helper.
/// </summary>
public static class Env
{
    public const string Development = "development";

    public const string Production = "production";

    private static readonly object Gate = new();
    private static IConfiguration? _configuration;
    private static string? _mode;
    private static Action? _ready;
    private static bool _loading;
    private static bool _loaded;
    private static HttpClient? _http;

    private static HttpClient Http => _http ??= BrowserHttpHandler.CreateClient();

    /// <summary>The mode of this page: <c>development</c> or <c>production</c>.</summary>
    public static string Mode => _mode ??= ModeFromPage();

    public static bool IsDevelopment => string.Equals(Mode, Development, StringComparison.OrdinalIgnoreCase);

    public static bool IsProduction => string.Equals(Mode, Production, StringComparison.OrdinalIgnoreCase);

    /// <summary>True when the mode has this name, such as <c>staging</c>.</summary>
    public static bool Is(string mode) => string.Equals(Mode, mode, StringComparison.OrdinalIgnoreCase);

    /// <summary>True when the settings set the key and it is not empty.</summary>
    public static bool Has(string key) => Get(key) is not null;

    /// <summary>The value, or null when the settings do not set it.</summary>
    public static string? Get(string key)
    {
        var value = _configuration?[key];

        if (value is null && (IsKey(key, "MODE") || IsKey(key, "ENV"))) value = Mode;
        return string.IsNullOrWhiteSpace(value) ? null : value;
    }

    public static string Get(string key, string fallback) => Get(key) ?? fallback;

    public static bool GetBool(string key, bool fallback = false)
    {
        var value = Get(key);
        if (value is null) return fallback;

        return value.ToLowerInvariant() switch
        {
            "true" or "1" or "yes" or "on" => true,
            "false" or "0" or "no" or "off" => false,
            _ => fallback,
        };
    }

    public static int GetInt(string key, int fallback = 0) =>
        Get(key) is { } value && int.TryParse(value, out var number) ? number : fallback;

    /// <summary>The value, and a throw with the name when the settings do not set it.</summary>
    public static string Require(string key) =>
        Get(key) ?? throw new InvalidOperationException(
            "The settings do not set " + key + ". Add it to appsettings.json.");

    /// <summary>One of two values, by the mode: the development one or the production one.</summary>
    public static T Choose<T>(T development, T production) => IsProduction ? production : development;

    /// <summary>
    /// Reads <c>appsettings.json</c> and the file of the mode, and then calls
    /// <paramref name="ready"/>. The app calls this before it renders, so every
    /// value is there at the first render.
    /// </summary>
    public static void Load(Action? ready = null)
    {
        Action? run = null;
        var start = false;
        lock (Gate)
        {
            if (ready is not null) _ready += ready;
            if (_loaded)
            {
                run = _ready;
                _ready = null;
            }
            else if (!_loading)
            {
                _loading = true;
                start = true;
            }
        }

        if (run is not null) run();
        else if (start) LoadAsync();
    }

    private static async void LoadAsync()
    {
        var streams = new List<MemoryStream>();
        var builder = new ConfigurationBuilder();
        string? mode = null;

        try
        {
            mode = ModeFromPage();
            await AddJsonAsync(builder, streams, "appsettings.json");
            await AddJsonAsync(builder, streams, "appsettings." + Capitalize(mode) + ".json");
            _configuration = builder.Build();
        }
        catch (Exception)
        {
            _configuration = new ConfigurationBuilder().Build();
        }
        finally
        {
            foreach (var stream in streams) stream.Dispose();
        }

        Action? run;
        lock (Gate)
        {
            _mode = mode ?? ModeFromPage();
            _loaded = true;
            _loading = false;
            run = _ready;
            _ready = null;
        }

        run?.Invoke();
    }

    private static async Task AddJsonAsync(ConfigurationBuilder builder, List<MemoryStream> streams, string path)
    {
        try
        {
            using var response = await Http.GetAsync(path);
            if (!response.IsSuccessStatusCode) return;

            var text = await response.Content.ReadAsStringAsync();
            if (text.Length == 0) return;

            var stream = new MemoryStream(Encoding.UTF8.GetBytes(text));
            streams.Add(stream);
            builder.AddJsonStream(stream);
        }
        catch (HttpRequestException)
        {
            // A missing file is normal: the base file already carries the values.
        }
    }

    private static string ModeFromPage()
    {
        if (!Uri.TryCreate(Dom.BaseUrl(), UriKind.Absolute, out var page)) return Development;

        var host = page.Host;
        if (host.Length == 0 || host == "localhost" || host == "127.0.0.1" || host == "::1" || host == "[::1]")
        {
            return Development;
        }

        return Production;
    }

    private static string Capitalize(string value) =>
        value.Length == 0 ? value : char.ToUpperInvariant(value[0]) + value.Substring(1);

    private static bool IsKey(string key, string name) =>
        string.Equals(key, name, StringComparison.OrdinalIgnoreCase);
}
