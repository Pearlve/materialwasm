using System;
using System.Collections.Generic;
using System.IO;
using System.Net.Http;
using System.Text;
using System.Threading.Tasks;
using MaterialWasm;
using Microsoft.Extensions.Configuration;

namespace MaterialSampleApp;

/// <summary>
/// The settings and HTTP transport of this sample app. The control library
/// owns neither: the app reads appsettings.json, sets AuthApi.Send and keeps
/// its own HttpClient.
/// </summary>
internal sealed class AppSettings
{
    public string Mode { get; private set; } = "development";

    public string ApiUrl { get; private set; } = string.Empty;

    public string AppName { get; private set; } = string.Empty;

    private static readonly HttpClient Http = BrowserHttpHandler.CreateClient();

    public static async Task<AppSettings> LoadAsync()
    {
        var mode = ModeForPage();
        var builder = new ConfigurationBuilder();
        var streams = new List<MemoryStream>();

        try
        {
            await AddJsonAsync(builder, streams, "appsettings.json");
            await AddJsonAsync(builder, streams, "appsettings." + Capitalize(mode) + ".json");
            var config = builder.Build();
            var settings = new AppSettings
            {
                Mode = config["MODE"] ?? mode,
                ApiUrl = config["API_URL"] ?? string.Empty,
                AppName = config["APP_NAME"] ?? string.Empty,
            };

            AuthApi.BaseUrl = settings.ApiUrl;
            AuthApi.UseCookie();
            AuthApi.Send = SendAsync;
            return settings;
        }
        catch (Exception)
        {
            return new AppSettings { Mode = mode };
        }
        finally
        {
            foreach (var stream in streams) stream.Dispose();
        }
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
            // A missing file is normal: the base file carries the values.
        }
    }

    private static async void SendAsync(AuthRequest request, Action<AuthAnswer> done)
    {
        try
        {
            using var message = new HttpRequestMessage(new HttpMethod(request.Method), request.Url);
            if (request.Body is not null)
            {
                message.Content = new StringContent(request.Body, Encoding.UTF8, "application/json");
            }

            if (!string.IsNullOrEmpty(request.Token))
            {
                message.Headers.TryAddWithoutValidation("Authorization", request.Token);
            }

            if (request.Cookie)
            {
                message.Options.Set(BrowserHttpHandler.Credentials, true);
            }

            using var response = await Http.SendAsync(message);
            var body = await response.Content.ReadAsStringAsync();
            done(new AuthAnswer { Status = (int)response.StatusCode, Body = body });
        }
        catch (Exception)
        {
            done(new AuthAnswer { Status = 0, Body = string.Empty });
        }
    }

    private static string ModeForPage()
    {
        if (!Uri.TryCreate(Dom.BaseUrl(), UriKind.Absolute, out var page)) return "development";

        var host = page.Host;
        if (host.Length == 0 || host == "localhost" || host == "127.0.0.1" || host == "::1" || host == "[::1]")
        {
            return "development";
        }

        return "production";
    }

    private static string Capitalize(string value) =>
        value.Length == 0 ? value : char.ToUpperInvariant(value[0]) + value.Substring(1);
}
