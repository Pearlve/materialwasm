using System.Collections.Generic;

namespace MaterialWasm;

/// <summary>
/// One named line, set of bars or set of points in a chart. The name is in the
/// accessible name and in the value tips. A color is a CSS colour, or empty for
/// the theme palette.
/// </summary>
public sealed class ChartSeries
{
    public ChartSeries(string name, IEnumerable<double> values, string? color = null)
    {
        Name = name ?? string.Empty;
        Color = color;

        var list = new List<double>();
        if (values is not null)
        {
            foreach (var value in values) list.Add(value);
        }

        Values = list;
    }

    /// <summary>The name of the series, such as "Orders".</summary>
    public string Name { get; }

    /// <summary>The numbers of the series, from left to right.</summary>
    public IReadOnlyList<double> Values { get; }

    /// <summary>A CSS colour for the series, or null for the theme palette.</summary>
    public string? Color { get; }
}
