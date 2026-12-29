using System.Collections.Generic;

namespace MaterialWasm;

/// <summary>A stub of a chart series, so a page that names the type compiles in the pass.</summary>
public sealed class ChartSeries
{
    public ChartSeries(string name, IEnumerable<double> values, string? color = null)
    {
        Name = name ?? string.Empty;
        Color = color;
        Values = new List<double>();
    }

    public string Name { get; }

    public IReadOnlyList<double> Values { get; }

    public string? Color { get; }
}
