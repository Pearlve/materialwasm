using System;
using System.Collections.Generic;

namespace MaterialWasm;

/// <summary>A Material card. Content is added in call order.</summary>
public sealed class Card
{
    private DomNode? _content;

    public DomNode Root { get; }

    public DomNode Content
    {
        get
        {
            if (_content is null)
            {
                _content = Dom.Div("md-card__content");
                Root.Add(_content);
            }
            return _content;
        }
    }

    public Card(CardVariant variant = CardVariant.Elevated, string tag = "article")
    {
        Root = Dom.Create(tag, "md-card md-card--" + VariantClass(variant));
        ControlSizeCss.ApplyDefault(Root);
    }

    public Card Media(DomNode media)
    {
        var wrap = Dom.Div("md-card__media");
        wrap.Add(media);
        Root.Add(wrap);
        return this;
    }

    public Card Image(string src, string alt)
    {
        var image = Dom.Create("img", "md-card__image");
        image.SetAttr("src", src).SetAttr("alt", alt).SetAttr("loading", "lazy");
        return Media(image);
    }

    public Card Title(string text)
    {
        Content.Add(Dom.Create("h3", "md-card__title", text));
        return this;
    }

    public Card Subtitle(string text)
    {
        Content.Add(Dom.Span("md-card__subtitle", text));
        return this;
    }

    public Card Body(string text)
    {
        Content.Add(Dom.Paragraph("md-card__body", text));
        return this;
    }

    public Card Body(DomNode node)
    {
        Content.Add(node);
        return this;
    }

    public Card Actions(params DomNode[] actions)
    {
        var bar = Dom.Div("md-card__actions");
        foreach (var action in actions) bar.Add(action);
        Root.Add(bar);
        return this;
    }

    public Card Id(string id)
    {
        Root.Id(id);
        return this;
    }

    private static string VariantClass(CardVariant variant) => variant switch
    {
        CardVariant.Filled => "filled",
        CardVariant.Outlined => "outlined",
        _ => "elevated",
    };

    /// <summary>Sets the size of the control.</summary>
    public Card Size(ControlSize size)
    {
        ControlSizeCss.Apply(Root, size);
        return this;
    }

}

/// <summary>A single list row with optional leading icon and trailing node.</summary>
public sealed class ListItem
{
    public DomNode Root { get; }

    public ListItem(string headline, string? supporting = null, string? leadingIcon = null, DomNode? trailing = null, Action? onClick = null)
    {
        Root = Dom.Create(onClick is not null ? "button" : "div", "md-list-item");
        ControlSizeCss.ApplyDefault(Root);
        if (onClick is not null)
        {
            Root.SetAttr("type", "button");
            Root.On("click", onClick);
        }

        if (leadingIcon is not null) Root.Add(Icons.Create(leadingIcon, "md-icon md-list-item__leading"));

        var text = Dom.Div("md-list-item__text");
        text.Add(Dom.Span("md-list-item__headline", headline));
        if (supporting is not null) text.Add(Dom.Span("md-list-item__support", supporting));
        Root.Add(text);

        if (trailing is not null) Root.Add(trailing);
    }
}

/// <summary>A vertical Material list.</summary>
public sealed class MaterialList
{
    public DomNode Root { get; }

    public MaterialList()
    {
        Root = Dom.Div("md-list");
        ControlSizeCss.ApplyDefault(Root);
    }

    public MaterialList Add(ListItem item)
    {
        Root.Add(item.Root);
        return this;
    }

    public MaterialList Add(DomNode node)
    {
        Root.Add(node);
        return this;
    }

    /// <summary>Scales the rows, with small, normal and large.</summary>
    public MaterialList Size(ControlSize size)
    {
        ControlSizeCss.Apply(Root, size);
        return this;
    }

    public MaterialList Small() => Size(ControlSize.Small);

    public MaterialList Large() => Size(ControlSize.Large);
}

/// <summary>A table with a header row and string or node cells.</summary>
public sealed class Table
{
    private readonly List<string> _headers = new();
    private readonly List<DomNode> _headCells = new();
    private readonly List<DomNode> _sortIcons = new();
    private readonly List<DomNode> _sortButtons = new();
    private readonly List<DomNode> _rows = new();
    private readonly List<(DomNode Row, DomNode Check)> _rowChecks = new();
    private readonly List<RowDetails> _detailList = new();
    private readonly Dictionary<DomNode, DomNode> _expandCells = new();
    private readonly HashSet<DomNode> _boundRows = new();
    // Rows that left a plain table wait here, with their cells, so a table that
    // adds and removes rows reuses the row nodes and their cells instead of
    // making new ones each time. Only a plain row pools: a row that carries a
    // check or an expander holds a control a reuse would have to rebuild.
    private readonly List<DomNode> _rowPool = new();
    private readonly Dictionary<DomNode, List<DomNode>> _rowCells = new();
    private readonly DomNode _headRow;
    private DomNode? _selectAll;
    private DomNode? _selectedRow;
    private Action<DomNode>? _onRowClick;
    private Action<DomNode>? _onRowDoubleClick;
    private Action<DomNode?>? _onSelect;
    private bool _selectable;
    private bool _selectRows;
    private bool _details;
    private DomNode? _expandHead;
    private int _detailId;
    private int _sortColumn = -1;
    private bool _sortAscending = true;
    private Action<int>? _onSelection;
    private Action<int, bool>? _onSort;

    public DomNode Root { get; }

    public DomNode Element { get; }

    public DomNode Body { get; }

    public Table(params string[] headers)
    {
        Root = Dom.Div("md-table-wrap");
        Element = Dom.Create("table", "md-table");
        ControlSizeCss.ApplyDefault(Element);

        var head = Dom.Create("thead");
        _headRow = Dom.Create("tr");
        foreach (var header in headers)
        {
            _headers.Add(header);
            var cell = Dom.Create("th");
            cell.SetAttr("scope", "col").SetText(header);
            _headRow.Add(cell);
            _headCells.Add(cell);
        }
        head.Add(_headRow);

        Body = Dom.Create("tbody");
        Element.Add(head, Body);
        Root.Add(Element);
        Root.Keep(MaterialLocale.Listen(ApplyLocale));
    }

    /// <summary>Turns every header into a button that sorts the rows.</summary>
    public Table Sortable()
    {
        for (var i = 0; i < _headCells.Count; i++)
        {
            var index = i;
            var cell = _headCells[i];
            cell.SetText(null);

            var button = Dom.Create("button", "md-table__sort");
            button.SetAttr("type", "button");
            button.Add(Dom.Span("md-table__sort-label", _headers[i]));
            var icon = Icons.Create("unfold_more", "md-icon md-table__sort-icon");
            button.Add(icon);
            button.On("click", () => SortBy(index));

            cell.Add(button);
            cell.SetAttr("aria-sort", "none");
            _sortButtons.Add(button);
            _sortIcons.Add(icon);
        }
        return this;
    }

    /// <summary>
    /// Runs after a header sorts the rows, with the column number and the
    /// direction. A page that sorts on the server uses it instead of the local
    /// sort.
    /// </summary>
    public Table OnSort(Action<int, bool> handler)
    {
        _onSort = handler;
        return this;
    }

    /// <summary>Adds a checkbox column. The handler receives the selected row count.</summary>
    public Table Selectable(Action<int>? onSelectionChanged = null)
    {
        if (_selectable) return this;
        _selectable = true;
        _onSelection = onSelectionChanged;

        var head = Dom.Create("th", "md-table__select-cell");
        head.SetAttr("scope", "col");
        _selectAll = Dom.Create("input", "md-table__check");
        _selectAll.SetAttr("type", "checkbox").Aria("label", "Select all rows");
        _selectAll.OnChecked("change", on =>
        {
            foreach (var pair in _rowChecks)
            {
                pair.Check.Checked = on;
                pair.Row.ToggleClass("md-table__row--selected", on);
            }
            NotifySelection();
        });
        head.Add(_selectAll);
        _headRow.Prepend(head);

        foreach (var row in _rows) AddCheckCell(row);
        return this;
    }

    public DomNode AddRow(params string[] cells)
    {
        // A plain table reuses the row it removed, with its cells; a table that
        // carries a check or an expander makes a new row, because the row holds
        // a control a reuse would have to rebuild.
        if (!_details && !_selectable && !_selectRows) return PooledRow(cells);

        var row = Dom.Create("tr");
        if (_details) AddExpandCell(row);
        if (_selectable) AddCheckCell(row);
        for (var i = 0; i < cells.Length; i++)
        {
            var cell = Dom.Create("td");
            if (i < _headers.Count) cell.SetAttr("data-label", _headers[i]);
            cell.SetText(cells[i]);
            row.Add(cell);
        }
        Body.Add(row);
        _rows.Add(row);
        BindRow(row);
        return row;
    }

    /// <summary>Adds a row to a plain table, reusing a row it removed and its cells.</summary>
    private DomNode PooledRow(string[] cells)
    {
        var row = RentRow();
        var rowCells = CellsOf(row);

        while (rowCells.Count > cells.Length)
        {
            var spare = rowCells[rowCells.Count - 1];
            rowCells.RemoveAt(rowCells.Count - 1);
            spare.Remove();
        }
        while (rowCells.Count < cells.Length)
        {
            var cell = Dom.Create("td");
            row.Add(cell);
            rowCells.Add(cell);
        }

        for (var i = 0; i < cells.Length; i++)
        {
            var cell = rowCells[i];
            if (i < _headers.Count) cell.SetAttr("data-label", _headers[i]);
            else cell.RemoveAttr("data-label");
            cell.SetText(cells[i]);
        }

        Body.Add(row);
        _rows.Add(row);
        BindRow(row);
        return row;
    }

    /// <summary>A row that left the table, or a new one.</summary>
    private DomNode RentRow()
    {
        if (_rowPool.Count > 0)
        {
            var row = _rowPool[_rowPool.Count - 1];
            _rowPool.RemoveAt(_rowPool.Count - 1);
            return row;
        }
        return Dom.Create("tr");
    }

    /// <summary>The cells of a row, made once and kept for the next reuse.</summary>
    private List<DomNode> CellsOf(DomNode row)
    {
        if (_rowCells.TryGetValue(row, out var cells)) return cells;
        cells = new List<DomNode>();
        _rowCells[row] = cells;
        return cells;
    }

    public DomNode AddRow(params DomNode[] cells)
    {
        var row = Dom.Create("tr");
        if (_details) AddExpandCell(row);
        if (_selectable) AddCheckCell(row);
        for (var i = 0; i < cells.Length; i++)
        {
            var cell = Dom.Create("td");
            if (i < _headers.Count) cell.SetAttr("data-label", _headers[i]);
            cell.Add(cells[i]);
            row.Add(cell);
        }
        Body.Add(row);
        _rows.Add(row);
        BindRow(row);
        return row;
    }

    /// <summary>
    /// Takes a row off the table and frees the handler of its checkbox, so a
    /// table that changes its rows does not keep them.
    /// </summary>
    public Table RemoveRow(DomNode row)
    {
        _rows.Remove(row);

        for (var i = _rowChecks.Count - 1; i >= 0; i--)
        {
            if (!ReferenceEquals(_rowChecks[i].Row, row)) continue;
            _rowChecks[i].Check.Dispose();
            _rowChecks.RemoveAt(i);
        }

        for (var i = _detailList.Count - 1; i >= 0; i--)
        {
            if (!ReferenceEquals(_detailList[i].Row, row)) continue;
            _detailList[i].Remove();
            _detailList.RemoveAt(i);
        }

        _expandCells.Remove(row);
        _boundRows.Remove(row);

        if (ReferenceEquals(_selectedRow, row))
        {
            _selectedRow = null;
            _onSelect?.Invoke(null);
        }

        row.Remove();

        // A plain row goes back to the pool with its cells, so the next row of a
        // plain table reuses them. A row that carries a check or an expander, or
        // one made from nodes, is let go.
        if (!_details && !_selectable && !_selectRows && _rowCells.ContainsKey(row))
        {
            _rowPool.Add(row);
        }
        else
        {
            _rowCells.Remove(row);
        }

        NotifySelection();
        return this;
    }

    /// <summary>Scales the table, with small, normal and large.</summary>
    public Table Size(ControlSize size)
    {
        ControlSizeCss.Apply(Element, size);
        return this;
    }

    public Table Small() => Size(ControlSize.Small);

    public Table Large() => Size(ControlSize.Large);

    /// <summary>Sets the height of every row, in pixels. 0 or less goes back to the default.</summary>
    public Table RowHeight(int pixels)
    {
        var fixedRows = pixels > 0;
        Element.ToggleClass("md-table--fixed-rows", fixedRows);
        Element.Style("--md-row-height", fixedRows ? Numbers.Digits(pixels) + "px" : string.Empty);
        return this;
    }

    /// <summary>Runs when a row is clicked or tapped.</summary>
    public Table OnRowClick(Action<DomNode> handler)
    {
        _onRowClick = handler;
        foreach (var row in _rows) BindRow(row);
        return this;
    }

    /// <summary>Runs when a row is double-clicked.</summary>
    public Table OnRowDoubleClick(Action<DomNode> handler)
    {
        _onRowDoubleClick = handler;
        foreach (var row in _rows) BindRow(row);
        return this;
    }

    /// <summary>
    /// Turns a click into a single-row selection. The handler receives the row
    /// that is now selected, or null after <see cref="ClearSelection"/>. This is
    /// separate from the checkboxes of <see cref="Selectable"/>, which many rows
    /// can hold at once.
    /// </summary>
    public Table SelectableRows(Action<DomNode?>? onChanged = null)
    {
        _selectRows = true;
        _onSelect = onChanged;
        foreach (var row in _rows) BindRow(row);
        ApplySelection();
        return this;
    }

    /// <summary>The row that a click selected, or null when none is selected.</summary>
    public DomNode? SelectedRow => _selectedRow;

    public Table ClearSelection()
    {
        if (_selectedRow is null) return this;

        _selectedRow = null;
        ApplySelection();
        _onSelect?.Invoke(null);
        return this;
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
        if (_selectRows && !twice && !ReferenceEquals(_selectedRow, row))
        {
            _selectedRow = row;
            ApplySelection();
            _onSelect?.Invoke(row);
        }

        if (twice) _onRowDoubleClick?.Invoke(row);
        else _onRowClick?.Invoke(row);
    }

    private void ApplySelection()
    {
        foreach (var row in _rows)
        {
            row.ToggleClass("md-table__row--clickable", _selectRows);
            if (!_selectRows) continue;

            var on = ReferenceEquals(row, _selectedRow);
            row.ToggleClass("md-table__row--selected", on);
            row.Aria("selected", on ? "true" : "false");
        }
    }

    /// <summary>
    /// Opens a detail row under one row. The first call adds the expander column,
    /// and every row that has no details gets an empty cell in that column, so
    /// the columns stay lined up.
    /// </summary>
    public RowDetails RowDetails(DomNode row, DomNode content, bool expanded = false)
    {
        EnableDetails();
        var details = new RowDetails(this, row, content, expanded);
        _detailList.Add(details);
        return details;
    }

    /// <summary>The details of a row, or null when the row has none.</summary>
    public RowDetails? DetailOf(DomNode row)
    {
        foreach (var details in _detailList)
        {
            if (ReferenceEquals(details.Row, row)) return details;
        }
        return null;
    }

    /// <summary>The number of columns, with the select and expander cells.</summary>
    public int ColumnCount => _headCells.Count + (_selectable ? 1 : 0) + (_details ? 1 : 0);

    /// <summary>True after the first <see cref="RowDetails"/> call.</summary>
    public bool HasRowDetails => _details;

    private void EnableDetails()
    {
        if (_details) return;
        _details = true;
        Element.Class("md-table--details");

        var head = Dom.Create("th", "md-table__expand-cell");
        head.SetAttr("scope", "col").Aria("label", MaterialLocale.Text("datagrid.rowDetails"));
        _headRow.Prepend(head);
        _expandHead = head;

        foreach (var row in _rows) AddExpandCell(row);
    }

    /// <summary>Writes the row details labels in the locale in use.</summary>
    private void ApplyLocale()
    {
        _expandHead?.Aria("label", MaterialLocale.Text("datagrid.rowDetails"));
        foreach (var details in _detailList) details.ApplyLocale();
    }

    /// <summary>Gives a row its expander cell, or returns the one it has.</summary>
    private DomNode AddExpandCell(DomNode row)
    {
        if (_expandCells.TryGetValue(row, out var cell)) return cell;

        cell = Dom.Create("td", "md-table__expand-cell");
        row.Prepend(cell);
        _expandCells.Add(row, cell);
        return cell;
    }

    internal DomNode ExpandCell(DomNode row) => AddExpandCell(row);

    internal string NextDetailId() => "md-row-details-" + Numbers.Digits(++_detailId);

    public Table Id(string id)
    {
        Root.Id(id);
        return this;
    }

    private void SortBy(int column)
    {
        _sortAscending = _sortColumn == column ? !_sortAscending : true;
        _sortColumn = column;
        Dom.SortTable(Element.Handle, column + (_selectable ? 1 : 0) + (_details ? 1 : 0), _sortAscending);

        // The sort leaves detail rows alone, so each one goes back under its row.
        foreach (var details in _detailList)
        {
            Dom.InsertAfter(Body.Handle, details.Root.Handle, details.Row.Handle);
        }

        for (var i = 0; i < _sortButtons.Count; i++)
        {
            var active = i == column;
            _sortButtons[i].ToggleClass("md-table__sort--active", active);
            _headCells[i].SetAttr("aria-sort", active ? (_sortAscending ? "ascending" : "descending") : "none");
            _sortIcons[i].SetHtml(Icons.Svg(active ? (_sortAscending ? "arrow_upward" : "arrow_downward") : "unfold_more"));
        }

        _onSort?.Invoke(column, _sortAscending);
    }

    private void AddCheckCell(DomNode row)
    {
        var cell = Dom.Create("td", "md-table__select-cell");
        var check = Dom.Create("input", "md-table__check");
        check.SetAttr("type", "checkbox").Aria("label", "Select row");
        check.OnChecked("change", on =>
        {
            row.ToggleClass("md-table__row--selected", on);
            NotifySelection();
        });
        cell.Add(check);
        row.Prepend(cell);
        _rowChecks.Add((row, check));
    }

    private void NotifySelection()
    {
        var count = 0;
        foreach (var pair in _rowChecks)
        {
            if (pair.Check.Checked) count++;
        }

        if (_selectAll is not null) _selectAll.Checked = count > 0 && count == _rowChecks.Count;
        _onSelection?.Invoke(count);
    }
}

/// <summary>
/// A detail row that opens under a table row. The chevron in that row opens it,
/// and the detail row spans every column.
/// </summary>
public sealed class RowDetails
{
    private readonly DomNode _toggle;
    private bool _open;

    /// <summary>The <c>tr</c> that holds the details.</summary>
    public DomNode Root { get; }

    /// <summary>The row that the details belong to.</summary>
    public DomNode Row { get; }

    /// <summary>The cell inside the detail row, for more content.</summary>
    public DomNode Content { get; }

    public bool IsExpanded => _open;

    internal RowDetails(Table table, DomNode row, DomNode content, bool expanded)
    {
        Row = row;

        var id = table.NextDetailId();
        Root = Dom.Create("tr", "md-table__details");
        ControlSizeCss.ApplyDefault(Root);
        Root.Id(id);

        Content = Dom.Create("td", "md-table__details-cell");
        Content.SetAttr("colspan", Numbers.Digits(table.ColumnCount));
        Content.Add(content);
        Root.Add(Content);

        Dom.InsertAfter(table.Body.Handle, Root.Handle, row.Handle);

        _toggle = Dom.Create("button", "md-table__expand");
        _toggle.SetAttr("type", "button").SetAttr("aria-controls", id);
        _toggle.Add(Icons.Create("chevron_right", "md-icon md-table__expand-icon"));
        _toggle.On("click", () => Toggle());
        table.ExpandCell(row).Add(_toggle);

        if (expanded) Expand();
        else Collapse();
    }

    public RowDetails Toggle()
    {
        return _open ? Collapse() : Expand();
    }

    public RowDetails Expand()
    {
        _open = true;
        Root.RemoveAttr("hidden");
        _toggle.Class("md-table__expand--open")
            .Aria("expanded", "true")
            .Aria("label", MaterialLocale.Text("datagrid.hideRowDetails"));
        return this;
    }

    public RowDetails Collapse()
    {
        _open = false;
        Root.SetAttr("hidden", string.Empty);
        _toggle.RemoveClass("md-table__expand--open")
            .Aria("expanded", "false")
            .Aria("label", MaterialLocale.Text("datagrid.showRowDetails"));
        return this;
    }

    /// <summary>Writes the chevron label in the locale in use.</summary>
    internal void ApplyLocale() =>
        _toggle.Aria("label", MaterialLocale.Text(_open ? "datagrid.hideRowDetails" : "datagrid.showRowDetails"));

    /// <summary>Frees the chevron handler and takes the detail row off the table.</summary>
    public RowDetails Remove()
    {
        _toggle.Dispose();
        _toggle.Remove();
        Root.Remove();
        return this;
    }
}

/// <summary>A single-slide carousel with previous and next controls.</summary>
public sealed class Carousel
{
    private readonly DomNode[] _slides;
    private DomNode[]? _dots;
    private DomNode? _count;
    private int _index;
    private Action<int>? _onChange;

    public DomNode Root { get; }

    public Carousel(DomNode[] slides, bool controls = true)
    {
        Root = Dom.Div("md-carousel");
        ControlSizeCss.ApplyDefault(Root);
        var viewport = Dom.Div("md-carousel__viewport");
        _slides = new DomNode[slides.Length];

        for (var i = 0; i < slides.Length; i++)
        {
            var slide = Dom.Div("md-carousel__slide");
            slide.Add(slides[i]);
            _slides[i] = slide;
            viewport.Add(slide);
        }

        Root.Add(viewport);

        if (controls && slides.Length > 0)
        {
            var bar = Dom.Div("md-carousel__controls");

            var previous = new IconButton("arrow_back", "Previous slide", Previous);
            bar.Add(previous.Small().Root);

            var dots = Dom.Div("md-carousel__dots");
            _dots = new DomNode[slides.Length];
            for (var i = 0; i < slides.Length; i++)
            {
                var index = i;
                var dot = Dom.Create("button", "md-carousel__dot");
                dot.SetAttr("type", "button").Aria("label", "Go to slide " + (i + 1));
                dot.On("click", () => Select(index));
                _dots[i] = dot;
                dots.Add(dot);
            }
            bar.Add(dots);

            var next = new IconButton("arrow_forward", "Next slide", Next);
            bar.Add(next.Small().Root);

            _count = Dom.Span("md-carousel__count", "1 / " + slides.Length);
            bar.Add(_count);
            Root.Add(bar);
        }

        Apply();
    }

    public int Index => _index;

    /// <summary>Runs when another slide shows, with its number.</summary>
    public Carousel OnChange(Action<int> handler)
    {
        _onChange = handler;
        return this;
    }

    public void Select(int index)
    {
        if (_slides.Length == 0) return;
        var next = (index % _slides.Length + _slides.Length) % _slides.Length;
        if (next == _index) return;

        _index = next;
        Apply();
        _onChange?.Invoke(_index);
    }

    public void Next() => Select(_index + 1);

    public void Previous() => Select(_index - 1);

    private void Apply()
    {
        for (var i = 0; i < _slides.Length; i++)
        {
            var active = i == _index;
            _slides[i].ToggleClass("md-carousel__slide--active", active);
            _slides[i].Aria("hidden", active ? "false" : "true");
            if (_dots is not null) _dots[i].ToggleClass("md-carousel__dot--active", active);
        }

        _count?.SetText((_index + 1) + " / " + _slides.Length);
    }
}

/// <summary>A vertical timeline of events or steps.</summary>
public sealed class Timeline
{
    public DomNode Root { get; }

    public Timeline()
    {
        Root = Dom.Create("ol", "md-timeline");
        ControlSizeCss.ApplyDefault(Root);
    }

    public Timeline Add(string title, string? time = null, string? body = null, string? icon = null, bool done = false)
    {
        var item = Dom.Create("li", done ? "md-timeline__item md-timeline__item--done" : "md-timeline__item");

        var marker = Dom.Span("md-timeline__marker");
        if (icon is not null) marker.Add(Icons.Create(icon));
        else marker.SetText(done ? "✓" : "•");
        item.Add(marker);

        var content = Dom.Div("md-timeline__content");
        var head = Dom.Div("md-timeline__head");
        head.Add(Dom.Span("md-timeline__title", title));
        if (time is not null) head.Add(Dom.Span("md-timeline__time", time));
        content.Add(head);
        if (body is not null) content.Add(Dom.Paragraph("md-timeline__text", body));
        item.Add(content);

        Root.Add(item);
        return this;
    }

    /// <summary>Sets the size of the control.</summary>
    public Timeline Size(ControlSize size)
    {
        ControlSizeCss.Apply(Root, size);
        return this;
    }

}

/// <summary>An expandable card for grouping secondary content.</summary>
public sealed class ExpansionCard
{
    private Action<bool>? _onToggle;
    private bool _open;
    private bool _bound;

    public DomNode Root { get; }

    public ExpansionCard(string title, DomNode content, bool open = false)
    {
        _open = open;
        Root = Dom.Create("details", "md-card md-card--outlined md-expansion");
        ControlSizeCss.ApplyDefault(Root);
        if (open) Root.SetAttr("open", "");
        var summary = Dom.Create("summary", "md-expansion__summary");
        summary.Add(Dom.Span("md-expansion__title", title));
        summary.Add(Icons.Create("expand_more", "md-icon md-expansion__icon"));
        var body = Dom.Div("md-expansion__body");
        body.Add(content);
        Root.Add(summary, body);
    }

    /// <summary>Runs when the card opens or closes, with the new state.</summary>
    public ExpansionCard OnToggle(Action<bool> handler)
    {
        _onToggle = handler;

        // The details element reports the change itself, so the handler is tied
        // to the card only when a page asks for it.
        if (_bound) return this;
        _bound = true;
        Root.On("toggle", () =>
        {
            _open = !_open;
            _onToggle?.Invoke(_open);
        });
        return this;
    }

    /// <summary>Sets the size of the control.</summary>
    public ExpansionCard Size(ControlSize size)
    {
        ControlSizeCss.Apply(Root, size);
        return this;
    }

}
