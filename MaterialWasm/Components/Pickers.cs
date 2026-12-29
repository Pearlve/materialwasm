using System;
using System.Collections.Generic;

namespace MaterialWasm;

/// <summary>A docked Material date picker: a month calendar with day selection.</summary>
public sealed class DatePicker
{
    private const int CellCount = 42;

    private readonly DomNode _headerLabel;
    private readonly DomNode _title;
    private readonly DomNode _value;
    private readonly DomNode _grid;
    private readonly DomNode[] _weekdays = new DomNode[7];
    private readonly IconButton _previous;
    private readonly IconButton _next;
    private readonly Button _today;
    private DomNode? _support;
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
        ControlSizeCss.ApplyDefault(Root);
        Root.SetAttr("role", "group");

        // The Material 3 docked picker opens with the day in a headline, so the
        // chosen date is the first thing the control shows.
        var header = Dom.Div("md-datepicker__header");
        _headerLabel = Dom.Span("md-datepicker__label");
        header.Add(_headerLabel);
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
        _previous = new IconButton("chevron_right", "Previous month", () => Shift(-1)).Small();
        _previous.Root.Class("md-datepicker__nav--previous");
        nav.Add(_previous.Root);
        _next = new IconButton("chevron_right", "Next month", () => Shift(1)).Small();
        nav.Add(_next.Root);
        head.Add(nav);
        Root.Add(head);

        var week = Dom.Div("md-datepicker__week");
        for (var i = 0; i < 7; i++)
        {
            _weekdays[i] = Dom.Span("md-datepicker__weekday");
            week.Add(_weekdays[i]);
        }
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
        _today = new Button("Today", ButtonVariant.Text, () => Pick(DateTime.Today));
        foot.Add(_today.Root);
        Root.Add(foot);

        Root.Keep(MaterialLocale.Listen(ApplyLocale));
        ApplyLocale();
    }

    /// <summary>Runs when a day is picked, for a binding or a model.</summary>
    public DatePicker OnChange(Action<DateTime> handler)
    {
        _changed.Add(handler);
        return this;
    }

    /// <summary>The error text under the calendar. A value adds the error style.</summary>
    public DatePicker Error(string? message)
    {
        Root.ToggleClass("md-datepicker--error", message is not null);
        Root.Aria("invalid", message is null ? "false" : "true");
        if (message is null)
        {
            ErrorSupport.Clear(_support, Root);
            if (_support is null) return this;
            _support.Remove();
            _support = null;
            return this;
        }

        if (_support is null)
        {
            _support = Dom.Span("md-datepicker__support md-datepicker__support--error");
            Root.Add(_support);
        }

        _support.SetText(message);
        ErrorSupport.Link(Root, _support, message);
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

    /// <summary>Writes the built-in text of the picker in the locale in use, then the calendar.</summary>
    private void ApplyLocale()
    {
        Root.Aria("label", MaterialLocale.Text("datePicker.aria"));
        _headerLabel.SetText(MaterialLocale.Text("datePicker.select"));
        _previous.SetLabel(MaterialLocale.Text("datePicker.previousMonth"));
        _next.SetLabel(MaterialLocale.Text("datePicker.nextMonth"));
        _today.SetLabel(MaterialLocale.Text("datePicker.today"));
        for (var i = 0; i < 7; i++)
        {
            _weekdays[i].SetText(MaterialLocale.Text("calendar.weekday." + Numbers.Digits(i + 1)));
        }
        Render();
    }

    private void Render()
    {
        var year = MaterialLocale.Digits(Numbers.Digits(_month.Year));
        _title.SetText(MaterialLocale.Text("calendar.monthTitle", MonthName(_month.Month), year));
        _value.SetText(_selected is null ? MaterialLocale.Text("datePicker.empty") : SelectedText(_selected.Value));

        var offset = CalendarMath.MondayOffset(_month);
        var days = DateTime.DaysInMonth(_month.Year, _month.Month);
        var today = DateTime.Today;

        for (var i = 0; i < CellCount; i++)
        {
            var day = i - offset + 1;
            var valid = day >= 1 && day <= days;
            _cellDay[i] = valid ? day : 0;

            var cell = _cells[i];
            cell.SetText(valid ? MaterialLocale.Digits(Numbers.Digits(day)) : string.Empty);
            cell.SetDisabled(!valid);
            cell.ToggleClass("md-datepicker__day--empty", !valid);

            if (!valid) continue;

            var date = new DateTime(_month.Year, _month.Month, day);
            var picked = _selected is not null && date == _selected.Value;
            cell.ToggleClass("md-datepicker__day--today", date == today);
            cell.ToggleClass("md-datepicker__day--selected", picked);
            cell.Aria("label", DayLabel(date));
            cell.Aria("pressed", picked ? "true" : "false");
        }
    }

    private static string MonthName(int month) =>
        MaterialLocale.Text("calendar.month." + Numbers.Digits(month));

    private static int WeekdayNumber(DateTime date) => ((int)date.DayOfWeek + 6) % 7 + 1;

    private static string SelectedText(DateTime date)
    {
        var weekday = MaterialLocale.Text("calendar.weekdayShort." + Numbers.Digits(WeekdayNumber(date)));
        var month = MaterialLocale.Text("calendar.monthShort." + Numbers.Digits(date.Month));
        var day = MaterialLocale.Digits(Numbers.Digits(date.Day));
        return MaterialLocale.Text("datePicker.dateFormat", weekday, month, day);
    }

    private static string DayLabel(DateTime date)
    {
        var day = MaterialLocale.Digits(Numbers.Digits(date.Day));
        var month = MonthName(date.Month);
        var year = MaterialLocale.Digits(Numbers.Digits(date.Year));
        return MaterialLocale.Text("datePicker.dayLabel", day, month, year);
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
    private DomNode? _support;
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
        ControlSizeCss.ApplyDefault(Root);
        Root.SetAttr("role", "group");

        var head = Dom.Div("md-clock__head");
        var value = Dom.Div("md-clock__value");
        _hourLabel = Dom.Create("button", "md-clock__part");
        _hourLabel.SetAttr("type", "button");
        _minuteLabel = Dom.Create("button", "md-clock__part");
        _minuteLabel.SetAttr("type", "button");
        value.Add(_hourLabel);
        value.Add(Dom.Span("md-clock__colon", ":"));
        value.Add(_minuteLabel);

        var period = Dom.Div("md-clock__period");
        _am = Dom.Create("button", "md-clock__period-button");
        _pm = Dom.Create("button", "md-clock__period-button");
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
            var hourButton = Number(index == 0 ? "12" : Numbers.Digits(i), index);
            hourButton.On("click", () =>
            {
                var hour12 = index == 0 ? 12 : index;
                _hour = (hour12 % 12) + (_hour >= 12 ? 12 : 0);
                SetStage(true);
            });
            _hourButtons[i] = hourButton;
            hours.Add(hourButton);

            var minuteButton = Number(Two(i * 5), i);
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

        Root.Keep(MaterialLocale.Listen(ApplyLocale));
        ApplyLocale();
    }

    /// <summary>Writes the built-in text of the clock in the locale in use.</summary>
    private void ApplyLocale()
    {
        Root.Aria("label", MaterialLocale.Text("timePicker.aria"));
        _hourLabel.Aria("label", MaterialLocale.Text("timePicker.setHour"));
        _minuteLabel.Aria("label", MaterialLocale.Text("timePicker.setMinute"));
        _am.SetText(MaterialLocale.Text("timePicker.am"));
        _pm.SetText(MaterialLocale.Text("timePicker.pm"));

        for (var i = 0; i < 12; i++)
        {
            _hourButtons[i].SetText(MaterialLocale.Digits(i == 0 ? "12" : Numbers.Digits(i)));
            _minuteButtons[i].SetText(Two(i * 5));
        }

        Update();
    }

    /// <summary>The error text under the clock. A value adds the error style.</summary>
    public TimePicker Error(string? message)
    {
        Root.ToggleClass("md-clock--error", message is not null);
        Root.Aria("invalid", message is null ? "false" : "true");
        if (message is null)
        {
            ErrorSupport.Clear(_support, Root);
            if (_support is null) return this;
            _support.Remove();
            _support = null;
            return this;
        }

        if (_support is null)
        {
            _support = Dom.Span("md-clock__support md-clock__support--error");
            Root.Add(_support);
        }

        _support.SetText(message);
        ErrorSupport.Link(Root, _support, message);
        return this;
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

        _hourLabel.SetText(Two(hour12));
        _minuteLabel.SetText(Two(_minute));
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
        _hand.Style("transform", "rotate(" + Numbers.Digits(angle) + "deg)");
    }

    /// <summary>An hour or a minute as two digits, as the clock reads it.</summary>
    private static string Two(int value) =>
        MaterialLocale.Digits(value < 10 ? "0" + Numbers.Digits(value) : Numbers.Digits(value));
}

/// <summary>
/// Two date fields for one span of time, with the browser's own date input. The
/// picker of each end stops at the date of the other, and the page hears the span
/// only when both ends are set and in order.
/// </summary>
public sealed class DateRangePicker
{
    private const string FieldCss = "md-field md-field--outlined md-field--fixed-label";

    private readonly DomNode _fromField;
    private readonly DomNode _toField;
    private readonly DomNode _from;
    private readonly DomNode _to;
    private readonly DomNode _fromLabelNode;
    private readonly DomNode _toLabelNode;
    private readonly DomNode _support;
    private readonly string? _customFrom;
    private readonly string? _customTo;
    private readonly List<Action<Range>> _changed = new();

    private DateTime? _fromDate;
    private DateTime? _toDate;
    private DateTime? _min;
    private DateTime? _max;
    private string? _error;
    private string? _supporting;
    private bool _required;
    private bool _disabled;

    public DomNode Root { get; }

    /// <summary>The first date of the span, or null.</summary>
    public DateTime? FirstDate => _fromDate;

    /// <summary>The last date of the span, or null.</summary>
    public DateTime? LastDate => _toDate;

    /// <summary>The number of days of the span, both ends counted, or 0.</summary>
    public int Days => _fromDate is null || _toDate is null || Reversed
        ? 0
        : (_toDate.Value.Date - _fromDate.Value.Date).Days + 1;

    public DateRangePicker(string fromLabel = "From", string toLabel = "To", Action<Range>? onChange = null)
    {
        if (onChange is not null) _changed.Add(onChange);

        _customFrom = fromLabel == "From" ? null : fromLabel;
        _customTo = toLabel == "To" ? null : toLabel;
        var from = _customFrom ?? MaterialLocale.Text("dateRange.from");
        var to = _customTo ?? MaterialLocale.Text("dateRange.to");

        Root = Dom.Div("md-range");
        ControlSizeCss.ApplyDefault(Root);
        Root.SetAttr("role", "group");

        _fromField = Field(from, out _from, out _fromLabelNode);
        Root.Add(_fromField);
        Root.Add(Dom.Span("md-range__dash", "\u2013"));
        _toField = Field(to, out _to, out _toLabelNode);
        Root.Add(_toField);

        // The support line takes the whole row when it shows, so it waits hidden.
        _support = Dom.Span("md-range__support");
        _support.SetAttr("hidden", string.Empty);
        Root.Add(_support);

        _from.OnValue("change", text => Picked(true, text));
        _to.OnValue("change", text => Picked(false, text));

        ApplyLocaleLabels();
        Root.Keep(MaterialLocale.Listen(ApplyLocaleLabels));
        Apply();
    }

    /// <summary>Writes the built-in labels of the range in the locale in use.</summary>
    private void ApplyLocaleLabels()
    {
        var from = _customFrom ?? MaterialLocale.Text("dateRange.from");
        var to = _customTo ?? MaterialLocale.Text("dateRange.to");
        Root.Aria("label", MaterialLocale.Text("dateRange.aria", from, to));
        _from.Aria("label", from);
        _to.Aria("label", to);
        _fromLabelNode.SetText(from);
        _toLabelNode.SetText(to);
    }

    /// <summary>Sets the first date of the span.</summary>
    public DateRangePicker From(DateTime? date)
    {
        _fromDate = date?.Date;
        Picked();
        return this;
    }

    /// <summary>Sets the last date of the span.</summary>
    public DateRangePicker To(DateTime? date)
    {
        _toDate = date?.Date;
        Picked();
        return this;
    }

    /// <summary>Sets both ends at once.</summary>
    public DateRangePicker Span(DateTime? from, DateTime? to)
    {
        _fromDate = from?.Date;
        _toDate = to?.Date;
        Picked();
        return this;
    }

    /// <summary>The earliest date the pickers offer, or null.</summary>
    public DateRangePicker Min(DateTime? date)
    {
        _min = date?.Date;
        Apply();
        return this;
    }

    /// <summary>The latest date the pickers offer, or null.</summary>
    public DateRangePicker Max(DateTime? date)
    {
        _max = date?.Date;
        Apply();
        return this;
    }

    /// <summary>A broken span, which shows in the red support line.</summary>
    public DateRangePicker Error(string? message)
    {
        _error = message;
        Apply();
        return this;
    }

    /// <summary>A hint under the fields, which the error replaces.</summary>
    public DateRangePicker Supporting(string? message)
    {
        _supporting = message;
        Apply();
        return this;
    }

    public DateRangePicker Required(bool required = true)
    {
        _required = required;
        Apply();
        return this;
    }

    public DateRangePicker Disabled(bool disabled = true)
    {
        _disabled = disabled;
        Apply();
        return this;
    }

    /// <summary>Runs when both ends are set and the first is not later than the last.</summary>
    public DateRangePicker OnChange(Action<Range> handler)
    {
        _changed.Add(handler);
        return this;
    }

    /// <summary>Scales both fields, with small, normal and large.</summary>
    public DateRangePicker Size(ControlSize size)
    {
        ControlSizeCss.Apply(Root, size);
        return this;
    }

    public DateRangePicker Small() => Size(ControlSize.Small);

    public DateRangePicker Large() => Size(ControlSize.Large);

    /// <summary>Frees the two fields and the support line, then takes the span off the page.</summary>
    public DateRangePicker Remove()
    {
        _from.Dispose();
        _to.Dispose();
        _support.Dispose();
        Root.Dispose();
        Root.Remove();
        return this;
    }

    /// <summary>True when the last date comes before the first one.</summary>
    private bool Reversed => _fromDate is not null && _toDate is not null && _toDate.Value < _fromDate.Value;

    /// <summary>True when the span holds: both ends, in order.</summary>
    private bool Holds => _fromDate is not null && _toDate is not null && _toDate.Value >= _fromDate.Value;

    /// <summary>One date field: a label with the browser's date input inside.</summary>
    private static DomNode Field(string label, out DomNode input, out DomNode labelNode)
    {
        var wrap = Dom.Create("label", FieldCss);
        var body = Dom.Div("md-field__body");

        input = Dom.Create("input", "md-field__input");
        input.SetAttr("type", "date");
        input.Aria("label", label);

        labelNode = Dom.Span("md-field__label", label);
        body.Add(input);
        body.Add(labelNode);
        wrap.Add(body);
        return wrap;
    }

    /// <summary>A date the user picked in one end of the span.</summary>
    private void Picked(bool first, string text)
    {
        var date = ParseDate(text);
        if (first) _fromDate = date;
        else _toDate = date;

        Picked();
    }

    /// <summary>Puts both ends on the page, then reports the span when it holds.</summary>
    private void Picked()
    {
        Apply();
        Report();
    }

    private void Report()
    {
        if (!Holds) return;

        var range = new Range { From = _fromDate!.Value, To = _toDate!.Value };
        var handlers = _changed.ToArray();
        foreach (var handler in handlers) handler(range);
    }

    /// <summary>Writes the dates, the bounds, the shape and the support line.</summary>
    private void Apply()
    {
        // A field with no date takes a text of no letters, not a missing value,
        // because the browser writes the value of an input as a text.
        _from.Value = Text(_fromDate) ?? string.Empty;
        _to.Value = Text(_toDate) ?? string.Empty;

        // Each picker stops at the date of the other end, so a span cannot turn
        // round by the browser's own calendar.
        _from.SetAttr("min", Text(_min));
        _from.SetAttr("max", Text(_toDate ?? _max));
        _to.SetAttr("min", Text(_fromDate ?? _min));
        _to.SetAttr("max", Text(_max));

        _from.SetAttr("required", _required ? string.Empty : null);
        _to.SetAttr("required", _required ? string.Empty : null);
        _from.SetDisabled(_disabled);
        _to.SetDisabled(_disabled);

        Root.ToggleClass("md-range--reversed", Reversed);

        var broken = !string.IsNullOrEmpty(_error);
        Root.ToggleClass("md-range--error", broken);
        _fromField.ToggleClass("md-field--error", broken);
        _toField.ToggleClass("md-field--error", broken);
        _from.Aria("invalid", broken ? "true" : "false");
        _to.Aria("invalid", broken ? "true" : "false");
        var shown = broken ? _error : _supporting;

        _support.SetText(shown ?? string.Empty);
        _support.ToggleClass("md-range__support--error", broken);
        _support.SetAttr("hidden", string.IsNullOrEmpty(shown) ? string.Empty : null);
        if (broken) ErrorSupport.Attach(_error, _support, _from, _to);
        else ErrorSupport.Clear(_support, _from, _to);
    }

    /// <summary>
    /// The text of a date input: <c>yyyy-MM-dd</c>, or null. The digits are
    /// written here and not by a format text, so a culture with another calendar
    /// or other digits cannot change the text the browser reads.
    /// </summary>
    private static string? Text(DateTime? date)
    {
        if (date is null) return null;

        var day = date.Value.Date;
        return Year(day.Year) + "-" + Two(day.Month) + "-" + Two(day.Day);
    }

    /// <summary>The year as four digits, as a date input reads it.</summary>
    private static string Year(int value)
    {
        var text = Numbers.Digits(value);
        return text.Length >= 4 ? text : new string('0', 4 - text.Length) + text;
    }

    /// <summary>A month or a day as two digits, as a date input reads it.</summary>
    private static string Two(int value) =>
        value < 10 ? "0" + Numbers.Digits(value) : Numbers.Digits(value);

    /// <summary>
    /// Reads the text of a date input. The browser writes <c>yyyy-MM-dd</c>, so the
    /// three numbers come from fixed places, and no culture takes a part.
    /// </summary>
    private static DateTime? ParseDate(string? text)
    {
        if (text is null || text.Length < 10) return null;
        if (text[4] != '-' || text[7] != '-') return null;

        var year = Number(text, 0, 4);
        var month = Number(text, 5, 7);
        var day = Number(text, 8, 10);

        if (year < 1 || month < 1 || month > 12 || day < 1) return null;
        if (day > DateTime.DaysInMonth(year, month)) return null;

        return new DateTime(year, month, day);
    }

    /// <summary>A number from the letters between two places, or -1.</summary>
    private static int Number(string text, int start, int end)
    {
        var value = 0;

        for (var i = start; i < end; i++)
        {
            var c = text[i];
            if (c < '0' || c > '9') return -1;
            value = value * 10 + (c - '0');
        }

        return value;
    }

    /// <summary>The span the page hears when both ends are set and in order.</summary>
    public sealed class Range
    {
        public DateTime From { get; set; }

        public DateTime To { get; set; }

        /// <summary>The number of days from the first date to the last, both counted.</summary>
        public int Days => (To.Date - From.Date).Days + 1;
    }
}
