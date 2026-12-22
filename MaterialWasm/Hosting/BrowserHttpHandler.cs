using System;
using System.Collections.Generic;
using System.IO;
using System.Net;
using System.Net.Http;
using System.Text;
using System.Threading;
using System.Threading.Tasks;

namespace MaterialWasm;

/// <summary>
/// Sends <see cref="HttpClient"/> requests through the page. The browser owns
/// the network call: dom.js starts the fetch, reports the status and the
/// headers, and streams the body in chunks as it arrives. The handler turns
/// that answer into an <see cref="HttpResponseMessage"/>. The body can be
/// binary and of any size, and
/// <see cref="HttpCompletionOption.ResponseHeadersRead"/> returns as soon as
/// the headers arrive.
/// </summary>
public sealed class BrowserHttpHandler : HttpMessageHandler
{
    /// <summary>True sends the cookie of the page with the request.</summary>
    public static readonly HttpRequestOptionsKey<bool> Credentials = new("MaterialWasm.Credentials");

    /// <summary>
    /// Makes a client with the address of the page as its base, so a relative
    /// address such as "Sales.rdlc" finds the file beside the page.
    /// </summary>
    public static HttpClient CreateClient()
    {
        var client = new HttpClient(new BrowserHttpHandler());
        if (Uri.TryCreate(Dom.BaseUrl(), UriKind.Absolute, out var page))
        {
            client.BaseAddress = page;
        }

        return client;
    }

    protected override async Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();

        var url = request.RequestUri is null
            ? string.Empty
            : request.RequestUri.IsAbsoluteUri
                ? request.RequestUri.ToString()
                : request.RequestUri.OriginalString;

        byte[]? body = null;
        if (request.Content is not null)
        {
            body = await request.Content.ReadAsByteArrayAsync(cancellationToken);
        }

        var headers = new StringBuilder();
        AppendHeaders(headers, request.Headers);
        if (request.Content is not null) AppendHeaders(headers, request.Content.Headers);

        var cookie = request.Options.TryGetValue(Credentials, out var sendCookie) && sendCookie;
        var session = DomFetchSession.Start(request.Method.Method, url, body, headers.ToString(), cookie);
        if (session is null)
        {
            throw new HttpRequestException("The request did not complete: " + url);
        }

        try
        {
            await session.WaitForHeadersAsync(cancellationToken);
        }
        catch
        {
            session.Dispose();
            throw;
        }

        var response = new HttpResponseMessage((HttpStatusCode)session.Status)
        {
            RequestMessage = request,
            Content = new BrowserHttpContent(session),
        };
        ApplyResponseHeaders(response, session.Headers);
        return response;
    }

    private static void AppendHeaders(StringBuilder builder, IEnumerable<KeyValuePair<string, IEnumerable<string>>> headers)
    {
        foreach (var header in headers)
        {
            // The browser sets Content-Length from the body bytes it sends.
            if (string.Equals(header.Key, "Content-Length", StringComparison.OrdinalIgnoreCase)) continue;

            foreach (var value in header.Value)
            {
                builder.Append(header.Key).Append(": ").Append(SingleLine(value)).Append('\n');
            }
        }
    }

    private static string SingleLine(string? value) =>
        string.IsNullOrEmpty(value) ? string.Empty : value!.Replace('\r', ' ').Replace('\n', ' ');

    private static void ApplyResponseHeaders(HttpResponseMessage response, string headers)
    {
        if (string.IsNullOrEmpty(headers)) return;

        foreach (var line in headers.Split('\n'))
        {
            var at = line.IndexOf(':');
            if (at <= 0) continue;

            var name = line.Substring(0, at).Trim();
            var value = line.Substring(at + 1).Trim();
            if (name.Length == 0) continue;

            if (!response.Headers.TryAddWithoutValidation(name, value))
            {
                response.Content.Headers.TryAddWithoutValidation(name, value);
            }
        }
    }

    private sealed class BrowserHttpContent : HttpContent
    {
        private readonly DomFetchSession _session;

        public BrowserHttpContent(DomFetchSession session) => _session = session;

        protected override Task SerializeToStreamAsync(Stream stream, TransportContext? context) =>
            SerializeToStreamAsync(stream, context, CancellationToken.None);

        protected override async Task SerializeToStreamAsync(Stream stream, TransportContext? context, CancellationToken cancellationToken)
        {
            var buffer = new byte[64 * 1024];
            while (true)
            {
                var count = await _session.ReadAsync(buffer, 0, buffer.Length, cancellationToken);
                if (count <= 0) break;
                await stream.WriteAsync(buffer.AsMemory(0, count), cancellationToken);
            }
        }

        protected override bool TryComputeLength(out long length)
        {
            length = 0;
            return false;
        }

        protected override Task<Stream> CreateContentReadStreamAsync(CancellationToken cancellationToken) =>
            Task.FromResult<Stream>(_session.OpenRead());

        protected override void Dispose(bool disposing)
        {
            if (disposing) _session.Dispose();
            base.Dispose(disposing);
        }
    }
}
