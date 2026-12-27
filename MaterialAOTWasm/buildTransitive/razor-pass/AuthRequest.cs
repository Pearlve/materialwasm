// Razor pass stub for MaterialWasm.AuthRequest. Nothing here ships to the browser.

namespace MaterialWasm;

/// <summary>One call to the API.</summary>
public sealed class AuthRequest
{
    public string Method { get; init; } = "GET";

    public string Url { get; init; } = string.Empty;

    public string? Body { get; init; }

    public bool Cookie { get; init; }

    public string? Token { get; init; }
}
