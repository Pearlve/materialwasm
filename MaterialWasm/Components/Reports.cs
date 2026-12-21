using System;
using System.Collections.Generic;

namespace MaterialWasm;

/// <summary>
/// A viewer for an RDLC report. The control draws the report definition with
/// the data you give it, as pages of paper in the page. It needs no server and
/// no report engine: the definition text and the rows travel with the page.
/// </summary>
public sealed class ReportViewer
{
    private string _definition = string.Empty;
    private string _label = "Report";
    private string _empty = "No report to show.";
    private IReadOnlyDictionary<string, string>? _parameters;
    private IReadOnlyList<string>? _columns;
    private IReadOnlyList<string[]>? _rows;

    /// <summary>The box that holds the report pages.</summary>
    public DomNode Root { get; }

    public ReportViewer(string? definition)
    {
        _definition = definition ?? string.Empty;
        Root = Dom.Div("md-report");
        ControlSizeCss.ApplyDefault(Root);
        Root.Role("region").Aria("label", _label);
        Draw();
    }

    public ReportViewer(string? definition, params string[] columns) : this(definition)
    {
        if (columns is not null && columns.Length > 0) Columns(columns);
    }

    /// <summary>Sets the text of the .rdlc file and draws the report again.</summary>
    public ReportViewer SetDefinition(string? definition)
    {
        var next = definition ?? string.Empty;
        if (next.Equals(_definition, StringComparison.Ordinal)) return this;
        _definition = next;
        Draw();
        return this;
    }

    /// <summary>Sets the field names of the rows. No names uses the fields of the report in their order.</summary>
    public ReportViewer Columns(params string[] columns)
    {
        _columns = columns is not null && columns.Length > 0 ? columns : null;
        Draw();
        return this;
    }

    /// <summary>Sets the data rows, each with one text for each field.</summary>
    public ReportViewer Rows(params string[][] rows)
    {
        _rows = rows;
        Draw();
        return this;
    }

    /// <summary>Sets the values of the report parameters, by name.</summary>
    public ReportViewer Parameters(IReadOnlyDictionary<string, string>? parameters)
    {
        _parameters = parameters;
        Draw();
        return this;
    }

    /// <summary>Sets one value of a report parameter.</summary>
    public ReportViewer Parameter(string name, string value)
    {
        Dictionary<string, string>? copy = null;
        if (_parameters is not null)
        {
            copy = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
            foreach (var pair in _parameters) copy[pair.Key] = pair.Value;
        }
        copy ??= new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
        copy[name ?? string.Empty] = value ?? string.Empty;
        _parameters = copy;
        Draw();
        return this;
    }

    /// <summary>A name for the viewer, which a reader hears.</summary>
    public ReportViewer Label(string label)
    {
        _label = string.IsNullOrWhiteSpace(label) ? "Report" : label;
        Root.Aria("label", _label);
        return this;
    }

    /// <summary>The text that shows when there is no report to draw.</summary>
    public ReportViewer EmptyText(string text)
    {
        _empty = string.IsNullOrWhiteSpace(text) ? "No report to show." : text;
        Draw();
        return this;
    }

    /// <summary>Sets the size of the control.</summary>
    public ReportViewer Size(ControlSize size)
    {
        ControlSizeCss.Apply(Root, size);
        return this;
    }

    public ReportViewer Small() => Size(ControlSize.Small);

    public ReportViewer Large() => Size(ControlSize.Large);

    /// <summary>Draws the report again, with the definition, rows and parameters it now holds.</summary>
    public ReportViewer Draw()
    {
        var html = Rdl.Render(_definition, _parameters, _columns, _rows);
        if (html.Length == 0) html = "<p class=\"md-report__empty\">" + RdlHtml.Escape(_empty) + "</p>";
        Root.SetHtml(html);
        return this;
    }

    /// <summary>Takes the viewer off the page.</summary>
    public ReportViewer Remove()
    {
        Root.Remove();
        return this;
    }
}
