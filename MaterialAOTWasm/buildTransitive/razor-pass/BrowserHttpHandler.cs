// The timer calls a page may make. The pass compiles a page against these, and
// the app compiles the same calls against the real Dom in MaterialAOTWasm.Base.
// Nothing here ships to the browser.

using System;
using Microsoft.AspNetCore.Components;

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
