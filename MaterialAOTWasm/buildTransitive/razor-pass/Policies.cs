// Razor pass stub for MaterialWasm.Policies. Nothing here ships to the browser.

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
