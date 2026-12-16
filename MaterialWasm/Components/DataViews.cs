using System;

namespace MaterialWasm;

/// <summary>One row of a <see cref="TreeView"/>, with optional children.</summary>
public sealed class TreeItem
{
    private readonly DomNode _caret;
    private bool _hasCaret;
    private Action<bool>? _toggled;
    private Action? _selected;
    private Action? _activated;

    /// <summary>The tree that holds this row, for the handlers of the whole tree.</summary>
    internal TreeView? Owner { get; set; }

    public DomNode Root { get; }

    public DomNode Children { get; }

    public TreeItem(string label, string? icon = null, bool open = false)
    {
        Root = Dom.Create("li", "md-tree__item");
        ControlSizeCss.ApplyDefault(Root);
        Children = Dom.Create("ul", "md-tree__group");
        Children.Role("group");

        var row = Dom.Create("button", "md-tree__row");
        row.SetAttr("type", "button");

        _caret = Dom.Span("md-tree__caret");
        row.Add(_caret);
        if (icon is not null) row.Add(Icons.Create(icon, "md-icon"));
        row.Add(Dom.Span("md-tree__label", label));
        row.On("click", () =>
        {
            var next = !Root.HasClass("md-tree__item--open");
            Root.ToggleClass("md-tree__item--open", next);
            row.Aria("expanded", next ? "true" : "false");
            _toggled?.Invoke(next);
            Owner?.NotifyToggle(this, next);
            _selected?.Invoke();
            Owner?.NotifySelect(this);
        });

        row.On("dblclick", () =>
        {
            _activated?.Invoke();
            Owner?.NotifyActivate(this);
        });

        Root.Add(row, Children);
        if (open) Root.Class("md-tree__item--open");
        row.Aria("expanded", open ? "true" : "false");
    }

    /// <summary>Runs when the user opens or closes this row, with the new state.</summary>
    public TreeItem OnToggle(Action<bool> handler)
    {
        _toggled = handler;
        return this;
    }

    /// <summary>Runs on every click of this row, whether it opened or closed.</summary>
    public TreeItem OnSelect(Action handler)
    {
        _selected = handler;
        return this;
    }

    /// <summary>
    /// Runs on a double click of this row. The row is a button, so Enter opens it
    /// and a double click is the second word.</summary>
    public TreeItem OnActivate(Action handler)
    {
        _activated = handler;
        return this;
    }

    /// <summary>Adds a child. The first child puts a caret on this row.</summary>
    public TreeItem Add(TreeItem child)
    {
        if (!_hasCaret)
        {
            _hasCaret = true;
            _caret.Add(Icons.Create("chevron_right"));
        }

        Children.Add(child.Root);
        return this;
    }

    public TreeItem Add(string label, string? icon = null, bool open = false) =>
        Add(new TreeItem(label, icon, open));
}

/// <summary>A nested list that opens and closes. One click per row, no JavaScript.</summary>
public sealed class TreeView
{
    private Action<TreeItem, bool>? _toggled;
    private Action<TreeItem>? _selected;
    private Action<TreeItem>? _activated;

    public DomNode Root { get; }

    public TreeView(string className = "")
    {
        Root = Dom.Create("ul", ("md-tree " + className).Trim());
        ControlSizeCss.ApplyDefault(Root);
        Root.Role("tree");
    }

    /// <summary>Runs when any row opens or closes, with that row and the new state.</summary>
    public TreeView OnToggle(Action<TreeItem, bool> handler)
    {
        _toggled = handler;
        return this;
    }

    /// <summary>Runs on a click of any row, with that row.</summary>
    public TreeView OnSelect(Action<TreeItem> handler)
    {
        _selected = handler;
        return this;
    }

    /// <summary>Runs on a double click of any row, with that row.</summary>
    public TreeView OnActivate(Action<TreeItem> handler)
    {
        _activated = handler;
        return this;
    }

    public TreeView Add(TreeItem item)
    {
        item.Owner = this;
        Root.Add(item.Root);
        return this;
    }

    /// <summary>Adds a top row and returns it, so children can go straight onto it.</summary>
    public TreeItem Add(string label, string? icon = null, bool open = false)
    {
        var item = new TreeItem(label, icon, open) { Owner = this };
        Root.Add(item.Root);
        return item;
    }

    internal void NotifyToggle(TreeItem item, bool open) => _toggled?.Invoke(item, open);

    internal void NotifySelect(TreeItem item) => _selected?.Invoke(item);

    internal void NotifyActivate(TreeItem item) => _activated?.Invoke(item);
}

public enum StatTone
{
    Neutral,
    Positive,
    Negative,
}

/// <summary>A big number with a label and an optional trend.</summary>
public sealed class Stat
{
    public DomNode Root { get; }

    public Stat(string label, string value, string? trend = null, StatTone tone = StatTone.Neutral)
    {
        Root = Dom.Div("md-stat");
        ControlSizeCss.ApplyDefault(Root);
        Root.Add(Dom.Span("md-stat__label", label));
        Root.Add(Dom.Span("md-stat__value", value));

        if (!string.IsNullOrEmpty(trend))
        {
            var trendNode = Dom.Span("md-stat__trend", trend);
            if (tone == StatTone.Positive) trendNode.Class("md-stat__trend--up");
            if (tone == StatTone.Negative) trendNode.Class("md-stat__trend--down");
            Root.Add(trendNode);
        }
    }

    /// <summary>Sets the size of the control.</summary>
    public Stat Size(ControlSize size)
    {
        ControlSizeCss.Apply(Root, size);
        return this;
    }

}

/// <summary>Label and value pairs, in two columns.</summary>
public sealed class DescriptionList
{
    public DomNode Root { get; }

    public DescriptionList()
    {
        Root = Dom.Create("dl", "md-desc");
        ControlSizeCss.ApplyDefault(Root);
    }

    public DescriptionList Add(string label, string value) => Add(label, Dom.Create("span", string.Empty, value));

    public DescriptionList Add(string label, DomNode value)
    {
        var cell = Dom.Create("dd", "md-desc__value");
        cell.Add(value);
        Root.Add(Dom.Create("dt", "md-desc__term", label), cell);
        return this;
    }
}

/// <summary>A month grid. A day is a button, and a pick calls your handler.</summary>
public sealed class Calendar
{
    private static readonly string[] MonthNames =
    {
        "January", "February", "March", "April", "May", "June",
        "July", "August", "September", "October", "November", "December",
    };

    private static readonly string[] Weekdays = { "Mo", "Tu", "We", "Th", "Fr", "Sa", "Su" };

    private const int CellCount = 42;

    private readonly DomNode _title;
    private readonly DomNode _grid;
    private readonly Action<DateTime>? _picked;
    private readonly DomNode[] _cells = new DomNode[CellCount];
    private readonly DateTime[] _days = new DateTime[CellCount];
    private readonly bool[] _used = new bool[CellCount];
    private DomNode? _selectedCell;
    private Action<DateTime>? _onMonthChange;

    public DomNode Root { get; }

    public DateTime Month { get; private set; }

    public DateTime? Selected { get; private set; }

    public Calendar(DateTime month, Action<DateTime>? onPick = null)
    {
        Month = new DateTime(month.Year, month.Month, 1);
        _picked = onPick;

        Root = Dom.Div("md-calendar");
        ControlSizeCss.ApplyDefault(Root);

        var head = Dom.Div("md-calendar__head");
        var previous = new IconButton("chevron_right", "Previous month", () => Move(-1));
        previous.Root.Class("md-calendar__nav").Class("md-calendar__nav--previous");
        var next = new IconButton("chevron_right", "Next month", () => Move(1));
        next.Root.Class("md-calendar__nav");
        _title = Dom.Span("md-calendar__title");
        head.Add(previous.Root, _title, next.Root);
        Root.Add(head);

        var week = Dom.Div("md-calendar__week");
        foreach (var name in Weekdays) week.Add(Dom.Span("md-calendar__weekday", name));
        Root.Add(week);

        _grid = Dom.Div("md-calendar__grid");
        Root.Add(_grid);

        // One handler per cell, made once. A month switch only changes the text,
        // so old day handlers never pile up in the callback table.
        for (var i = 0; i < CellCount; i++)
        {
            var cell = Dom.Create("button", "md-calendar__day");
            cell.SetAttr("type", "button");
            var index = i;
            cell.On("click", () => Pick(index));
            _cells[i] = cell;
            _grid.Add(cell);
        }

        Build();
    }

    public Calendar SetMonth(DateTime month)
    {
        Month = new DateTime(month.Year, month.Month, 1);
        Build();
        return this;
    }

    /// <summary>Runs when the arrows move to another month, with the new first day.</summary>
    public Calendar OnMonthChange(Action<DateTime> handler)
    {
        _onMonthChange = handler;
        return this;
    }

    private void Move(int months)
    {
        Month = Month.AddMonths(months);
        Build();
        _onMonthChange?.Invoke(Month);
    }

    private void Build()
    {
        _title.SetText(MonthNames[Month.Month - 1] + " " + Numbers.Digits(Month.Year));
        _selectedCell = null;

        // The week starts on Monday. DayOfWeek counts from Sunday, so it shifts.
        var lead = ((int)new DateTime(Month.Year, Month.Month, 1).DayOfWeek + 6) % 7;
        var days = DateTime.DaysInMonth(Month.Year, Month.Month);

        for (var i = 0; i < CellCount; i++)
        {
            var cell = _cells[i];
            var day = i - lead + 1;
            _used[i] = day >= 1 && day <= days;
            cell.RemoveClass("md-calendar__day--selected");

            if (!_used[i])
            {
                cell.SetText(string.Empty);
                cell.Class("md-calendar__blank");
                continue;
            }

            // A switch back to this month keeps the same cells, so the pick
            // is shown again without a new node or a new handler.
            _days[i] = new DateTime(Month.Year, Month.Month, day);
            cell.SetText(Numbers.Digits(day));
            cell.RemoveClass("md-calendar__blank");

            if (Selected.HasValue && Selected.Value.Date == _days[i])
            {
                cell.Class("md-calendar__day--selected");
                _selectedCell = cell;
            }
        }
    }

    private void Pick(int index)
    {
        if (index < 0 || index >= CellCount || !_used[index]) return;

        _selectedCell?.RemoveClass("md-calendar__day--selected");
        _selectedCell = _cells[index];
        _selectedCell.Class("md-calendar__day--selected");
        Selected = _days[index];
        _picked?.Invoke(_days[index]);
    }
}
