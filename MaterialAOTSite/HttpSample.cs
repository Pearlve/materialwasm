using System;
using System.Collections.Generic;
using System.Runtime.InteropServices;
using System.Text;
using MaterialWasm;

namespace MaterialSite;

/// <summary>
/// A sample network call. It fetches the published MaterialWasm site and shows
/// the status, the size and the page title. The request goes through the
/// browser, not through sockets: see fetchlib.js.
///
/// The call does not block the page. C# starts the request, the page goes on,
/// and a callback runs when the answer arrives.
/// </summary>
internal static unsafe class HttpSample
{
    private const string Url = "https://pearlve.github.io/materialwasm/";
    private const int BufferSize = 256 * 1024;

    // One entry per request that has not answered yet. The entry holds the
    // buffer, so the memory stays alive while the page waits.
    private static readonly Dictionary<int, Waiting> Pending = new();
    private static int _nextId;

    public static DomNode Create()
    {
        var card = new Card(CardVariant.Outlined);
        card.Root.Class("md-span-2");
        card.Title("Live HTTP call");
        card.Subtitle("C# fetches the published site through the browser, then reports what came back.");

        var status = Dom.Span("md-text-sm md-muted", "Not called yet.");
        var button = new Button("Fetch the live site", ButtonVariant.Filled, null, "cloud_download");
        button.OnClick(() => Call(status, button));
        card.Body(button.Root);
        card.Body(status);
        return card.Root;
    }

    private static void Call(DomNode status, Button button)
    {
        var buffer = (byte*)NativeMemory.AllocZeroed(BufferSize);
        if (buffer == null)
        {
            status.SetText("Not enough memory for the answer.");
            return;
        }

        var id = ++_nextId;
        Pending[id] = new Waiting { Status = status, Button = button, Buffer = (nint)buffer };
        status.SetText("Waiting for the answer…");
        button.Root.SetDisabled(true);

        var url = Encoding.UTF8.GetBytes(Url + "\0");
        fixed (byte* urlPointer = url)
        {
            NetFetch(urlPointer, buffer, BufferSize, id, &OnFetched);
        }
    }

    /// <summary>Runs when the answer arrives. fetchlib.js calls it once per request.</summary>
    [UnmanagedCallersOnly]
    private static void OnFetched(int id, int status, int length, int cut)
    {
        if (!Pending.Remove(id, out var waiting)) return;
        waiting.Button.Root.SetDisabled(false);

        var buffer = (byte*)waiting.Buffer;
        try
        {
            if (length < 0)
            {
                waiting.Status.SetText("Network error. The request did not complete.");
                Ui.Notify("The fetch failed.");
                return;
            }

            var text = Encoding.UTF8.GetString(buffer, length);
            var note = cut != 0 ? " · cut short" : string.Empty;

            waiting.Status.SetText($"HTTP {status} · {length} bytes{note} · {Title(text)}");
            Ui.Notify($"HTTP {status}: {length} bytes from materialwasm");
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

    private sealed class Waiting
    {
        public DomNode Status { get; init; } = null!;
        public Button Button { get; init; } = null!;
        public nint Buffer { get; init; }
    }

    [DllImport("__Internal", EntryPoint = "net_fetch")]
    private static extern void NetFetch(
        byte* url,
        byte* buffer,
        int capacity,
        int id,
        delegate* unmanaged<int, int, int, int, void> callback);
}
