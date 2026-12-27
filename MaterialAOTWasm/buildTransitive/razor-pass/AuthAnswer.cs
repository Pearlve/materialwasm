// The session and API calls a page may make. The pass compiles a page against
// these, and the app compiles the same calls against the real types in
// MaterialAOTWasm.Base. Nothing here ships to the browser.

using System;
using System.Collections.Generic;

namespace MaterialWasm;

/// <summary>What the API said.</summary>
public sealed class AuthAnswer
{
    public int Status { get; init; }

    public string Body { get; init; } = string.Empty;

    public bool Ok => Status >= 200 && Status < 300;
}
