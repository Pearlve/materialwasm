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
    private readonly List<DomNode> _detailRows = new();
    private readonly List<DomNode> _detailCells = new();
    private readonly List<DomNode?> _detailBodies = new();
    private readonly List<DomNode> _expandButtons = new();
    private readonly List<bool> _detailOpen = new();
    private readonly DomNode _body;
    private readonly DomNode _headRow;
    private readonly DomNode _count;
    private readonly DomNode _previous;
    private readonly DomNode _next;
    private readonly int _columns;
    private Func<string[], DomNode>? _details;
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

    /// <summary>True when every row can open a detail row.</summary>
    public bool HasRowDetails => _details is not null;

    public DataGrid(params string[] headers) : this(0, headers)
    {
    }

    public DataGrid(int pageSize, params string[] headers)
    {
        _pageSize = pageSize < 0 ? 0 : pageSize;
        _columns = headers.Length;

        Root = Dom.Div("md-table-wrap");
        Element = Dom.Create("table", "md-table");

        var head = Dom.Create("thead");
        _headRow = Dom.Create("tr");
        foreach (var header in headers)
        {
            var cell = Dom.Create("th", string.Empty, header);
            cell.SetAttr("scope", "col");
            _headRow.Add(cell);
        }
        head.Add(_headRow);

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

    /// <summary>
    /// Gives every row a chevron that opens a detail row under it. The build
    /// function runs each time a row opens, so the detail always matches the
    /// values on screen. A new page or filter closes the open detail.
    /// </summary>
    public DataGrid Details(Func<string[], DomNode> build)
    {
        if (_details is not null || build is null) return this;
        _details = build;

        var head = Dom.Create("th", "md-table__expand-cell");
        head.SetAttr("scope", "col").Aria("label", "Row details");
        _headRow.Prepend(head);
        Element.Class("md-datagrid--details");

        ClearRows();
        Render();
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
        _pageCount = Paging.PageCount(_shown.Count, _pageSize);
        if (_page > _pageCount) _page = _pageCount;

        var start = Paging.Start(_page, _pageSize);
        var end = Paging.End(start, _pageSize, _shown.Count);

        // With details on, the first cell of a row is the chevron, so every
        // value moves one place right.
        var offset = _details is null ? 0 : 1;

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

                if (_details is not null)
                {
                    var expander = AddExpander(row);
                    row.Add(expander);
                    cells.Add(expander);
                    AddDetailRow(row);
                }
            }

            while (cells.Count < values.Length + offset)
            {
                var cell = Dom.Create("td");
                row.Add(cell);
                cells.Add(cell);
            }

            for (var c = offset; c < cells.Count; c++)
            {
                var value = c - offset;
                var on = value < values.Length;
                cells[c].SetText(on ? values[value] : string.Empty);
                cells[c].Style("display", on ? string.Empty : "none");
            }

            // The row under an open detail changes with the page or filter, so
            // the detail closes.
            if (_details is not null) SetDetail(used, false);

            // The hidden attribute keeps the spare rows out of the banded count.
            row.RemoveAttr("hidden");
            used++;
        }

        for (var i = used; i < _rowNodes.Count; i++)
        {
            _rowNodes[i].SetAttr("hidden", string.Empty);
            if (_details is not null) SetDetail(i, false);
        }

        _count.SetText(Numbers.Digits(end) + " of " + Numbers.Digits(_shown.Count) + " rows");
        _previous.SetDisabled(_page <= 1);
        _next.SetDisabled(_page >= _pageCount);
    }

    /// <summary>Makes the chevron cell of a row and its click handler.</summary>
    private DomNode AddExpander(DomNode row)
    {
        var cell = Dom.Create("td", "md-table__expand-cell");
        var button = Dom.Create("button", "md-table__expand");
        button.SetAttr("type", "button").Aria("label", "Show row details").Aria("expanded", "false");
        button.Add(Icons.Create("chevron_right", "md-icon md-table__expand-icon"));
        button.On("click", () => ToggleDetail(row));
        cell.Add(button);
        _expandButtons.Add(button);
        return cell;
    }

    /// <summary>Puts the closed detail row right under its row.</summary>
    private void AddDetailRow(DomNode row)
    {
        var details = Dom.Create("tr", "md-table__details");
        var cell = Dom.Create("td", "md-table__details-cell");
        cell.SetAttr("colspan", Numbers.Digits(_columns + 1));
        details.Add(cell);
        details.SetAttr("hidden", string.Empty);
        Dom.InsertAfter(_body.Handle, details.Handle, row.Handle);

        _detailRows.Add(details);
        _detailCells.Add(cell);
        _detailBodies.Add(null);
        _detailOpen.Add(false);
    }

    private void ToggleDetail(DomNode row)
    {
        var slot = _rowNodes.IndexOf(row);
        if (slot < 0 || _details is null) return;

        var start = Paging.Start(_page, _pageSize);
        var end = Paging.End(start, _pageSize, _shown.Count);
        var index = start + slot;
        if (index >= end) return;

        SetDetail(slot, !_detailOpen[slot], _shown[index]);
    }

    private void SetDetail(int slot, bool open, string[]? values = null)
    {
        var details = _detailRows[slot];
        _detailOpen[slot] = open;

        if (open && _detailBodies[slot] is null && values is not null && _details is not null)
        {
            var body = _details(values);
            _detailCells[slot].Add(body);
            _detailBodies[slot] = body;
        }

        if (open)
        {
            details.RemoveAttr("hidden");
        }
        else
        {
            details.SetAttr("hidden", string.Empty);

            // The content is built again on the next open, with the values of
            // that page.
            var body = _detailBodies[slot];
            if (body is not null)
            {
                body.Dispose();
                body.Remove();
                _detailBodies[slot] = null;
            }
        }

        _expandButtons[slot]
            .ToggleClass("md-table__expand--open", open)
            .Aria("expanded", open ? "true" : "false")
            .Aria("label", open ? "Hide row details" : "Show row details");
    }

    /// <summary>Frees the pooled rows, so a new column can start from scratch.</summary>
    private void ClearRows()
    {
        foreach (var row in _rowNodes) row.Remove();
        foreach (var details in _detailRows) details.Remove();

        _rowNodes.Clear();
        _rowCells.Clear();
        _detailRows.Clear();
        _detailCells.Clear();
        _detailBodies.Clear();
        _detailOpen.Clear();
        _expandButtons.Clear();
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
