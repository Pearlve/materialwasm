using System;
using System.Collections.Generic;

namespace MaterialWasm;

/// <summary>How a summary row combines the values of one column in a group.</summary>
public enum SummaryKind
{
    Count,
    Sum,
    Average,
    Min,
    Max,
}

/// <summary>One summary value of a grouped DataGrid: a column and how to combine it.</summary>
public sealed class GridSummary
{
    public GridSummary(int column, SummaryKind kind)
    {
        Column = column;
        Kind = kind;
    }

    public int Column { get; }

    public SummaryKind Kind { get; }

    /// <summary>The short label of the kind in the locale in use.</summary>
    public string Label
    {
        get
        {
            var key = Kind switch
            {
                SummaryKind.Count => "datagrid.summary.count",
                SummaryKind.Sum => "datagrid.summary.sum",
                SummaryKind.Average => "datagrid.summary.average",
                SummaryKind.Min => "datagrid.summary.min",
                _ => "datagrid.summary.max",
            };
            return MaterialLocale.Text(key);
        }
    }

    /// <summary>
    /// The value of this summary over the rows of one group. Sum, Avg, Min and
    /// Max read the cells of the column as numbers and skip other cells, so an
    /// empty group of numbers gives an empty text. Count gives the row count.
    /// </summary>
    public string Value(IEnumerable<IReadOnlyList<string>> rows)
    {
        if (rows is null) return string.Empty;

        if (Kind == SummaryKind.Count)
        {
            var count = 0;
            foreach (var row in rows) count++;
            return MaterialLocale.Digits(Numbers.Digits(count));
        }

        var found = 0;
        var sum = 0.0;
        var min = 0.0;
        var max = 0.0;
        foreach (var row in rows)
        {
            var text = GridGroups.Cell(row, Column).Trim();
            if (!Numbers.TryNumber(text, out var number)) continue;

            if (found == 0)
            {
                min = number;
                max = number;
            }
            else
            {
                if (number < min) min = number;
                if (number > max) max = number;
            }

            sum += number;
            found++;
        }

        if (found == 0) return string.Empty;

        return Kind switch
        {
            SummaryKind.Sum => MaterialLocale.Digits(Numbers.Format(sum)),
            SummaryKind.Average => MaterialLocale.Digits(Numbers.Format(sum / found)),
            SummaryKind.Min => MaterialLocale.Digits(Numbers.Format(min)),
            _ => MaterialLocale.Digits(Numbers.Format(max)),
        };
    }

    /// <summary>The cell text of the summary row: the kind label, a colon and the value.</summary>
    public string Text(IEnumerable<IReadOnlyList<string>> rows)
    {
        var value = Value(rows);
        return value.Length == 0 ? string.Empty : MaterialLocale.Text("datagrid.summary", Label, value);
    }
}

/// <summary>Small helpers that both data grids use for grouped rows.</summary>
public static class GridGroups
{
    /// <summary>The text of one cell of a row, or empty when the column is outside the row.</summary>
    public static string Cell(IReadOnlyList<string> row, int column) =>
        row is not null && column >= 0 && column < row.Count && row[column] is not null ? row[column] : string.Empty;

    /// <summary>The label of a group: the key, or the text of an empty key.</summary>
    public static string Label(string key) =>
        string.IsNullOrEmpty(key) ? MaterialLocale.Text("datagrid.emptyGroup") : key;

    /// <summary>The accessible label of the button that opens or closes a group.</summary>
    public static string ToggleLabel(string key, bool collapsed) =>
        MaterialLocale.Text(collapsed ? "datagrid.expandGroup" : "datagrid.collapseGroup", Label(key));
}
