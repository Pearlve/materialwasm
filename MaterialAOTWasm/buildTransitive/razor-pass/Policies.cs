// The session and API calls a page may make. The pass compiles a page against
// these, and the app compiles the same calls against the real types in
// MaterialAOTWasm.Base. Nothing here ships to the browser.

using System;
using System.Collections.Generic;

namespace MaterialWasm;

/// <summary>The rules a page may name.</summary>
public static class Policies
{
    public static IReadOnlyCollection<string> Names => Array.Empty<string>();

    public static void Add(string name, Func<User?, bool> rule)
    {
    }

    public static bool Fits(string? name, User? user) => false;

    public static void Remove(string name)
    {
    }

    public static void Clear()
    {
    }
}
