using System.Collections.Generic;

namespace MaterialWasm;

/// <summary>A stub of the group helpers, so a page that names the type compiles in the pass.</summary>
public static class GridGroups
{
    public static string Cell(IReadOnlyList<string> row, int column) => string.Empty;

    public static string Label(string key) => string.Empty;

    public static string ToggleLabel(string key, bool collapsed) => string.Empty;
}
