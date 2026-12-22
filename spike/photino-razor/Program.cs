using System.Drawing;
using System.Text;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.StaticFiles;
using Microsoft.Extensions.FileProviders;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using Photino.NET;

namespace PhotinoRazor;

/// <summary>
/// A desktop window for the razor site this repository builds.
///
/// Two ways to hand the page its files, both with the right type for .wasm:
/// - loopback HTTP from Kestrel (default, the same as a browser);
/// - a custom app:// scheme inside the webview (--scheme), which needs no socket.
/// </summary>
internal static class Program
{
    private static string _root = string.Empty;
    private static readonly FileExtensionContentTypeProvider Types = new();

    // WebView2 needs a single-threaded apartment: without this the window opens
    // and the webview stays blank, with no request to the server.
    [STAThread]
    private static int Main(string[] args)
    {
        var smoke = Array.Exists(args, arg => arg == "--smoke");
        var scheme = Array.Exists(args, arg => arg == "--scheme");

        Types.Mappings[".wasm"] = "application/wasm";
        Types.Mappings[".js"] = "text/javascript";
        Types.Mappings[".mjs"] = "text/javascript";
        Types.Mappings[".json"] = "application/json";

        _root = FindSiteRoot();
        Console.WriteLine($"root: {_root}");

        WebApplication? server = null;
        string startUrl;

        if (scheme)
        {
            startUrl = "app://0.0.0.0/probe.html";
        }
        else
        {
            var builder = WebApplication.CreateBuilder(new WebApplicationOptions { Args = args });
            builder.Logging.ClearProviders(); // keep stdout for the smoke line
            builder.WebHost.UseUrls("http://127.0.0.1:0"); // a free port, printed below
            server = builder.Build();

            // Every request, so a run shows whether the webview reached the server.
            server.Use(async (context, next) =>
            {
                Console.WriteLine($"req: {context.Request.Path}{context.Request.QueryString}");
                await next();
            });

            server.UseStaticFiles(new StaticFileOptions
            {
                FileProvider = new PhysicalFileProvider(_root),
                ContentTypeProvider = Types,
            });

            server.MapGet("/probe.html", () => Results.Content(ProbeHtml, "text/html"));

            // The page reports here too, so a run can tell "the page did not
            // start" from "the Photino bridge did not work".
            server.MapGet("/report", (HttpRequest request) =>
            {
                Console.WriteLine($"page: {request.QueryString.Value?.TrimStart('?')}");
                return Results.Ok();
            });

            server.Start();
            var baseUrl = server.Urls.First().TrimEnd('/') + "/";
            Console.WriteLine($"serving: {baseUrl}");
            startUrl = baseUrl + "probe.html";
        }

        var window = new PhotinoWindow()
            .SetTitle("Photino razor")
            .SetUseOsDefaultSize(false)
            .SetSize(new Size(1200, 800))
            .RegisterWebMessageReceivedHandler((sender, message) =>
            {
                // The page speaks three times: boot, frame-loaded, counted. Only
                // the last one is the answer, so the window closes on that.
                Console.WriteLine($"smoke: page reports {message}");
                if (message.Contains("\"stage\":\"counted\"") || message.Contains("\"stage\":\"error\""))
                    ((PhotinoWindow)sender!).Close();
            });

        if (scheme)
        {
            window.RegisterCustomSchemeHandler("app", (object sender, string name, string url, out string contentType) =>
            {
                _ = sender;
                _ = name;
                return ServeFromDisk(url, out contentType);
            });
        }

        // The page must be set before the window is built: on Windows the browser
        // control navigates while the window is created, so a later Load() is too
        // late. Load(string) reads anything without http(s) as a file path, so a
        // custom scheme goes in as a Uri.
        if (scheme) window.Load(new Uri(startUrl));
        else window.StartUrl = startUrl;
        Console.WriteLine($"start: {startUrl}");

        using var timeout = smoke
            ? new Timer(_ =>
            {
                Console.WriteLine("smoke: timed out, the page did not report");
                Environment.Exit(1);
            }, null, TimeSpan.FromSeconds(30), Timeout.InfiniteTimeSpan)
            : null;

        window.WaitForClose();
        server?.StopAsync().GetAwaiter().GetResult();
        return 0;
    }

    /// <summary>The custom scheme: probe.html from memory, everything else from the site folder.</summary>
    private static Stream ServeFromDisk(string url, out string contentType)
    {
        var path = new Uri(url).AbsolutePath.TrimStart('/');
        if (path.Length == 0) path = "index.html";
        contentType = Types.TryGetContentType(path, out var known) ? known : "application/octet-stream";

        if (path.Equals("probe.html", StringComparison.OrdinalIgnoreCase))
            return new MemoryStream(Encoding.UTF8.GetBytes(ProbeHtml));

        var file = Path.Combine(_root, path.Replace('/', Path.DirectorySeparatorChar));
        return File.Exists(file) ? File.OpenRead(file) : new MemoryStream(Array.Empty<byte>());
    }

    /// <summary>Walks up from the binary until the built razor site is found.</summary>
    private static string FindSiteRoot()
    {
        var folder = new DirectoryInfo(AppContext.BaseDirectory);
        for (var i = 0; i < 10 && folder is not null; i++, folder = folder.Parent)
        {
            var candidate = Path.Combine(folder.FullName, "MaterialAotRazorSite", "out-real");
            if (File.Exists(Path.Combine(candidate, "index.html"))) return candidate;
        }

        throw new DirectoryNotFoundException(
            "MaterialAotRazorSite/out-real is missing. Build it first: bash MaterialAotRazorSite/build.sh --real");
    }

    // The probe page holds the site in a frame of the same origin, waits for the
    // wasm to start, then tells .NET what the page drew.
    private const string ProbeHtml = """
        <!doctype html>
        <html>
          <head><meta charset="utf-8"><title>probe</title></head>
          <body style="margin:0">
            <iframe id="app" src="/index.html" style="width:100vw;height:100vh;border:0"></iframe>
            <script>
              const frame = document.getElementById('app');
              const bridge = typeof window.external?.sendMessage;
              function send(payload) {
                payload.bridge = bridge;
                fetch('/report?' + new URLSearchParams(payload).toString()).catch(() => {});
                try { window.external.sendMessage(JSON.stringify(payload)); }
                catch (error) { document.title = 'send failed: ' + error.message; }
              }
              send({ stage: 'boot' });
              frame.addEventListener('load', () => {
                send({ stage: 'frame-loaded', title: frame.contentDocument?.title });
                setTimeout(() => {
                  try {
                    const doc = frame.contentDocument;
                    send({
                      stage: 'counted',
                      fields: doc.querySelectorAll('.md-field').length,
                      numbers: doc.querySelectorAll('.md-number').length,
                      steps: doc.querySelectorAll('.md-number__step').length,
                      title: doc.title
                    });
                  } catch (error) {
                    send({ stage: 'error', error: String(error) });
                  }
                }, 12000);
              });
            </script>
          </body>
        </html>
        """;
}
