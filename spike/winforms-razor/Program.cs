using System.Text.Json;
using Microsoft.Web.WebView2.Core;
using Microsoft.Web.WebView2.WinForms;

namespace WinFormsRazor;

/// <summary>
/// A Windows Forms window that shows the published MaterialFileApp page.
///
/// The controls are WebAssembly and need a browser engine, so WinForms hosts
/// them in a WebView2 control. The site folder is mapped to a private
/// https host with SetVirtualHostNameToFolderMapping, so no web server runs.
///
/// Run without flags to keep the window open; run with --smoke to print what
/// the page rendered and exit.
/// </summary>
internal static class Program
{
    private const string Host = "material.local";

    [STAThread]
    private static int Main(string[] args)
    {
        var smoke = Array.Exists(args, arg => arg == "--smoke");
        var root = FindSiteRoot();
        Console.WriteLine($"root: {root}");

        Application.EnableVisualStyles();
        Application.SetCompatibleTextRenderingDefault(false);

        var result = 0;
        using var form = new Form
        {
            Text = "MaterialFileApp in Windows Forms",
            Width = 1200,
            Height = 800,
            StartPosition = FormStartPosition.Manual,
            // A smoke run keeps the window off the screen and closes at once.
            Location = smoke ? new Point(-32000, -32000) : new Point(100, 100),
            ShowInTaskbar = !smoke,
        };
        var web = new WebView2 { Dock = DockStyle.Fill };
        form.Controls.Add(web);

        using var timeout = smoke
            ? new System.Threading.Timer(_ =>
            {
                Console.WriteLine("smoke: timed out, the page did not start");
                Environment.Exit(1);
            }, null, TimeSpan.FromSeconds(30), Timeout.InfiniteTimeSpan)
            : null;

        form.Shown += async (_, _) =>
        {
            try
            {
                var dataFolder = Path.Combine(Path.GetTempPath(), "material-winforms-webview2");
                var environment = await CoreWebView2Environment.CreateAsync(null, dataFolder);
                await web.EnsureCoreWebView2Async(environment);

                web.CoreWebView2.SetVirtualHostNameToFolderMapping(
                    Host, root, CoreWebView2HostResourceAccessKind.Allow);

                web.CoreWebView2.NavigationCompleted += async (_, e) =>
                {
                    if (!e.IsSuccess)
                    {
                        Console.WriteLine($"navigation failed: {e.WebErrorStatus}");
                        result = 1;
                        if (smoke) form.Close();
                        return;
                    }

                    if (!smoke) return;

                    try
                    {
                        var report = await WaitForPageAsync(web);
                        Console.WriteLine($"smoke: page reports {report}");

                        using var doc = JsonDocument.Parse(report);
                        var heading = doc.RootElement.GetProperty("heading").GetString();
                        var fields = doc.RootElement.GetProperty("fields").GetInt32();
                        var greeting = doc.RootElement.GetProperty("greeting").GetString();
                        var ok = heading == "Hello from a file-based app."
                            && fields >= 1
                            && greeting == "Hello, stranger.";
                        if (!ok)
                        {
                            Console.WriteLine("smoke: the page did not show the expected controls");
                            result = 1;
                        }
                    }
                    catch (Exception ex)
                    {
                        Console.WriteLine($"smoke: error: {ex.Message}");
                        result = 1;
                    }

                    form.Close();
                };

                web.CoreWebView2.Navigate($"https://{Host}/index.html");
            }
            catch (Exception ex)
            {
                Console.WriteLine($"error: {ex.Message}");
                result = 1;
                form.Close();
            }
        };

        Application.Run(form);
        return result;
    }

    // Waits for the C# Start() to mount the page, then clicks "Say hello" so
    // the check covers the wasm-to-C# event path too.
    private static async Task<string> WaitForPageAsync(WebView2 web)
    {
        const string probe = """
            (() => {
              const heading = document.querySelector('#app h1');
              if (!heading) return null;
              const say = [...document.querySelectorAll('#app button')]
                .find(button => button.textContent.trim() === 'Say hello');
              if (say) say.click();
              const messages = [...document.querySelectorAll('#app p')].map(p => p.textContent.trim());
              return {
                title: document.title,
                heading: heading.textContent.trim(),
                fields: document.querySelectorAll('#app .md-field').length,
                greeting: messages.find(text => text.startsWith('Hello,')) || ''
              };
            })()
            """;

        var until = DateTime.UtcNow.AddSeconds(20);
        while (DateTime.UtcNow < until)
        {
            var value = await web.ExecuteScriptAsync(probe);
            if (value is not "null" and not null) return value;
            await Task.Delay(250);
        }

        throw new TimeoutException("the page did not mount");
    }

    /// <summary>Walks up from the binary until the published file-based app is found.</summary>
    private static string FindSiteRoot()
    {
        var folder = new DirectoryInfo(AppContext.BaseDirectory);
        for (var i = 0; i < 10 && folder is not null; i++, folder = folder.Parent)
        {
            var candidate = Path.Combine(folder.FullName, "MaterialFileApp", "out");
            if (File.Exists(Path.Combine(candidate, "index.html"))) return candidate;
        }

        throw new DirectoryNotFoundException(
            "MaterialFileApp/out is missing. Publish it first: dotnet publish MaterialFileApp/MaterialFileApp.cs -c Release -o MaterialFileApp/out");
    }
}
