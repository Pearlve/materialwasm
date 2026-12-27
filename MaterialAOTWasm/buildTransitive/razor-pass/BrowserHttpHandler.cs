// Razor pass stub for MaterialWasm.BrowserHttpHandler. Nothing here ships to the browser.

using System;

namespace MaterialWasm;

/// <summary>A stub of the library's browser HttpClient handler, so a page that loads a file compiles in the pass.</summary>
public sealed class BrowserHttpHandler : System.Net.Http.HttpMessageHandler
{
    public static System.Net.Http.HttpClient CreateClient() => new System.Net.Http.HttpClient();

    protected override System.Threading.Tasks.Task<System.Net.Http.HttpResponseMessage> SendAsync(
        System.Net.Http.HttpRequestMessage request,
        System.Threading.CancellationToken cancellationToken) =>
        throw new NotSupportedException();
}
