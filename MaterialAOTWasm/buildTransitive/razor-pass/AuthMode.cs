// The session and API calls a page may make. The pass compiles a page against
// these, and the app compiles the same calls against the real types in
// MaterialAOTWasm.Base. Nothing here ships to the browser.

using System;
using System.Collections.Generic;

namespace MaterialWasm;

/// <summary>How the API keeps the session of the person who signed in.</summary>
public enum AuthMode
{
    Cookie,
    Token,
}
