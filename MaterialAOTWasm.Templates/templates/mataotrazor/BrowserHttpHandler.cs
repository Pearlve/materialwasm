using System;
using System.Net;
using System.Net.Http;
using System.Text;
using System.Threading;
using System.Threading.Tasks;

namespace MaterialWasm;

/// <summary>
/// Sends <see cref="HttpClient"/> requests through the page. The browser owns
/// the network call: dom.js starts the fetch and reports the answer when it
/// arrives, and this handler turns that answer into an
/// <see cref="HttpResponseMessage"/>.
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

    protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
    {
        var completion = new TaskCompletionSource<HttpResponseMessage>();

        if (cancellationToken.IsCancellationRequested)
        {
            completion.SetCanceled(cancellationToken);
            return completion.Task;
        }

        var url = request.RequestUri is null
            ? string.Empty
            : request.RequestUri.IsAbsoluteUri
                ? request.RequestUri.ToString()
                : request.RequestUri.OriginalString;
        string? body = request.Content?.ReadAsStringAsync().GetAwaiter().GetResult();
        var token = request.Headers.Authorization?.ToString();
        var cookie = request.Options.TryGetValue(Credentials, out var sendCookie) && sendCookie;

        Dom.Fetch(request.Method.Method, url, body, cookie, token, (status, text) =>
        {
            if (status == 0)
            {
                completion.SetException(new HttpRequestException("The request did not complete: " + url));
                return;
            }

            completion.SetResult(new HttpResponseMessage((HttpStatusCode)status)
            {
                RequestMessage = request,
                Content = new StringContent(text ?? string.Empty, Encoding.UTF8),
            });
        });

        return completion.Task;
    }
}
