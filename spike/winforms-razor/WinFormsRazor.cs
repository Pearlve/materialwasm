#:package Microsoft.Web.WebView2@1.0.4314.35
#:package Microsoft.Extensions.DependencyInjection@10.0.0
#:property TargetFramework=net10.0-windows
#:property UseWindowsForms=true
#:property OutputType=Exe
#:property PublishAot=false

// A file-based app. The directives above replace a project file: the WinForms
// desktop target, the WebView2 package and dependency injection. Run it with
// `dotnet run WinFormsRazor.cs`, and pass `--smoke` after `--` to check the page
// and exit.

using System;
using System.Drawing;
using System.IO;
using System.Text.Json;
using System.Threading;
using System.Threading.Tasks;
using System.Windows.Forms;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Web.WebView2.Core;
using Microsoft.Web.WebView2.WinForms;

namespace WinFormsRazor;

/// <summary>
/// A Windows Forms window that shows the published MaterialFileApp page.
///
/// The controls are WebAssembly and need a browser engine, so WinForms hosts
/// them in a WebView2 control. The page opens with a file URL, and the browser
/// flag allows the module to read the files in its folder, so no web server
/// runs.
///
/// Run without flags to keep the window open; run with --smoke to print what
/// the page rendered and exit.
/// </summary>
internal static class Program
{
    [STAThread]
    private static int Main(string[] args)
    {
        var smoke = Array.Exists(args, arg => arg == "--smoke");
        var root = FindSiteRoot();
        Console.WriteLine($"root: {root}");

        // The host value comes from the WinForms dependency injection container.
        // It travels to the Razor page in the URL fragment, so the page reads it
        // through Dom.CurrentHash() and shows it in an Alert control.
        var services = new ServiceCollection();
        services.AddSingleton(new HostValue("Value from Windows Forms dependency injection."));
        using var provider = services.BuildServiceProvider();
        var hostValue = provider.GetRequiredService<HostValue>().Text;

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
                var options = new CoreWebView2EnvironmentOptions("--allow-file-access-from-files");
                var environment = await CoreWebView2Environment.CreateAsync(null, dataFolder, options);
                await web.EnsureCoreWebView2Async(environment);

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
                        var host = doc.RootElement.GetProperty("host").GetString();
                        var ok = heading == "Hello from a file-based app."
                            && fields >= 1
                            && greeting == "Hello, stranger."
                            && host == hostValue;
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

                var page = new Uri(Path.Combine(root, "index.html")).AbsoluteUri;
                web.CoreWebView2.Navigate($"{page}#{Uri.EscapeDataString(hostValue)}");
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
                heading: heading.textContent.trim(),
                fields: document.querySelectorAll('#app .md-field').length,
                greeting: messages.find(text => text.startsWith('Hello,')) || '',
                host: (document.querySelector('#app .md-alert__message')?.textContent || '').trim()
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

    /// <summary>Walks up from the current folder and the binary until the published file-based app is found.</summary>
    private static string FindSiteRoot()
    {
        foreach (var start in new[] { Environment.CurrentDirectory, AppContext.BaseDirectory })
        {
            for (var folder = new DirectoryInfo(start); folder is not null; folder = folder.Parent)
            {
                var candidate = Path.Combine(folder.FullName, "MaterialFileApp", "out");
                if (File.Exists(Path.Combine(candidate, "index.html"))) return candidate;
            }
        }

        throw new DirectoryNotFoundException(
            "MaterialFileApp/out is missing. Publish it first: dotnet publish MaterialFileApp/MaterialFileApp.cs -c Release -o MaterialFileApp/out");
    }

    /// <summary>The value the host registers in its dependency injection container.</summary>
    private sealed record HostValue(string Text);
}
