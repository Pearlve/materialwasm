using System;
using System.IO;
using System.Net;
using System.Net.Http;
using System.Net.Http.Headers;
using System.Text;
using System.Threading;
using System.Threading.Tasks;
using MaterialWasm;
using Xunit;

namespace MaterialRealTests;

/// <summary>
/// The browser HttpClient handler on the in-memory page: request headers, response
/// headers, binary content, streaming and cancellation.
/// </summary>
public sealed class BrowserHttpHandlerTests
{
    public BrowserHttpHandlerTests()
    {
        DomBackend.Fetches.Clear();
        DomBackend.Answer = null;
        DomBackend.ResponseHeaders = string.Empty;
    }

    [Fact]
    public async Task SendsRequestHeadersAndReadsResponseHeaders()
    {
        DomBackend.Answer = _ => (201, "{\"ok\":true}");
        DomBackend.ResponseHeaders = "content-type: application/json\nx-trace: 42";

        using var client = new HttpClient(new BrowserHttpHandler());
        using var request = new HttpRequestMessage(HttpMethod.Post, "https://api.example/items")
        {
            Content = new StringContent("{\"name\":\"Ada\"}", Encoding.UTF8, "application/json"),
        };
        request.Headers.TryAddWithoutValidation("X-Api-Key", "secret");
        request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", "token");

        using var response = await client.SendAsync(request);

        Assert.Equal(HttpStatusCode.Created, response.StatusCode);
        Assert.Equal("application/json", response.Content.Headers.ContentType?.MediaType);
        Assert.Equal(new[] { "42" }, response.Headers.GetValues("x-trace"));

        var call = Assert.Single(DomBackend.Fetches);
        Assert.Equal("POST", call.Method);
        Assert.Equal("https://api.example/items", call.Url);
        Assert.Contains("X-Api-Key: secret", call.Headers);
        Assert.Contains("Authorization: Bearer token", call.Headers);
        Assert.Contains("Content-Type: application/json", call.Headers);
        Assert.Equal("{\"name\":\"Ada\"}", call.Body);
        Assert.Equal("Bearer token", call.Token);
        Assert.Equal("{\"ok\":true}", await response.Content.ReadAsStringAsync());
    }

    [Fact]
    public async Task StreamsTheBodyWithResponseHeadersRead()
    {
        var text = new string('x', 100_000);
        DomBackend.Answer = _ => (200, text);

        using var client = new HttpClient(new BrowserHttpHandler());
        using var response = await client.GetAsync("https://api.example/big", HttpCompletionOption.ResponseHeadersRead);

        await using var stream = await response.Content.ReadAsStreamAsync();
        using var reader = new StreamReader(stream);
        Assert.Equal(text, await reader.ReadToEndAsync());
    }

    [Fact]
    public async Task SendsBinaryContentUnchanged()
    {
        var bytes = new byte[] { 0, 1, 2, 255 };
        DomBackend.Answer = _ => (200, string.Empty);

        using var client = new HttpClient(new BrowserHttpHandler());
        using var content = new ByteArrayContent(bytes);
        content.Headers.TryAddWithoutValidation("X-Bin", "yes");
        using var request = new HttpRequestMessage(HttpMethod.Put, "https://api.example/bin") { Content = content };
        using var response = await client.SendAsync(request);

        var call = Assert.Single(DomBackend.Fetches);
        Assert.Equal(bytes, call.BodyBytes);
        Assert.Contains("X-Bin: yes", call.Headers);
    }

    [Fact]
    public async Task AFailedRequestThrowsHttpRequestException()
    {
        using var client = new HttpClient(new BrowserHttpHandler());
        var error = await Assert.ThrowsAsync<HttpRequestException>(() => client.GetAsync("https://api.example/down"));
        Assert.Contains("https://api.example/down", error.Message);
    }

    [Fact]
    public async Task ACanceledTokenStopsTheRequest()
    {
        using var client = new HttpClient(new BrowserHttpHandler());
        using var cts = new CancellationTokenSource();
        cts.Cancel();

        await Assert.ThrowsAnyAsync<OperationCanceledException>(() => client.GetAsync("https://api.example/slow", cts.Token));
        Assert.Empty(DomBackend.Fetches);
    }
}
