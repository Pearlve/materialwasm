using System;
using System.Collections.Generic;

namespace MaterialWasm;

public enum CardVariant
{
    Elevated,
    Filled,
    Outlined,
}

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
}

/// <summary>A single list row with optional leading icon and trailing node.</summary>
public sealed class ListItem
{
    public DomNode Root { get; }

    public ListItem(string headline, string? supporting = null, string? leadingIcon = null, DomNode? trailing = null, Action? onClick = null)
    {
        Root = Dom.Create(onClick is not null ? "button" : "div", "md-list-item");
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
    private readonly DomNode _headRow;
    private DomNode? _selectAll;
    private bool _selectable;
    private int _sortColumn = -1;
    private bool _sortAscending = true;
    private Action<int>? _onSelection;

    public DomNode Root { get; }

    public DomNode Element { get; }

    public DomNode Body { get; }

    public Table(params string[] headers)
    {
        Root = Dom.Div("md-table-wrap");
        Element = Dom.Create("table", "md-table");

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
        var row = Dom.Create("tr");
        if (_selectable) AddCheckCell(row);
        foreach (var value in cells)
        {
            var cell = Dom.Create("td");
            cell.SetText(value);
            row.Add(cell);
        }
        Body.Add(row);
        _rows.Add(row);
        return row;
    }

    public DomNode AddRow(params DomNode[] cells)
    {
        var row = Dom.Create("tr");
        if (_selectable) AddCheckCell(row);
        foreach (var value in cells)
        {
            var cell = Dom.Create("td");
            cell.Add(value);
            row.Add(cell);
        }
        Body.Add(row);
        _rows.Add(row);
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

        row.Remove();
        NotifySelection();
        return this;
    }

    public Table Id(string id)
    {
        Root.Id(id);
        return this;
    }

    private void SortBy(int column)
    {
        _sortAscending = _sortColumn == column ? !_sortAscending : true;
        _sortColumn = column;
        Dom.SortTable(Element.Handle, column + (_selectable ? 1 : 0), _sortAscending);

        for (var i = 0; i < _sortButtons.Count; i++)
        {
            var active = i == column;
            _sortButtons[i].ToggleClass("md-table__sort--active", active);
            _headCells[i].SetAttr("aria-sort", active ? (_sortAscending ? "ascending" : "descending") : "none");
            _sortIcons[i].SetHtml(Icons.Svg(active ? (_sortAscending ? "arrow_upward" : "arrow_downward") : "unfold_more"));
        }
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

/// <summary>A single-slide carousel with previous and next controls.</summary>
public sealed class Carousel
{
    private readonly DomNode[] _slides;
    private DomNode[]? _dots;
    private DomNode? _count;
    private int _index;

    public DomNode Root { get; }

    public Carousel(DomNode[] slides, bool controls = true)
    {
        Root = Dom.Div("md-carousel");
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

    public void Select(int index)
    {
        if (_slides.Length == 0) return;
        _index = (index % _slides.Length + _slides.Length) % _slides.Length;
        Apply();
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
}

/// <summary>An expandable card for grouping secondary content.</summary>
public sealed class ExpansionCard
{
    public DomNode Root { get; }

    public ExpansionCard(string title, DomNode content, bool open = false)
    {
        Root = Dom.Create("details", "md-card md-card--outlined md-expansion");
        if (open) Root.SetAttr("open", "");
        var summary = Dom.Create("summary", "md-expansion__summary");
        summary.Add(Dom.Span("md-expansion__title", title));
        summary.Add(Icons.Create("expand_more", "md-icon md-expansion__icon"));
        var body = Dom.Div("md-expansion__body");
        body.Add(content);
        Root.Add(summary, body);
    }
}
