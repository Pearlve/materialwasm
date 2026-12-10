using System;
using System.Net;
using System.Net.Http;
using System.Runtime.InteropServices;
using System.Text;
using System.Threading;
using System.Threading.Tasks;

/// <summary>
/// Sends a request through the browser fetch API, not through sockets.
/// The JavaScript side is in fetchlib.js.
/// </summary>
internal sealed class FetchHandler : HttpMessageHandler
{
    private const int BufferSize = 256 * 1024;

    protected override Task<HttpResponseMessage> SendAsync(
        HttpRequestMessage request,
        CancellationToken cancellationToken)
    {
        var url = request.RequestUri?.ToString() ?? string.Empty;
        return Task.FromResult(Fetch(url));
    }

    private static unsafe HttpResponseMessage Fetch(string url)
    {
        var urlBytes = Encoding.UTF8.GetBytes(url + "\0");
        var buffer = (byte*)NativeMemory.Alloc(BufferSize);
        int length;
        int status;

        try
        {
            fixed (byte* urlPointer = urlBytes)
            {
                length = NetFetch(urlPointer, buffer, BufferSize, &status);
            }

            if (length < 0)
            {
                throw new HttpRequestException("The browser fetch call failed for " + url);
            }

            var text = Encoding.UTF8.GetString(buffer, length);
            return new HttpResponseMessage((HttpStatusCode)status)
            {
                Content = new StringContent(text, Encoding.UTF8, "application/json"),
            };
        }
        finally
        {
            NativeMemory.Free(buffer);
        }
    }

    [DllImport("__Internal", EntryPoint = "net_fetch")]
    private static extern unsafe int NetFetch(byte* url, byte* buffer, int capacity, int* status);
}
