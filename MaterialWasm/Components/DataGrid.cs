using System;
using System.Collections.Generic;

namespace MaterialWasm;

/// <summary>A table with a text filter and pages.</summary>
public sealed class DataGrid
{
    private readonly List<string[]> _rows = new();
    private readonly List<string[]> _shown = new();
    private readonly List<DomNode> _rowNodes = new();
    private readonly List<List<DomNode>> _rowCells = new();
    private readonly DomNode _body;
    private readonly DomNode _count;
    private readonly DomNode _previous;
    private readonly DomNode _next;
    private string _query = string.Empty;
    private int _pageSize;
    private int _page = 1;
    private int _pageCount = 1;

    public DomNode Root { get; }

    public DomNode Element { get; }

    public int RowCount => _rows.Count;

    /// <summary>Rows that pass the filter.</summary>
    public int Count => _shown.Count;

    public int Page => _page;

    public int PageCount => _pageCount;

    public DataGrid(params string[] headers) : this(0, headers)
    {
    }

    public DataGrid(int pageSize, params string[] headers)
    {
        _pageSize = pageSize < 0 ? 0 : pageSize;

        Root = Dom.Div("md-table-wrap");
        Element = Dom.Create("table", "md-table");

        var head = Dom.Create("thead");
        var headRow = Dom.Create("tr");
        foreach (var header in headers)
        {
            var cell = Dom.Create("th", string.Empty, header);
            cell.SetAttr("scope", "col");
            headRow.Add(cell);
        }
        head.Add(headRow);

        _body = Dom.Create("tbody");
        Element.Add(head, _body);
        Root.Add(Element);

        _count = Dom.Span("md-datagrid__count");
        _previous = new Button("Previous", ButtonVariant.Text, () => Step(-1)).Root;
        _next = new Button("Next", ButtonVariant.Text, () => Step(1)).Root;

        var footer = Dom.Div("md-datagrid__footer");
        footer.Add(_count, _previous, _next);
        Root.Add(footer);

        Render();
    }

    public DataGrid AddRow(params string[] cells)
    {
        _rows.Add(cells);
        Filter();
        return this;
    }

    public DataGrid SetRows(IEnumerable<string[]> rows)
    {
        _rows.Clear();
        foreach (var row in rows) _rows.Add(row);
        Filter();
        return this;
    }

    /// <summary>A page size of 0 shows every row on one page.</summary>
    public DataGrid PageSize(int size)
    {
        _pageSize = size < 0 ? 0 : size;
        Filter();
        return this;
    }

    /// <summary>Shows only the rows that hold the text in one cell.</summary>
    public DataGrid Search(string text)
    {
        _query = (text ?? string.Empty).Trim();
        Filter();
        return this;
    }

    public DataGrid Next() => Step(1);

    public DataGrid Previous() => Step(-1);

    private DataGrid Step(int delta)
    {
        var page = _page + delta;
        if (page < 1 || page > _pageCount) return this;

        _page = page;
        Render();
        return this;
    }

    private void Filter()
    {
        _shown.Clear();
        foreach (var row in _rows)
        {
            if (_query.Length == 0 || Matches(row)) _shown.Add(row);
        }

        _page = 1;
        Render();
    }

    private bool Matches(string[] row)
    {
        foreach (var cell in row)
        {
            if (cell is not null && cell.Contains(_query, StringComparison.OrdinalIgnoreCase)) return true;
        }
        return false;
    }

    private void Render()
    {
        _pageCount = _pageSize > 0 ? (_shown.Count + _pageSize - 1) / _pageSize : 1;
        if (_pageCount < 1) _pageCount = 1;
        if (_page > _pageCount) _page = _pageCount;

        var start = _pageSize > 0 ? (_page - 1) * _pageSize : 0;
        var end = _pageSize > 0 ? Math.Min(start + _pageSize, _shown.Count) : _shown.Count;

        // Row nodes are made once and used again for the next page or filter, so
        // a fast search adds no node.
        var used = 0;
        for (var i = start; i < end; i++)
        {
            var values = _shown[i];
            DomNode row;
            List<DomNode> cells;

            if (used < _rowNodes.Count)
            {
                row = _rowNodes[used];
                cells = _rowCells[used];
            }
            else
            {
                row = Dom.Create("tr");
                cells = new List<DomNode>();
                _rowNodes.Add(row);
                _rowCells.Add(cells);
                _body.Add(row);
            }

            while (cells.Count < values.Length)
            {
                var cell = Dom.Create("td");
                row.Add(cell);
                cells.Add(cell);
            }

            for (var c = 0; c < cells.Count; c++)
            {
                var on = c < values.Length;
                cells[c].SetText(on ? values[c] : string.Empty);
                cells[c].Style("display", on ? string.Empty : "none");
            }

            // The hidden attribute keeps the spare rows out of the banded count.
            row.RemoveAttr("hidden");
            used++;
        }

        for (var i = used; i < _rowNodes.Count; i++) _rowNodes[i].SetAttr("hidden", string.Empty);

        _count.SetText(Numbers.Digits(end) + " of " + Numbers.Digits(_shown.Count) + " rows");
        _previous.SetDisabled(_page <= 1);
        _next.SetDisabled(_page >= _pageCount);
    }
}

/// <summary>
/// A long list in a scroll box. Every row is a node, but the browser skips
/// layout and paint for the rows off the screen, so a long list stays cheap.
/// </summary>
public sealed class VirtualList
{
    public DomNode Root { get; }

    public DomNode Items { get; }

    public int Count { get; }

    public VirtualList(
        int count,
        string height = "360px",
        Func<int, DomNode>? renderItem = null,
        double rowHeight = 44)
    {
        Count = count < 0 ? 0 : count;

        Root = Dom.Div("md-vlist");
        Root.Style("height", height);
        Root.Role("list");

        Items = Dom.Div("md-vlist__items");
        Root.Add(Items);

        var size = "auto " + Numbers.Digits((long)rowHeight) + "px";

        for (var i = 0; i < Count; i++)
        {
            var row = Dom.Div("md-vlist__row");
            row.Role("listitem");
            row.Style("contain-intrinsic-size", size);
            row.Add(renderItem is null ? Dom.Span("md-vlist__text", "Row " + Numbers.Digits(i + 1)) : renderItem(i));
            Items.Add(row);
        }
    }
}
