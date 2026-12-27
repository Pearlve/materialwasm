using System.Collections.Generic;

namespace MaterialWasm;

/// <summary>A stub of the report renderer, so a page that draws a report compiles in the pass.</summary>
public static class Rdl
{
    public static string Render(
        string? definition,
        IReadOnlyDictionary<string, string>? parameters = null,
        IReadOnlyList<string>? columns = null,
        IReadOnlyList<string[]>? rows = null) => string.Empty;
}
