using System.Collections.Generic;

namespace MaterialWasm;

/// <summary>A stub of a group summary, so a page that names the type compiles in the pass.</summary>
public sealed class GridSummary
{
    public GridSummary(int column, SummaryKind kind)
    {
        Column = column;
        Kind = kind;
    }

    public int Column { get; }

    public SummaryKind Kind { get; }

    public string Label => string.Empty;

    public string Value(IEnumerable<IReadOnlyList<string>> rows) => string.Empty;

    public string Text(IEnumerable<IReadOnlyList<string>> rows) => string.Empty;
}
