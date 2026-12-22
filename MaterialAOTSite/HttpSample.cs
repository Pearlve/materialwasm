using System;
using System.Net.Http;
using System.Text;
using System.Threading.Tasks;
using MaterialWasm;

namespace MaterialSite;

/// <summary>
/// A sample network call. It fetches the published MaterialWasm site and shows
/// the status, the size and the page title. The call goes through HttpClient
/// and the browser handler, so nothing blocks the page.
/// </summary>
internal static class HttpSample
{
    private const string Url = "https://pearlve.github.io/materialwasm/";
    private static readonly HttpClient Http = BrowserHttpHandler.CreateClient();

    public static DomNode Create()
    {
        var card = new Card(CardVariant.Outlined);
        card.Root.Class("md-span-2");
        card.Title("Live HTTP call");
        card.Subtitle("C# fetches the published site through the browser, then reports what came back.");

        var status = Dom.Span("md-text-sm md-muted", "Not called yet.");
        var button = new Button("Fetch the live site", ButtonVariant.Filled, null, "cloud_download");
        button.OnClick(() => _ = Call(status, button));
        card.Body(button.Root);
        card.Body(status);
        return card.Root;
    }

    private static async Task Call(DomNode status, Button button)
    {
        status.SetText("Waiting for the answer…");
        button.Root.SetDisabled(true);

        try
        {
            using var response = await Http.GetAsync(Url);
            var text = await response.Content.ReadAsStringAsync();
            var length = Encoding.UTF8.GetByteCount(text);
            var code = (int)response.StatusCode;

            status.SetText($"HTTP {code} · {length} bytes · {Title(text)}");
            Ui.Notify($"HTTP {code}: {length} bytes from materialwasm");
        }
        catch (HttpRequestException)
        {
            status.SetText("Network error. The request did not complete.");
            Ui.Notify("The fetch failed.");
        }
        finally
        {
            button.Root.SetDisabled(false);
        }
    }

    private static string Title(string html)
    {
        var start = html.IndexOf("<title>", StringComparison.Ordinal);
        if (start < 0) return "no title";
        start += 7;
        var end = html.IndexOf("</title>", start, StringComparison.Ordinal);
        return end < 0 ? "no title" : html.Substring(start, end - start);
    }
}
