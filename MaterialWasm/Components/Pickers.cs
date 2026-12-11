using System;
using System.Collections.Generic;

namespace MaterialWasm;

/// <summary>A docked Material date picker: a month calendar with day selection.</summary>
public sealed class DatePicker
{
    private const int CellCount = 42;

    private static readonly string[] Weekdays = { "M", "T", "W", "T", "F", "S", "S" };

    private static readonly string[] MonthNames =
    {
        "January", "February", "March", "April", "May", "June",
        "July", "August", "September", "October", "November", "December",
    };

    private readonly DomNode _title;
    private readonly DomNode _value;
    private readonly DomNode _grid;
    private readonly DomNode[] _cells = new DomNode[CellCount];
    private readonly int[] _cellDay = new int[CellCount];
    private readonly List<Action<DateTime>> _changed = new();

    private DateTime _month;
    private DateTime? _selected;

    public DomNode Root { get; }

    public DatePicker(DateTime? value = null, Action<DateTime>? onChange = null)
    {
        var start = value ?? DateTime.Today;
        _month = new DateTime(start.Year, start.Month, 1);
        _selected = value?.Date;
        if (onChange is not null) _changed.Add(onChange);

        Root = Dom.Div("md-datepicker");
        Root.SetAttr("role", "group").Aria("label", "Date picker");

        // The Material 3 docked picker opens with the day in a headline, so the
        // chosen date is the first thing the control shows.
        var header = Dom.Div("md-datepicker__header");
        header.Add(Dom.Span("md-datepicker__label", "Select date"));
        _value = Dom.Span("md-datepicker__value");
        _value.Aria("live", "polite");
        header.Add(_value);
        Root.Add(header);
        Root.Add(Dom.Create("hr", "md-datepicker__divider"));

        var head = Dom.Div("md-datepicker__head");
        _title = Dom.Span("md-datepicker__title");
        _title.Aria("live", "polite");
        head.Add(_title);

        var nav = Dom.Div("md-datepicker__nav");
        var previous = new IconButton("chevron_right", "Previous month", () => Shift(-1)).Small();
        previous.Root.Class("md-datepicker__nav--previous");
        nav.Add(previous.Root);
        nav.Add(new IconButton("chevron_right", "Next month", () => Shift(1)).Small().Root);
        head.Add(nav);
        Root.Add(head);

        var week = Dom.Div("md-datepicker__week");
        foreach (var day in Weekdays) week.Add(Dom.Span("md-datepicker__weekday", day));
        Root.Add(week);

        _grid = Dom.Div("md-datepicker__grid");
        Root.Add(_grid);

        for (var i = 0; i < CellCount; i++)
        {
            var index = i;
            var cell = Dom.Create("button", "md-datepicker__day");
            cell.SetAttr("type", "button");
            cell.On("click", () => PickDay(index));
            _cells[i] = cell;
            _grid.Add(cell);
        }

        var foot = Dom.Div("md-datepicker__foot");
        foot.Add(new Button("Today", ButtonVariant.Text, () => Pick(DateTime.Today)).Root);
        Root.Add(foot);

        Render();
    }

    /// <summary>Runs when a day is picked, for a binding or a model.</summary>
    public DatePicker OnChange(Action<DateTime> handler)
    {
        _changed.Add(handler);
        return this;
    }

    public DateTime? Value
    {
        get => _selected;
        set
        {
            _selected = value?.Date;
            if (_selected is not null) _month = new DateTime(_selected.Value.Year, _selected.Value.Month, 1);
            Render();
        }
    }

    private void Shift(int months)
    {
        _month = _month.AddMonths(months);
        Render();
    }

    private void PickDay(int index)
    {
        if (_cellDay[index] == 0) return;
        Pick(new DateTime(_month.Year, _month.Month, _cellDay[index]));
    }

    private void Pick(DateTime date)
    {
        _selected = date.Date;
        _month = new DateTime(date.Year, date.Month, 1);
        Render();
        foreach (var handler in _changed.ToArray()) handler(date.Date);
    }

    private void Render()
    {
        _title.SetText(MonthNames[_month.Month - 1] + " " + _month.Year);
        _value.SetText(_selected is null ? "No date selected" : _selected.Value.ToString("ddd, MMM d"));

        var offset = CalendarMath.MondayOffset(_month);
        var days = DateTime.DaysInMonth(_month.Year, _month.Month);
        var today = DateTime.Today;

        for (var i = 0; i < CellCount; i++)
        {
            var day = i - offset + 1;
            var valid = day >= 1 && day <= days;
            _cellDay[i] = valid ? day : 0;

            var cell = _cells[i];
            cell.SetText(valid ? day.ToString() : string.Empty);
            cell.SetDisabled(!valid);
            cell.ToggleClass("md-datepicker__day--empty", !valid);

            if (!valid) continue;

            var date = new DateTime(_month.Year, _month.Month, day);
            var picked = _selected is not null && date == _selected.Value;
            cell.ToggleClass("md-datepicker__day--today", date == today);
            cell.ToggleClass("md-datepicker__day--selected", picked);
            cell.Aria("label", date.ToString("d MMMM yyyy"));
            cell.Aria("pressed", picked ? "true" : "false");
        }
    }
}

/// <summary>A Material clock dial with hour and minute steps.</summary>
public sealed class TimePicker
{
    private const int FaceSize = 224;
    private const double Radius = 88;

    private readonly DomNode _hourLabel;
    private readonly DomNode _minuteLabel;
    private readonly DomNode _am;
    private readonly DomNode _pm;
    private readonly DomNode _hand;
    private readonly DomNode[] _hourButtons = new DomNode[12];
    private readonly DomNode[] _minuteButtons = new DomNode[12];
    private readonly Action<TimeSpan>? _changed;

    private int _hour;
    private int _minute;
    private bool _minuteStage;

    public DomNode Root { get; }

    public TimePicker(int hour = 10, int minute = 30, Action<TimeSpan>? onChange = null)
    {
        _hour = Math.Clamp(hour, 0, 23);
        _minute = Math.Clamp(minute, 0, 59);
        _changed = onChange;

        Root = Dom.Div("md-clock");
        Root.SetAttr("role", "group").Aria("label", "Time picker");

        var head = Dom.Div("md-clock__head");
        var value = Dom.Div("md-clock__value");
        _hourLabel = Dom.Create("button", "md-clock__part");
        _hourLabel.SetAttr("type", "button").Aria("label", "Set the hour");
        _minuteLabel = Dom.Create("button", "md-clock__part");
        _minuteLabel.SetAttr("type", "button").Aria("label", "Set the minute");
        value.Add(_hourLabel);
        value.Add(Dom.Span("md-clock__colon", ":"));
        value.Add(_minuteLabel);

        var period = Dom.Div("md-clock__period");
        _am = Dom.Create("button", "md-clock__period-button", "AM");
        _pm = Dom.Create("button", "md-clock__period-button", "PM");
        foreach (var button in new[] { _am, _pm })
        {
            button.SetAttr("type", "button");
            period.Add(button);
        }
        value.Add(period);
        head.Add(value);
        Root.Add(head);

        _hourLabel.On("click", () => SetStage(false));
        _minuteLabel.On("click", () => SetStage(true));
        _am.On("click", () => SetPeriod(false));
        _pm.On("click", () => SetPeriod(true));

        var face = Dom.Div("md-clock__face");
        var hours = Dom.Div("md-clock__face--hours");
        var minutes = Dom.Div("md-clock__face--minutes");

        for (var i = 0; i < 12; i++)
        {
            var index = i;
            var hourButton = Number(index == 0 ? "12" : i.ToString(), index);
            hourButton.On("click", () =>
            {
                var hour12 = index == 0 ? 12 : index;
                _hour = (hour12 % 12) + (_hour >= 12 ? 12 : 0);
                SetStage(true);
            });
            _hourButtons[i] = hourButton;
            hours.Add(hourButton);

            var minuteButton = Number((i * 5).ToString("00"), i);
            minuteButton.On("click", () =>
            {
                _minute = index * 5;
                Update();
                _changed?.Invoke(Value);
            });
            _minuteButtons[i] = minuteButton;
            minutes.Add(minuteButton);
        }

        face.Add(hours);
        face.Add(minutes);
        face.Add(Dom.Div("md-clock__center"));
        _hand = Dom.Div("md-clock__hand");
        face.Add(_hand);
        Root.Add(face);

        Update();
    }

    public TimeSpan Value => new(_hour, _minute, 0);

    private DomNode Number(string label, int index)
    {
        var angle = index * 30 * Math.PI / 180;
        var x = FaceSize / 2.0 + Radius * Math.Sin(angle);
        var y = FaceSize / 2.0 - Radius * Math.Cos(angle);

        var button = Dom.Create("button", "md-clock__number", label);
        button.SetAttr("type", "button");
        button.Style("left", Math.Round(x) + "px");
        button.Style("top", Math.Round(y) + "px");
        return button;
    }

    private void SetStage(bool minutes)
    {
        _minuteStage = minutes;
        Update();
    }

    private void SetPeriod(bool pm)
    {
        var hour12 = _hour % 12;
        _hour = pm ? hour12 + 12 : hour12;
        Update();
    }

    private void Update()
    {
        var hour12 = _hour % 12;
        if (hour12 == 0) hour12 = 12;

        _hourLabel.SetText(hour12.ToString("00"));
        _minuteLabel.SetText(_minute.ToString("00"));
        _hourLabel.ToggleClass("md-clock__part--active", !_minuteStage);
        _minuteLabel.ToggleClass("md-clock__part--active", _minuteStage);
        _am.ToggleClass("md-clock__period-button--active", _hour < 12);
        _pm.ToggleClass("md-clock__period-button--active", _hour >= 12);
        Root.ToggleClass("md-clock--minute", _minuteStage);

        var hourIndex = (_hour % 12 + 12) % 12;
        var minuteIndex = _minute / 5;
        for (var i = 0; i < 12; i++)
        {
            _hourButtons[i].ToggleClass("md-clock__number--selected", !_minuteStage && i == hourIndex);
            _minuteButtons[i].ToggleClass("md-clock__number--selected", _minuteStage && i == minuteIndex);
        }

        var angle = (_minuteStage ? minuteIndex : hourIndex) * 30;
        _hand.Style("transform", "rotate(" + angle + "deg)");
    }
}
