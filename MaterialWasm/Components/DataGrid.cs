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
    private readonly HashSet<DomNode> _boundRows = new();
    private readonly DomNode _body;
    private readonly DomNode _headRow;
    private readonly DomNode _count;
    private readonly DomNode _size;
    private readonly DomNode _previous;
    private readonly DomNode _next;
    private readonly List<int> _sizes = new();
    private int[] _pageSizeChoices = { 10, 25, 50, 0 };
    private readonly int _columns;
    private readonly List<string> _headers = new();
    private Func<string[], DomNode>? _details;
    private Action<string[]>? _onRowClick;
    private Action<string[]>? _onRowDoubleClick;
    private Action<string[]?>? _onSelect;
    private string[]? _selected;
    private Action<int>? _onPage;
    private Action<int>? _onPageSize;
    private Action<string>? _onSearch;
    private bool _selectRows;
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

    /// <summary>Every row in the grid, before the filter.</summary>
    public int Total => _rows.Count;

    /// <summary>How many rows a page shows. 0 means every row on one page.</summary>
    public int RowsPerPage => _pageSize;

    /// <summary>True when every row can open a detail row.</summary>
    public bool HasRowDetails => _details is not null;

    /// <summary>The row that a click selected, or null when none is selected.</summary>
    public string[]? SelectedRow => _selected;

    public DataGrid(params string[] headers) : this(0, headers)
    {
    }

    public DataGrid(int pageSize, params string[] headers)
    {
        _pageSize = pageSize < 0 ? 0 : pageSize;
        _columns = headers.Length;

        Root = Dom.Div("md-table-wrap");
        Element = Dom.Create("table", "md-table");
        ControlSizeCss.ApplyDefault(Element);

        var head = Dom.Create("thead");
        _headRow = Dom.Create("tr");
        foreach (var header in headers)
        {
            _headers.Add(header);
            var cell = Dom.Create("th", string.Empty, header);
            cell.SetAttr("scope", "col");
            _headRow.Add(cell);
        }
        head.Add(_headRow);

        _body = Dom.Create("tbody");
        Element.Add(head, _body);
        Root.Add(Element);

        _count = Dom.Span("md-datagrid__count");

        // The user picks how many rows to show, so the footer holds the range,
        // the count of every row and the two page buttons.
        _size = Dom.Create("select", "md-datagrid__size-select");
        _size.Aria("label", "Rows per page");
        _size.OnValue("change", text =>
        {
            if (!int.TryParse(text, out var size) || size == _pageSize) return;
            PageSize(size);
            _onPageSize?.Invoke(_pageSize);
        });

        var sizeWrap = Dom.Div("md-datagrid__size");
        sizeWrap.Add(Dom.Span("md-datagrid__size-label", "Rows"), _size);

        _previous = new Button("Previous", ButtonVariant.Text, () => Step(-1)).Root;
        _next = new Button("Next", ButtonVariant.Text, () => Step(1)).Root;

        var footer = Dom.Div("md-datagrid__footer");
        footer.Add(_count, sizeWrap, _previous, _next);
        Root.Add(footer);

        RebuildSizes();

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
        _selected = null;
        foreach (var row in rows) _rows.Add(row);
        Filter();
        return this;
    }

    /// <summary>Scales the grid, with small, normal and large.</summary>
    public DataGrid Size(ControlSize size)
    {
        ControlSizeCss.Apply(Element, size);
        return this;
    }

    public DataGrid Small() => Size(ControlSize.Small);

    public DataGrid Large() => Size(ControlSize.Large);

    /// <summary>Sets the height of every row, in pixels. 0 or less goes back to the default.</summary>
    public DataGrid RowHeight(int pixels)
    {
        var fixedRows = pixels > 0;
        Element.ToggleClass("md-table--fixed-rows", fixedRows);
        Element.Style("--md-row-height", fixedRows ? Numbers.Digits(pixels) + "px" : string.Empty);
        return this;
    }

    /// <summary>Runs when a row is clicked or tapped, with the values of that row.</summary>
    public DataGrid OnRowClick(Action<string[]> handler)
    {
        _onRowClick = handler;
        foreach (var row in _rowNodes) BindRow(row);
        return this;
    }

    /// <summary>Runs when a row is double-clicked, with the values of that row.</summary>
    public DataGrid OnRowDoubleClick(Action<string[]> handler)
    {
        _onRowDoubleClick = handler;
        foreach (var row in _rowNodes) BindRow(row);
        return this;
    }

    /// <summary>
    /// Turns a click into a single-row selection. The handler receives the values
    /// of the row that is now selected, or null after <see cref="ClearSelection"/>.
    /// A new page or filter keeps the selection; <see cref="SetRows"/> clears it.
    /// </summary>
    public DataGrid SelectableRows(Action<string[]?>? onChanged = null)
    {
        _selectRows = true;
        _onSelect = onChanged;
        foreach (var row in _rowNodes) BindRow(row);
        ApplySelection();
        return this;
    }

    public DataGrid ClearSelection()
    {
        if (_selected is null) return this;

        _selected = null;
        ApplySelection();
        _onSelect?.Invoke(null);
        return this;
    }

    /// <summary>A page size of 0 shows every row on one page.</summary>
    public DataGrid PageSize(int size)
    {
        var next = size < 0 ? 0 : size;
        if (next == _pageSize) return this;

        _pageSize = next;
        RebuildSizes();
        Filter();
        return this;
    }

    /// <summary>
    /// Sets the numbers of rows that the footer select offers. 0 is "All", and
    /// the size in use is always one of them.
    /// </summary>
    public DataGrid PageSizes(params int[] sizes)
    {
        if (sizes is not null && sizes.Length > 0) _pageSizeChoices = sizes;
        RebuildSizes(true);
        return this;
    }

    /// <summary>Runs when the user picks another number of rows per page.</summary>
    public DataGrid OnPageSize(Action<int> handler)
    {
        _onPageSize = handler;
        return this;
    }

    /// <summary>Shows only the rows that hold the text in one cell.</summary>
    public DataGrid Search(string text)
    {
        _query = (text ?? string.Empty).Trim();
        Filter();
        _onSearch?.Invoke(_query);
        return this;
    }

    /// <summary>Runs after the page changes, with the new page number.</summary>
    public DataGrid OnPage(Action<int> handler)
    {
        _onPage = handler;
        return this;
    }

    /// <summary>Runs after <see cref="Search"/> filters the rows, with the trimmed text.</summary>
    public DataGrid OnSearch(Action<string> handler)
    {
        _onSearch = handler;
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
        _onPage?.Invoke(_page);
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

                BindRow(row);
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
                if (on && value < _headers.Count && _headers[value].Length > 0) cells[c].SetAttr("data-label", _headers[value]);
                else cells[c].RemoveAttr("data-label");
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

        _count.SetText(_shown.Count == 0
            ? "No rows"
            : Numbers.Digits(start + 1) + "\u2013" + Numbers.Digits(end) + " of " + Numbers.Digits(_shown.Count) + " rows");
        _size.Value = Numbers.Digits(_pageSize);
        _previous.SetDisabled(_page <= 1);
        _next.SetDisabled(_page >= _pageCount);

        if (_selectRows) ApplySelection();
    }

    private void BindRow(DomNode row)
    {
        if (_onRowClick is null && _onRowDoubleClick is null && !_selectRows) return;
        if (!_boundRows.Add(row)) return;

        row.On("click", () => RowClicked(row, false));
        row.On("dblclick", () => RowClicked(row, true));
    }

    private void RowClicked(DomNode row, bool twice)
    {
        if (!TryRowValues(row, out var values)) return;

        if (_selectRows && !twice && !ReferenceEquals(_selected, values))
        {
            _selected = values;
            ApplySelection();
            _onSelect?.Invoke(values);
        }

        if (twice) _onRowDoubleClick?.Invoke(values);
        else _onRowClick?.Invoke(values);
    }

    /// <summary>Reads the values that a pooled row shows on this page.</summary>
    private bool TryRowValues(DomNode row, out string[] values)
    {
        values = Array.Empty<string>();

        var slot = _rowNodes.IndexOf(row);
        if (slot < 0) return false;

        var start = Paging.Start(_page, _pageSize);
        var end = Paging.End(start, _pageSize, _shown.Count);
        var index = start + slot;
        if (index >= end) return false;

        values = _shown[index];
        return true;
    }

    private void ApplySelection()
    {
        var clickable = _onRowClick is not null || _selectRows;
        for (var slot = 0; slot < _rowNodes.Count; slot++)
        {
            var row = _rowNodes[slot];
            row.ToggleClass("md-table__row--clickable", clickable);
            if (!_selectRows) continue;

            var on = TryRowValues(row, out var values) && ReferenceEquals(values, _selected);
            row.ToggleClass("md-table__row--selected", on);
            row.Aria("selected", on ? "true" : "false");
        }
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

    /// <summary>
    /// Puts the sizes in the select: the ones the page named and the size in use,
    /// so the select always shows the truth.
    /// </summary>
    private void RebuildSizes(bool force = false)
    {
        if (force || !_sizes.Contains(_pageSize))
        {
            var sizes = new List<int>();
            foreach (var size in _pageSizeChoices)
            {
                if (size < 0 || sizes.Contains(size)) continue;
                sizes.Add(size);
            }
            if (!sizes.Contains(_pageSize)) sizes.Add(_pageSize);
            sizes.Sort();

            _size.SetHtml(string.Empty);
            _sizes.Clear();

            foreach (var size in sizes)
            {
                var option = Dom.Create("option", string.Empty, size == 0 ? "All" : Numbers.Digits(size));
                option.SetAttr("value", Numbers.Digits(size));
                _size.Add(option);
                _sizes.Add(size);
            }
        }

        _size.Value = Numbers.Digits(_pageSize);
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
/// <summary>A long list that makes a row when that row comes into view.</summary>
public sealed class VirtualList
{
    public DomNode Root { get; }

    public DomNode Items { get; }

    public int Count { get; }

    /// <summary>
    /// A list of <paramref name="count"/> rows in a box of <paramref name="height"/>.
    /// The page makes each row on its first look, so ten thousand rows cost about
    /// the rows in view. <paramref name="rowHeight"/> is the guess for a row that
    /// is not on the page yet; a row that is measured keeps its own height.
    /// </summary>
    public VirtualList(
        int count,
        string height = "360px",
        Func<int, DomNode>? renderItem = null,
        double rowHeight = 44)
    {
        Count = count < 0 ? 0 : count;

        Root = Dom.Div("md-vlist");
        ControlSizeCss.ApplyDefault(Root);
        Root.Style("height", height);
        Root.Role("list");

        Items = Dom.Div("md-vlist__items");
        Root.Add(Items);

        // The row count and the guess go to the page now. No row is made here.
        // The row maker stays with the list, so a removed list lets its control go.
        var hint = rowHeight > 0 ? (int)Math.Round(rowHeight) : 44;
        Root.Keep(Dom.VirtualList(Items.Handle, Count, hint,
            index => (renderItem is null ? DefaultRow(index) : renderItem(index)).Handle));
    }

    private static DomNode DefaultRow(int index) =>
        Dom.Div("md-vlist__row")
            .Role("listitem")
            .Add(Dom.Span("md-vlist__text", "Row " + Numbers.Digits(index + 1)));
}
