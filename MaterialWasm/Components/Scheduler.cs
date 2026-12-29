using System;
using System.Collections.Generic;

namespace MaterialWasm;

/// <summary>
/// A full-size month scheduler with a day panel. Users pick a day, add an event,
/// edit it or delete it. The event list stays in the page, so a callback can
/// save it to a server. The event editor opens in a modal dialog.
/// </summary>
public sealed class CalendarScheduler
{
    private const int CellCount = 42;

    private readonly List<ScheduleEvent> _events = new();
    private readonly DomNode[] _cells = new DomNode[CellCount];
    private readonly DomNode[] _days = new DomNode[CellCount];
    private readonly DomNode[] _cellEvents = new DomNode[CellCount];
    private readonly List<DomNode>[] _cellEventNodes = new List<DomNode>[CellCount];
    private readonly DomNode _title;
    private readonly DomNode _previous;
    private readonly DomNode _next;
    private readonly Button _today;
    private readonly Button _newEvent;
    private readonly DomNode[] _weekdays = new DomNode[7];
    private readonly DomNode _grid;
    private readonly DomNode _body;
    private int _nextId;

    private DomNode _panel = null!;
    private DomNode? _dialog;
    private DomNode? _dialogError;
    private DomNode? _dialogHeading;
    private DomNode? _dialogTitleLabel;
    private DomNode? _dialogDateLabel;
    private DomNode? _dialogStartLabel;
    private DomNode? _dialogEndLabel;
    private DomNode? _dialogDetailsLabel;
    private DomNode? _dialogTitleInput;
    private DomNode? _dialogDetailsInput;
    private Button? _dialogDelete;
    private Button? _dialogCancel;
    private Button? _dialogSave;
    private Subscription? _dialogBackdrop;
    private readonly List<DomNode> _dialogButtons = new();

    private bool _editing;
    private int _editId;
    private string _editTitle = string.Empty;
    private string _editDate = string.Empty;
    private string _editStart = string.Empty;
    private string _editEnd = string.Empty;
    private string _editDetails = string.Empty;
    private string? _errorKey;

    private Action<ScheduleEvent>? _onAdd;
    private Action<ScheduleEvent>? _onEdit;
    private Action<ScheduleEvent>? _onDelete;
    private Action<DateTime>? _onSelectDate;
    private Action<DateTime>? _onMonthChange;

    /// <summary>The element that holds the scheduler.</summary>
    public DomNode Root { get; }

    /// <summary>The first day of the month in the grid.</summary>
    public DateTime Month { get; private set; }

    /// <summary>The day shown in the side panel.</summary>
    public DateTime SelectedDate { get; private set; }

    /// <summary>The events the scheduler holds, in the order they were added.</summary>
    public IReadOnlyList<ScheduleEvent> Events => _events;

    public CalendarScheduler(DateTime? month = null)
    {
        var start = month ?? DateTime.Today;
        Month = new DateTime(start.Year, start.Month, 1);
        SelectedDate = start.Date;

        Root = Dom.Div("md-scheduler");
        ControlSizeCss.ApplyDefault(Root);

        var head = Dom.Div("md-scheduler__head");
        var heading = Dom.Div("md-scheduler__heading");
        _previous = ArrowButton("Previous month", "\u2039", -1, "md-scheduler__nav--previous");
        heading.Add(_previous);
        _title = Dom.Span("md-scheduler__title");
        heading.Add(_title);
        _next = ArrowButton("Next month", "\u203A", 1, string.Empty);
        heading.Add(_next);

        var actions = Dom.Div("md-scheduler__actions");
        _today = new Button(MaterialLocale.Text("datePicker.today"), ButtonVariant.Outlined, GoToday);
        actions.Add(_today.Root);
        _newEvent = new Button(MaterialLocale.Text("scheduler.newEvent"), ButtonVariant.Filled, BeginNew);
        actions.Add(_newEvent.Root);
        head.Add(heading, actions);
        Root.Add(head);

        _body = Dom.Div("md-scheduler__body");
        var monthPane = Dom.Div("md-scheduler__month");
        var week = Dom.Div("md-scheduler__week");
        for (var i = 0; i < 7; i++)
        {
            _weekdays[i] = Dom.Span("md-scheduler__weekday");
            week.Add(_weekdays[i]);
        }
        monthPane.Add(week);

        _grid = Dom.Div("md-scheduler__grid");
        for (var i = 0; i < CellCount; i++)
        {
            var index = i;
            var cell = Dom.Div("md-scheduler__cell");

            var dateRow = Dom.Div("md-scheduler__date-row");
            var day = Dom.Create("button", "md-scheduler__day");
            day.SetAttr("type", "button");
            day.On("click", () => PickDay(index));
            _days[i] = day;
            dateRow.Add(day);
            cell.Add(dateRow);

            _cellEvents[i] = Dom.Div("md-scheduler__events");
            _cellEventNodes[i] = new List<DomNode>();
            cell.Add(_cellEvents[i]);

            _cells[i] = cell;
            _grid.Add(cell);
        }
        monthPane.Add(_grid);
        _body.Add(monthPane);
        Root.Add(_body);

        ApplyLocaleLabels();
        Root.Keep(MaterialLocale.Listen(ApplyLocale));
        Rebuild();
    }

    /// <summary>Replaces every event and redraws the grid and the panel.</summary>
    public CalendarScheduler SetEvents(IEnumerable<ScheduleEvent> events)
    {
        _events.Clear();
        _nextId = 0;

        foreach (var item in events)
        {
            if (item is null) continue;
            var copy = Copy(item);
            if (copy.Id <= 0) copy.Id = ++_nextId;
            else if (copy.Id > _nextId) _nextId = copy.Id;
            _events.Add(copy);
        }

        if (_editing && Find(_editId) is null) CancelEdit();
        Rebuild();
        return this;
    }

    /// <summary>Adds one event. An id of zero or less gets the next id.</summary>
    public ScheduleEvent AddEvent(ScheduleEvent item)
    {
        var added = AddInternal(item);
        Rebuild();
        return Copy(added);
    }

    /// <summary>Replaces the event with the same id. False means no event has that id.</summary>
    public bool UpdateEvent(ScheduleEvent item)
    {
        var existing = Find(item.Id);
        if (existing is null) return false;

        CopyFields(existing, item);
        Rebuild();
        return true;
    }

    /// <summary>Removes the event with this id. False means no event has that id.</summary>
    public bool RemoveEvent(int id)
    {
        var existing = Find(id);
        if (existing is null) return false;

        _events.Remove(existing);
        if (_editing && _editId == id) CancelEdit();
        Rebuild();
        return true;
    }

    /// <summary>Shows a month. The selected day stays in that month when it can.</summary>
    public CalendarScheduler SetMonth(DateTime month)
    {
        ShowMonth(month, true);
        return this;
    }

    /// <summary>Selects a day and shows its month.</summary>
    public CalendarScheduler SelectDate(DateTime date)
    {
        SelectedDate = date.Date;
        Month = new DateTime(SelectedDate.Year, SelectedDate.Month, 1);
        CancelEdit();
        Rebuild();
        return this;
    }

    /// <summary>Opens the editor dialog for a new event on the selected day.</summary>
    public CalendarScheduler NewEvent()
    {
        BeginNew();
        return this;
    }

    /// <summary>Opens the editor dialog for the event with this id. False means no event has that id.</summary>
    public bool EditEvent(int id)
    {
        var existing = Find(id);
        if (existing is null) return false;

        BeginEdit(existing);
        return true;
    }

    /// <summary>Runs when the editor adds an event, with a copy of the event.</summary>
    public CalendarScheduler OnAdd(Action<ScheduleEvent> handler)
    {
        _onAdd = handler;
        return this;
    }

    /// <summary>Runs when the editor saves an edit, with a copy of the event.</summary>
    public CalendarScheduler OnEdit(Action<ScheduleEvent> handler)
    {
        _onEdit = handler;
        return this;
    }

    /// <summary>Runs when the editor deletes an event, with a copy of the event.</summary>
    public CalendarScheduler OnDelete(Action<ScheduleEvent> handler)
    {
        _onDelete = handler;
        return this;
    }

    /// <summary>Runs when a day is picked, with the day.</summary>
    public CalendarScheduler OnSelectDate(Action<DateTime> handler)
    {
        _onSelectDate = handler;
        return this;
    }

    /// <summary>Runs when the arrows or Today move to the first day of another month.</summary>
    public CalendarScheduler OnMonthChange(Action<DateTime> handler)
    {
        _onMonthChange = handler;
        return this;
    }

    private DomNode ArrowButton(string label, string text, int months, string extraClass)
    {
        var button = Dom.Create("button", "md-icon-button md-scheduler__nav", text);
        if (!string.IsNullOrEmpty(extraClass)) button.Class(extraClass);
        button.SetAttr("type", "button").SetAttr("aria-label", label).SetAttr("title", label);
        button.On("click", () => Move(months));
        return button;
    }

    /// <summary>Writes the month controls in the locale in use.</summary>
    private void ApplyLocaleLabels()
    {
        SetLabel(_previous, MaterialLocale.Text("datePicker.previousMonth"));
        SetLabel(_next, MaterialLocale.Text("datePicker.nextMonth"));
        _today.SetLabel(MaterialLocale.Text("datePicker.today"));
        _newEvent.SetLabel(MaterialLocale.Text("scheduler.newEvent"));
        for (var i = 0; i < 7; i++)
        {
            _weekdays[i].SetText(MaterialLocale.Text("calendar.weekdayShort." + Numbers.Digits(i + 1)));
        }
        ApplyLocaleToDialog();
    }

    private string EditorTitleKey => _editing ? "scheduler.editEvent" : "scheduler.newEvent";

    /// <summary>Writes the open editor dialog in the locale in use.</summary>
    private void ApplyLocaleToDialog()
    {
        if (_dialog is null) return;

        var title = MaterialLocale.Text(EditorTitleKey);
        _dialog.SetAttr("aria-label", title);
        _dialogHeading?.SetText(title);
        _dialogTitleLabel?.SetText(MaterialLocale.Text("scheduler.title"));
        _dialogDateLabel?.SetText(MaterialLocale.Text("scheduler.date"));
        _dialogStartLabel?.SetText(MaterialLocale.Text("scheduler.startTime"));
        _dialogEndLabel?.SetText(MaterialLocale.Text("scheduler.endTime"));
        _dialogDetailsLabel?.SetText(MaterialLocale.Text("scheduler.details"));
        _dialogTitleInput?.SetAttr("placeholder", MaterialLocale.Text("scheduler.eventTitle"));
        _dialogDetailsInput?.SetAttr("placeholder", MaterialLocale.Text("scheduler.notes"));
        _dialogDelete?.SetLabel(MaterialLocale.Text("scheduler.delete"));
        _dialogCancel?.SetLabel(MaterialLocale.Text("scheduler.cancel"));
        _dialogSave?.SetLabel(MaterialLocale.Text(_editing ? "scheduler.save" : "scheduler.addEvent"));
        if (_errorKey is not null && _dialogError is not null)
            _dialogError.SetText(MaterialLocale.Text(_errorKey));
    }

    /// <summary>Draws the month and panel again after the locale changes.</summary>
    private void ApplyLocale()
    {
        ApplyLocaleLabels();
        Rebuild();
    }

    private static void SetLabel(DomNode button, string label) =>
        button.SetAttr("aria-label", label).SetAttr("title", label);

    private void Move(int months)
    {
        ShowMonth(Month.AddMonths(months), true);
        _onMonthChange?.Invoke(Month);
    }

    private void GoToday()
    {
        var today = DateTime.Today;
        var previous = Month;
        SelectedDate = today;
        Month = new DateTime(today.Year, today.Month, 1);
        CancelEdit();
        Rebuild();

        if (previous != Month) _onMonthChange?.Invoke(Month);
        _onSelectDate?.Invoke(today);
    }

    private void ShowMonth(DateTime month, bool keepDay)
    {
        var first = new DateTime(month.Year, month.Month, 1);
        Month = first;

        if (keepDay)
        {
            var day = Math.Min(SelectedDate.Day, DateTime.DaysInMonth(first.Year, first.Month));
            SelectedDate = new DateTime(first.Year, first.Month, day);
        }
        else if (SelectedDate.Year != first.Year || SelectedDate.Month != first.Month)
        {
            SelectedDate = first;
        }

        CancelEdit();
        Rebuild();
    }

    private void PickDay(int index)
    {
        if (index < 0 || index >= CellCount) return;
        var date = DateAt(index);
        if (date is null) return;

        SelectedDate = date.Value;
        Month = new DateTime(date.Value.Year, date.Value.Month, 1);
        CancelEdit();
        Rebuild();
        _onSelectDate?.Invoke(date.Value);
    }

    private DateTime? DateAt(int index)
    {
        var lead = ((int)new DateTime(Month.Year, Month.Month, 1).DayOfWeek + 6) % 7;
        var day = index - lead + 1;
        if (day < 1 || day > DateTime.DaysInMonth(Month.Year, Month.Month)) return null;
        return new DateTime(Month.Year, Month.Month, day);
    }

    private int VisibleCells()
    {
        var lead = ((int)new DateTime(Month.Year, Month.Month, 1).DayOfWeek + 6) % 7;
        var days = DateTime.DaysInMonth(Month.Year, Month.Month);
        return ((lead + days + 6) / 7) * 7;
    }

    private void Rebuild()
    {
        BuildMonth();
        RebuildPanel();
    }

    private void BuildMonth()
    {
        _title.SetText(MaterialLocale.Text("calendar.monthTitle",
            MaterialLocale.Text("calendar.month." + Numbers.Digits(Month.Month)),
            MaterialLocale.Digits(Numbers.Digits(Month.Year))));
        var today = DateTime.Today;
        var visible = VisibleCells();

        for (var i = 0; i < CellCount; i++)
        {
            var cell = _cells[i];
            var day = _days[i];
            var date = DateAt(i);

            foreach (var node in _cellEventNodes[i]) node.Remove();
            _cellEventNodes[i].Clear();
            cell.ToggleClass("md-scheduler__cell--out", i >= visible);

            if (date is null)
            {
                cell.Class("md-scheduler__cell--blank");
                cell.RemoveClass("md-scheduler__cell--selected");
                day.SetText(string.Empty);
                day.SetDisabled(true);
                day.RemoveAttr("aria-label");
                day.RemoveAttr("aria-current");
                day.RemoveClass("md-scheduler__day--today").RemoveClass("md-scheduler__day--selected");
                continue;
            }

            var value = date.Value;
            cell.RemoveClass("md-scheduler__cell--blank");
            cell.ToggleClass("md-scheduler__cell--selected", value == SelectedDate);
            day.SetDisabled(false);
            day.SetText(MaterialLocale.Digits(Numbers.Digits(value.Day)));
            day.SetAttr("aria-label", SchedulerFormat.DayLabel(value));
            if (value == today.Date) day.SetAttr("aria-current", "date");
            else day.RemoveAttr("aria-current");
            day.ToggleClass("md-scheduler__day--today", value == today.Date);
            day.ToggleClass("md-scheduler__day--selected", value == SelectedDate);

            var dayEvents = EventsOn(value);
            foreach (var item in dayEvents)
            {
                var captured = item;
                var button = Dom.Create("button", "md-scheduler__event");
                button.SetAttr("type", "button");
                button.Add(Dom.Span("md-scheduler__event-time", SchedulerFormat.Time(captured.Start)));
                button.Add(Dom.Span("md-scheduler__event-title", captured.Title));
                button.On("click", () => BeginEdit(captured));
                _cellEvents[i].Add(button);
                _cellEventNodes[i].Add(button);
            }
        }
    }

    private List<ScheduleEvent> EventsOn(DateTime date)
    {
        var list = new List<ScheduleEvent>();
        foreach (var item in _events)
        {
            if (item.Date.Date == date.Date) list.Add(item);
        }

        SchedulerFormat.SortByStart(list);
        return list;
    }

    private void RebuildPanel()
    {
        _panel?.Remove();
        _panel = BuildPanel();
        _body.Add(_panel);
    }

    private DomNode BuildPanel()
    {
        var panel = Dom.Div("md-scheduler__panel");

        var head = Dom.Div("md-scheduler__panel-head");
        head.Add(Dom.Create("h3", "md-scheduler__panel-title", SchedulerFormat.LongDate(SelectedDate)));
        panel.Add(head);

        var agenda = Dom.Div("md-scheduler__agenda");
        var dayEvents = EventsOn(SelectedDate);
        if (dayEvents.Count == 0)
        {
            agenda.Add(Dom.Paragraph("md-scheduler__agenda-empty", MaterialLocale.Text("scheduler.noEvents")));
        }
        else
        {
            foreach (var item in dayEvents)
            {
                var captured = item;
                var row = Dom.Create("button", "md-scheduler__agenda-item");
                row.SetAttr("type", "button");
                row.Add(Dom.Span("md-scheduler__agenda-time", SchedulerFormat.TimeRange(captured)));
                var text = Dom.Div("md-scheduler__agenda-body");
                text.Add(Dom.Span("md-scheduler__agenda-name", captured.Title));
                if (!string.IsNullOrWhiteSpace(captured.Details))
                    text.Add(Dom.Span("md-scheduler__agenda-details", captured.Details!));
                row.Add(text);
                row.On("click", () => BeginEdit(captured));
                agenda.Add(row);
            }
        }
        panel.Add(agenda);

        return panel;
    }

    private void OpenEditor()
    {
        CloseDialog();

        var label = MaterialLocale.Text(EditorTitleKey);
        var dialog = Dom.Create("dialog", "md-dialog");
        dialog.Class("md-scheduler__dialog");
        dialog.Aria("label", label);

        var content = Dom.Div("md-dialog__content");
        _dialogHeading = Dom.Create("h2", "md-dialog__title", label);
        content.Add(_dialogHeading);

        var body = Dom.Div("md-dialog__body");
        var fields = Dom.Div("md-scheduler__fields");
        var titleInput = Input("text", _editTitle, MaterialLocale.Text("scheduler.eventTitle"));
        titleInput.SetAttr("autofocus", "autofocus");
        _dialogTitleInput = titleInput;
        _dialogTitleLabel = AddField(fields, MaterialLocale.Text("scheduler.title"), titleInput);
        var dateInput = Input("date", _editDate, null);
        _dialogDateLabel = AddField(fields, MaterialLocale.Text("scheduler.date"), dateInput);
        var startInput = Input("time", _editStart, null);
        _dialogStartLabel = AddField(fields, MaterialLocale.Text("scheduler.startTime"), startInput);
        var endInput = Input("time", _editEnd, null);
        _dialogEndLabel = AddField(fields, MaterialLocale.Text("scheduler.endTime"), endInput);
        var detailsInput = DetailsInput(_editDetails);
        _dialogDetailsInput = detailsInput;
        _dialogDetailsLabel = AddField(fields, MaterialLocale.Text("scheduler.details"), detailsInput);
        body.Add(fields);

        _dialogError = Dom.Create("p", "md-scheduler__error");
        _dialogError.SetAttr("role", "alert");
        _dialogError.SetAttr("hidden", "hidden");
        body.Add(_dialogError);
        content.Add(body);
        dialog.Add(content);

        var actions = Dom.Div("md-dialog__actions");
        _dialogDelete = null;
        if (_editing)
        {
            var delete = new Button(MaterialLocale.Text("scheduler.delete"), ButtonVariant.Outlined, DeleteEdit);
            delete.Root.Class("md-scheduler__delete");
            actions.Add(delete.Root);
            _dialogButtons.Add(delete.Root);
            _dialogDelete = delete;
        }
        var cancel = new Button(MaterialLocale.Text("scheduler.cancel"), ButtonVariant.Text, CancelEdit);
        var save = new Button(MaterialLocale.Text(_editing ? "scheduler.save" : "scheduler.addEvent"), ButtonVariant.Filled,
            () => SaveEdit(titleInput, dateInput, startInput, endInput, detailsInput));
        _dialogCancel = cancel;
        _dialogSave = save;
        actions.Add(cancel.Root, save.Root);
        _dialogButtons.Add(cancel.Root);
        _dialogButtons.Add(save.Root);
        dialog.Add(actions);

        Root.Add(dialog);
        _dialog = dialog;
        dialog.OnKey(key =>
        {
            if (key == "Escape") CancelEdit();
        });
        dialog.On("close", HandleDialogClosed);
        _dialogBackdrop = Dom.BindDialogBackdrop(dialog.Handle, CancelEdit);

        Dom.SetDialog(dialog.Handle, true);
        titleInput.Focus();
    }

    private void CloseDialog()
    {
        if (_dialog is null) return;

        var dialog = _dialog;
        _dialog = null;
        Dom.SetDialog(dialog.Handle, false);

        _dialogBackdrop?.Dispose();
        _dialogBackdrop = null;
        foreach (var button in _dialogButtons) button.Dispose();
        _dialogButtons.Clear();
        _dialogError = null;
        _dialogHeading = null;
        _dialogTitleLabel = null;
        _dialogDateLabel = null;
        _dialogStartLabel = null;
        _dialogEndLabel = null;
        _dialogDetailsLabel = null;
        _dialogTitleInput = null;
        _dialogDetailsInput = null;
        _dialogDelete = null;
        _dialogCancel = null;
        _dialogSave = null;

        dialog.Remove();
    }

    private void HandleDialogClosed()
    {
        if (_dialog is null) return;
        CancelEdit();
    }

    private static DomNode Input(string type, string value, string? placeholder)
    {
        var input = Dom.Create("input", "md-scheduler__input");
        input.SetAttr("type", type);
        if (placeholder is not null) input.SetAttr("placeholder", placeholder);
        input.Value = value;
        return input;
    }

    private static DomNode DetailsInput(string value)
    {
        var input = Dom.Create("textarea", "md-scheduler__input");
        input.SetAttr("rows", "3");
        input.SetAttr("placeholder", MaterialLocale.Text("scheduler.notes"));
        input.Value = value;
        return input;
    }

    private static DomNode AddField(DomNode fields, string label, DomNode input)
    {
        var field = Dom.Create("label", "md-scheduler__field");
        var text = Dom.Span("md-scheduler__label", label);
        field.Add(text);
        field.Add(input);
        fields.Add(field);
        return text;
    }

    private void BeginNew()
    {
        _editing = false;
        _editId = 0;
        _editTitle = string.Empty;
        _editDate = SchedulerFormat.Date(SelectedDate);
        _editStart = "09:00";
        _editEnd = "10:00";
        _editDetails = string.Empty;
        _errorKey = null;
        OpenEditor();
    }

    private void BeginEdit(ScheduleEvent item)
    {
        _editing = true;
        _editId = item.Id;
        _editTitle = item.Title;
        _editDate = SchedulerFormat.Date(item.Date);
        _editStart = SchedulerFormat.Time(item.Start);
        _editEnd = SchedulerFormat.Time(item.End);
        _editDetails = item.Details ?? string.Empty;
        _errorKey = null;
        SelectedDate = item.Date.Date;
        Month = new DateTime(SelectedDate.Year, SelectedDate.Month, 1);
        Rebuild();
        OpenEditor();
    }

    private void CancelEdit()
    {
        CloseDialog();
        ResetEditor();
    }

    private void ResetEditor()
    {
        _editing = false;
        _editId = 0;
        _errorKey = null;
    }

    private void SaveEdit(DomNode titleInput, DomNode dateInput, DomNode startInput, DomNode endInput, DomNode detailsInput)
    {
        _editTitle = titleInput.Value;
        _editDate = dateInput.Value;
        _editStart = startInput.Value;
        _editEnd = endInput.Value;
        _editDetails = detailsInput.Value;

        var title = _editTitle.Trim();
        var date = SchedulerFormat.ParseDate(_editDate);
        var start = SchedulerFormat.ParseTime(_editStart);
        var end = SchedulerFormat.ParseTime(_editEnd);
        var errorKey = SchedulerFormat.CheckKey(title, date, start, end);

        if (errorKey is not null)
        {
            _errorKey = errorKey;
            if (_dialogError is not null)
            {
                _dialogError.SetText(MaterialLocale.Text(errorKey));
                _dialogError.RemoveAttr("hidden");
            }
            return;
        }

        var day = date!.Value.Date;
        var startTime = start!.Value;
        var endTime = end!.Value;
        var details = string.IsNullOrWhiteSpace(_editDetails) ? null : _editDetails.Trim();
        var wasEdit = _editing;
        var existing = wasEdit ? Find(_editId) : null;

        if (existing is not null)
        {
            existing.Title = title;
            existing.Date = day;
            existing.Start = startTime;
            existing.End = endTime;
            existing.Details = details;
        }
        else
        {
            existing = AddInternal(new ScheduleEvent
            {
                Title = title,
                Date = day,
                Start = startTime,
                End = endTime,
                Details = details,
            });
            wasEdit = false;
        }

        SelectedDate = day;
        Month = new DateTime(day.Year, day.Month, 1);
        CancelEdit();
        Rebuild();

        var saved = Copy(existing);
        if (wasEdit) _onEdit?.Invoke(saved);
        else _onAdd?.Invoke(saved);
    }

    private void DeleteEdit()
    {
        if (!_editing) return;

        var existing = Find(_editId);
        if (existing is null)
        {
            CancelEdit();
            return;
        }

        var removed = Copy(existing);
        _events.Remove(existing);
        CancelEdit();
        Rebuild();
        _onDelete?.Invoke(removed);
    }

    private ScheduleEvent AddInternal(ScheduleEvent item)
    {
        var added = Copy(item);
        if (added.Id <= 0) added.Id = ++_nextId;
        else if (added.Id > _nextId) _nextId = added.Id;
        _events.Add(added);
        return added;
    }

    private ScheduleEvent? Find(int id)
    {
        foreach (var item in _events)
        {
            if (item.Id == id) return item;
        }
        return null;
    }

    private static void CopyFields(ScheduleEvent target, ScheduleEvent source)
    {
        target.Title = source.Title.Trim();
        target.Date = source.Date.Date;
        target.Start = source.Start;
        target.End = source.End;
        target.Details = string.IsNullOrWhiteSpace(source.Details) ? null : source.Details!.Trim();
    }

    private static ScheduleEvent Copy(ScheduleEvent source) => new()
    {
        Id = source.Id,
        Title = source.Title,
        Date = source.Date.Date,
        Start = source.Start,
        End = source.End,
        Details = source.Details,
    };
}
