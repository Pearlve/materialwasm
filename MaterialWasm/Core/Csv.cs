using System;
using System.Collections.Generic;
using System.Text;

namespace MaterialWasm;

/// <summary>Turns rows of text into comma-separated text for a spreadsheet.</summary>
public static class Csv
{
    private static readonly char[] Special = { ',', '"', '\r', '\n' };

    /// <summary>
    /// Builds CSV text with the headers and rows. Cells with a comma, a quote or
    /// a line break are quoted. A cell that starts with a formula sign is
    /// prefixed with an apostrophe, unless <paramref name="guardFormulas"/> is false.
    /// </summary>
    public static string Build(
        IReadOnlyList<string>? headers,
        IEnumerable<IReadOnlyList<string>>? rows,
        bool guardFormulas = true)
    {
        var items = new List<IReadOnlyList<string>>();
        if (rows is not null)
        {
            foreach (var row in rows)
            {
                if (row is not null) items.Add(row);
            }
        }

        var columns = headers is null ? 0 : headers.Count;
        foreach (var row in items)
        {
            if (row.Count > columns) columns = row.Count;
        }

        if (columns == 0) return string.Empty;

        var lines = new List<string>();
        if (headers is not null && headers.Count > 0)
        {
            var line = new StringBuilder();
            for (var c = 0; c < columns; c++)
            {
                if (c > 0) line.Append(',');
                line.Append(Escape(c < headers.Count ? headers[c] : string.Empty, guardFormulas));
            }
            lines.Add(line.ToString());
        }

        foreach (var row in items)
        {
            var line = new StringBuilder();
            for (var c = 0; c < columns; c++)
            {
                if (c > 0) line.Append(',');
                line.Append(Escape(c < row.Count ? row[c] : string.Empty, guardFormulas));
            }
            lines.Add(line.ToString());
        }

        return string.Join("\r\n", lines);
    }

    private static string Escape(string? value, bool guardFormulas)
    {
        var text = value ?? string.Empty;
        if (text.Length == 0) return text;

        if (guardFormulas && (text[0] == '=' || text[0] == '+' || text[0] == '-' || text[0] == '@'))
            text = "'" + text;

        if (text.IndexOfAny(Special) < 0) return text;

        return "\"" + text.Replace("\"", "\"\"") + "\"";
    }
}
