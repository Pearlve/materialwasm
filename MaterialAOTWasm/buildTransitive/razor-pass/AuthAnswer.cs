// Razor pass stub for MaterialWasm.AuthAnswer. Nothing here ships to the browser.

namespace MaterialWasm;

/// <summary>What the API said.</summary>
public sealed class AuthAnswer
{
    public int Status { get; init; }

    public string Body { get; init; } = string.Empty;

    public bool Ok => Status >= 200 && Status < 300;
}
