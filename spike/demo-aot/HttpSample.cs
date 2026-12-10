using System;
using System.Runtime.InteropServices;
using System.Text;
using MaterialWasm;

namespace MaterialSite;

/// <summary>
/// A sample network call. It fetches the published MaterialWasm site and shows
/// the status, the size and the page title. The request goes through the
/// browser, not through sockets: see fetchlib.js.
/// </summary>
internal static unsafe class HttpSample
{
    private const string Url = "https://pearlve.github.io/materialwasm/";
    private const int BufferSize = 256 * 1024;

    public static DomNode Create()
    {
        var card = new Card(CardVariant.Outlined);
        card.Root.Class("md-span-2");
        card.Title("Live HTTP call");
        card.Subtitle("C# fetches the published site through the browser, then reports what came back.");

        var status = Dom.Span("md-text-sm md-muted", "Not called yet.");
        var button = new Button("Fetch the live site", ButtonVariant.Filled, () => Call(status), "cloud_download");
        card.Body(button.Root);
        card.Body(status);
        return card.Root;
    }

    private static void Call(DomNode status)
    {
        var buffer = (byte*)NativeMemory.Alloc(BufferSize);
        try
        {
            var url = Encoding.UTF8.GetBytes(Url + "\0");
            int length;
            int code;

            fixed (byte* urlPointer = url)
            {
                length = NetFetch(urlPointer, buffer, BufferSize, &code);
            }

            if (length < 0)
            {
                status.SetText("Network error. The request did not complete.");
                Ui.Notify("The fetch failed.");
                return;
            }

            var bytes = new byte[length];
            for (var i = 0; i < length; i++) bytes[i] = buffer[i];
            var text = Encoding.UTF8.GetString(bytes);

            status.SetText($"HTTP {code} · {text.Length} bytes · {Title(text)}");
            Ui.Notify($"HTTP {code}: {text.Length} bytes from materialwasm");
        }
        finally
        {
            NativeMemory.Free(buffer);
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

    [DllImport("__Internal", EntryPoint = "net_fetch")]
    private static extern int NetFetch(byte* url, byte* buffer, int capacity, int* status);
}
