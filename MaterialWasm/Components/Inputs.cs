using System;
using System.Collections.Generic;
using System.Runtime.InteropServices.JavaScript;

namespace MaterialWasm;

/// <summary>A single-line text field with a floating Material label.</summary>
public sealed class TextField
{
    private readonly DomNode _body;
    private readonly string _hint;
    private DomNode? _support;

    public DomNode Root { get; }

    public DomNode Input { get; }

    public TextField(string label, TextFieldType type = TextFieldType.Text, FieldVariant variant = FieldVariant.Outlined, string? supporting = null, string? leadingIcon = null)
    {
        Root = Dom.Create("label", "md-field " + VariantClass(variant));
        ControlSizeCss.ApplyDefault(Root);
        _body = Dom.Div("md-field__body");
        if (leadingIcon is not null)
        {
            Root.Class("md-field--leading");
            _body.Add(Icons.Create(leadingIcon, "md-icon md-field__leading"));
        }

        Input = Dom.Create("input", "md-field__input");
        Input.SetAttr("type", TypeName(type)).SetAttr("placeholder", " ");
        _body.Add(Input);
        _body.Add(Dom.Span("md-field__label", label));
        Root.Add(_body);

        if (type is TextFieldType.Date or TextFieldType.Time or TextFieldType.Month or TextFieldType.DateTimeLocal)
            Root.Class("md-field--fixed-label");

        _hint = supporting ?? string.Empty;
        if (_hint.Length > 0)
        {
            _support = Dom.Span("md-field__support", _hint);
            Root.Add(_support);
        }
    }

    private static string TypeName(TextFieldType type) => type switch
    {
        TextFieldType.Email => "email",
        TextFieldType.Password => "password",
        TextFieldType.Number => "number",
        TextFieldType.Search => "search",
        TextFieldType.Tel => "tel",
        TextFieldType.Url => "url",
        TextFieldType.Date => "date",
        TextFieldType.Time => "time",
        TextFieldType.Month => "month",
        TextFieldType.Week => "week",
        TextFieldType.DateTimeLocal => "datetime-local",
        TextFieldType.Color => "color",
        _ => "text",
    };

    public string Value
    {
        get => Input.Value;
        set => Input.Value = value;
    }

    public TextField SetValue(string value)
    {
        Input.Value = value;
        return this;
    }

    /// <summary>Puts a node inside the field, after the label, as a trailing action.</summary>
    public TextField Trailing(DomNode node)
    {
        _body.Add(node);
        return this;
    }

    public TextField Name(string name)
    {
        Input.SetAttr("name", name);
        return this;
    }

    public TextField Id(string id)
    {
        Input.Id(id);
        return this;
    }

    public TextField Autocomplete(string value)
    {
        Input.SetAttr("autocomplete", value);
        return this;
    }

    public TextField Required()
    {
        Input.SetAttr("required", "").Aria("required", "true");
        Root.Class("md-field--required");
        return this;
    }

    public TextField MaxLength(int length)
    {
        Input.SetAttr("maxlength", length.ToString());
        return this;
    }

    public TextField Attribute(string name, string value)
    {
        Input.SetAttr(name, value);
        return this;
    }

    public TextField OnInput(Action<string> handler)
    {
        Input.OnValue("input", handler);
        return this;
    }

    /// <summary>Runs when the field takes the focus.</summary>
    public TextField OnFocus(Action handler)
    {
        Input.On("focus", handler);
        return this;
    }

    /// <summary>Runs when the field loses the focus, with the text it holds then.</summary>
    public TextField OnBlur(Action<string> handler)
    {
        Input.OnValue("blur", handler);
        return this;
    }

    /// <summary>Runs when the user presses Enter in the field.</summary>
    public TextField OnEnter(Action handler)
    {
        Input.OnEnter(handler);
        return this;
    }

    public TextField Error(string? message)
    {
        Root.ToggleClass("md-field--error", message is not null);
        Input.Aria("invalid", message is null ? "false" : "true");

        if (message is null)
        {
            ErrorSupport.Clear(_support, Input);
            if (_support is null) return this;
            if (_hint.Length == 0)
            {
                _support.Remove();
                _support = null;
                return this;
            }

            _support.ToggleClass("md-field__support--error", false);
            _support.SetText(_hint);
            return this;
        }

        if (_support is null)
        {
            _support = Dom.Span("md-field__support md-field__support--error");
            Root.Add(_support);
        }
        else
        {
            _support.ToggleClass("md-field__support--error", true);
        }

        _support.SetText(message);
        ErrorSupport.Link(Input, _support, message);
        return this;
    }

    public TextField TrailingIcon(string icon, Action? onClick = null)
    {
        if (onClick is null)
        {
            _body.Add(Icons.Create(icon, "md-icon md-field__trailing"));
            return this;
        }

        var button = Dom.Create("button", "md-icon-button md-icon-button--small md-field__trailing");
        button.SetAttr("type", "button").SetAttr("aria-label", icon);
        button.Add(Icons.Create(icon));
        button.On("click", onClick);
        _body.Add(button);
        return this;
    }

    public TextField Focus()
    {
        Input.Focus();
        return this;
    }

    public TextField Size(ControlSize size)
    {
        ControlSizeCss.Apply(Root, size);
        return this;
    }

    private static string VariantClass(FieldVariant variant) =>
        variant == FieldVariant.Filled ? "md-field--filled" : "md-field--outlined";
}

/// <summary>A multiline field with a floating label.</summary>
public sealed class TextArea
{
    private DomNode? _support;

    public DomNode Root { get; }

    public DomNode Input { get; }

    public TextArea(string label, int rows = 4, FieldVariant variant = FieldVariant.Outlined)
    {
        Root = Dom.Create("label", "md-field md-field--textarea " + (variant == FieldVariant.Filled ? "md-field--filled" : "md-field--outlined"));
        ControlSizeCss.ApplyDefault(Root);
        var body = Dom.Div("md-field__body");
        Input = Dom.Create("textarea", "md-field__input");
        Input.SetAttr("rows", rows.ToString()).SetAttr("placeholder", " ");
        body.Add(Input);
        body.Add(Dom.Span("md-field__label", label));
        Root.Add(body);
    }

    public string Value
    {
        get => Input.Value;
        set => Input.Value = value;
    }

    public TextArea Name(string name)
    {
        Input.SetAttr("name", name);
        return this;
    }

    public TextArea Required()
    {
        Input.SetAttr("required", "").Aria("required", "true");
        Root.Class("md-field--required");
        return this;
    }

    public TextArea MaxLength(int length)
    {
        Input.SetAttr("maxlength", length.ToString());
        return this;
    }

    public TextArea OnInput(Action<string> handler)
    {
        Input.OnValue("input", handler);
        return this;
    }

    /// <summary>Runs when the field takes the focus.</summary>
    public TextArea OnFocus(Action handler)
    {
        Input.On("focus", handler);
        return this;
    }

    /// <summary>Runs when the field loses the focus, with the text it holds then.</summary>
    public TextArea OnBlur(Action<string> handler)
    {
        Input.OnValue("blur", handler);
        return this;
    }

    /// <summary>Runs when the user presses Enter in the field.</summary>
    public TextArea OnEnter(Action handler)
    {
        Input.OnEnter(handler);
        return this;
    }

    public TextArea Error(string? message)
    {
        Root.ToggleClass("md-field--error", message is not null);
        Input.Aria("invalid", message is null ? "false" : "true");
        if (message is null)
        {
            ErrorSupport.Clear(_support, Input);
            if (_support is null) return this;
            _support.Remove();
            _support = null;
            return this;
        }
        if (_support is null)
        {
            _support = Dom.Span("md-field__support md-field__support--error");
            Root.Add(_support);
        }
        _support.SetText(message);
        ErrorSupport.Link(Input, _support, message);
        return this;
    }

    public TextArea Focus()
    {
        Input.Focus();
        return this;
    }

    public TextArea Size(ControlSize size)
    {
        ControlSizeCss.Apply(Root, size);
        return this;
    }
}

/// <summary>A text field that suggests matching options while the user types.</summary>
public sealed class Autocomplete
{
    private static int _names;

    private readonly TextField _field;
    private readonly DomNode _panel;
    private readonly DomNode _empty;
    private readonly DomNode _chips;
    private readonly DomNode _status;
    private readonly List<DomNode> _items = new();
    private readonly List<DomNode> _labels = new();
    private readonly List<string> _itemValues = new();
    private readonly List<string> _picked = new();
    private readonly List<Chip> _chipList = new();
    private readonly Subscription _outside;
    private readonly Action<string>? _changed;
    private Action<IReadOnlyList<string>>? _onSelectionChanged;
    private Func<string, string[]>? _search;
    private string[] _options;
    private bool _multi;
    private int _max;
    private int _active = -1;
    private int _shown;
    private bool _disabled;
    private ControlSize? _size;
    private readonly string _prefix = "md-combo-" + System.Threading.Interlocked.Increment(ref _names);

    public DomNode Root { get; }

    public Autocomplete(string label, string[] options, Action<string>? onChange = null, string? leadingIcon = "search")
    {
        _options = options ?? Array.Empty<string>();
        _changed = onChange;

        Root = Dom.Div("md-combo");
        ControlSizeCss.ApplyDefault(Root);
        _field = new TextField(label, leadingIcon: leadingIcon).Autocomplete("off");
        _field.Input.Id(_prefix + "-input").Role("combobox").Aria("autocomplete", "list")
            .Aria("haspopup", "listbox").Aria("expanded", "false").Aria("controls", _prefix + "-listbox");
        Root.Add(_field.Root);

        _chips = Dom.Div("md-combo__chips");
        _chips.Role("group").Aria("label", MaterialLocale.Text("select.selectedValues"));
        Root.Add(_chips);

        _panel = Dom.Div("md-combo__panel");
        _panel.Id(_prefix + "-listbox").SetAttr("role", "listbox");
        Root.Add(_panel);

        _empty = Dom.Span("md-combo__empty", MaterialLocale.Text("select.noMatches"));
        _panel.Add(_empty);

        _status = Dom.Span("md-combo__status");
        _status.Role("status").Aria("live", "polite");
        Root.Add(_status);

        _field.OnInput(text =>
        {
            if (_disabled) return;
            Build(text);
            Root.ToggleClass("md-combo--open", true);
            _field.Input.Aria("expanded", "true");
        });
        _field.Input.On("focus", () =>
        {
            if (!_disabled) Open(true);
        });
        _field.Input.OnKey(HandleKey);
        _outside = Dom.BindOutside(Root.Handle, _field.Root.Handle);
        Root.Keep(_outside);
        Root.On("close", () => Open(false));

        Build(string.Empty);
    }

    /// <summary>The picked values. With <see cref="Multi"/> on, the value is a comma list.</summary>
    public string Value
    {
        get => _multi ? string.Join(", ", _picked) : _field.Value;
        set
        {
            if (_multi)
            {
                SetValues((value ?? string.Empty).Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries));
                return;
            }

            _field.SetValue(value);
        }
    }

    public string[] Values => _picked.ToArray();

    /// <summary>Sets the picked values in multi mode. Unknown or repeated values are ignored.</summary>
    public Autocomplete SetValues(IEnumerable<string> values)
    {
        if (!_multi)
        {
            _multi = true;
            _panel.Aria("multiselectable", "true");
        }

        _picked.Clear();
        if (values is not null)
        {
            foreach (var value in values)
            {
                if (_max > 0 && _picked.Count >= _max) break;
                if (value is null || Array.IndexOf(_options, value) < 0 || _picked.Contains(value)) continue;
                _picked.Add(value);
            }
        }

        _field.SetValue(string.Empty);
        ApplyPicks();
        return this;
    }

    public Autocomplete Name(string name)
    {
        _field.Name(name);
        return this;
    }

    public Autocomplete Required()
    {
        _field.Required();
        return this;
    }

    public Autocomplete OnChange(Action<string> handler)
    {
        _field.Input.OnValue("change", handler);
        return this;
    }

    /// <summary>Runs with the picked values after a user pick or chip removal.</summary>
    public Autocomplete OnSelectionChanged(Action<IReadOnlyList<string>> handler)
    {
        _onSelectionChanged = handler;
        return this;
    }

    /// <summary>True makes the control unavailable, so it cannot be opened or changed.</summary>
    public Autocomplete Disabled(bool disabled = true)
    {
        _disabled = disabled;
        Root.ToggleClass("md-field--disabled", disabled);
        _field.Input.SetDisabled(disabled);
        foreach (var item in _items) item.SetDisabled(disabled);
        foreach (var chip in _chipList) chip.RemoveButton?.SetDisabled(disabled);
        return this;
    }

    public Autocomplete Error(string? message)
    {
        _field.Error(message);
        return this;
    }

    public Autocomplete Size(ControlSize size)
    {
        _size = size;
        ControlSizeCss.Apply(Root, size);
        _field.Size(size);
        foreach (var chip in _chipList) chip.Size(size);
        return this;
    }

    /// <summary>Supplies the options for each query, instead of a fixed array.</summary>
    public Autocomplete Source(Func<string, string[]> search)
    {
        _search = search;
        return this;
    }

    /// <summary>Turns a pick into a chip and keeps the list open. A maximum of 0 means no limit.</summary>
    public Autocomplete Multi(int max = 0)
    {
        _multi = true;
        _max = max < 0 ? 0 : max;
        _panel.Aria("multiselectable", "true");
        if (_max > 0 && _picked.Count > _max)
        {
            _picked.RemoveRange(_max, _picked.Count - _max);
            ApplyPicks();
        }
        return this;
    }

    private void HandleKey(string key)
    {
        if (_disabled) return;

        switch (key)
        {
            case "Backspace":
            case "Delete":
                if (_multi && _field.Value.Length == 0 && _picked.Count > 0)
                {
                    RemovePick(_picked[_picked.Count - 1]);
                }
                break;
            case "ArrowDown":
                Move(1);
                break;
            case "ArrowUp":
                Move(-1);
                break;
            case "Enter":
                if (_active >= 0 && _active < _shown)
                {
                    Choose(_active);
                }
                break;
            case "Escape":
                Open(false);
                break;
        }
    }

    private void Move(int step)
    {
        if (!Root.HasClass("md-combo--open")) Open(true);

        var count = _shown;
        if (count == 0) return;

        _active = _active < 0
            ? (step > 0 ? 0 : count - 1)
            : (_active + step + count) % count;

        for (var i = 0; i < count; i++)
        {
            _items[i].ToggleClass("md-combo__item--active", i == _active);
        }

        _field.Input.Aria("activedescendant", _prefix + "-option-" + _active);
    }

    private void ApplyPicks()
    {
        foreach (var chip in _chipList) chip.Remove();
        _chipList.Clear();

        foreach (var pick in _picked)
        {
            var value = pick;
            var chip = new Chip(value, null, false, false, true, null, () => RemovePick(value));
            if (_size is not null) chip.Size(_size.Value);
            chip.RemoveButton?.SetDisabled(_disabled);
            _chips.Add(chip.Root);
            _chipList.Add(chip);
        }

        _status.SetText(_picked.Count == 0
            ? string.Empty
            : MaterialLocale.Text("select.selected", MaterialLocale.Number(_picked.Count, 0)));
        Build(string.Empty);
    }

    /// <summary>Builds the list for one query. The query part of each match is bold.</summary>
    private void Build(string query)
    {
        _itemValues.Clear();
        _active = -1;
        _field.Input.RemoveAttr("aria-activedescendant");

        var all = _search is null ? _options : _search(query);
        if (_search is not null) _options = all;

        var shown = 0;
        for (var i = 0; i < all.Length; i++)
        {
            var option = all[i];
            if (_search is null && query.Length > 0 &&
                !option.Contains(query, StringComparison.OrdinalIgnoreCase)) continue;
            if (_multi && _picked.Contains(option)) continue;

            DomNode item;
            DomNode label;

            if (shown < _items.Count)
            {
                item = _items[shown];
                label = _labels[shown];
            }
            else
            {
                // A button keeps its handler and is used again for the next
                // query, so a keystroke adds no handler and no node.
                var position = _items.Count;
                item = Dom.Create("button", "md-combo__item");
                item.SetAttr("type", "button").SetAttr("tabindex", "-1")
                    .Role("option").Id(_prefix + "-option-" + position).Aria("selected", "false");
                if (_disabled) item.SetDisabled(true);
                item.Add(Icons.Create("search", "md-icon md-combo__item-icon"));
                label = Dom.Span("md-combo__item-label");
                item.Add(label);
                item.On("click", () => Choose(position));
                _panel.Add(item);
                _items.Add(item);
                _labels.Add(label);
            }

            item.RemoveClass("md-combo__item--hidden");
            item.ToggleClass("md-combo__item--active", false);
            FillLabel(label, option, query);
            _itemValues.Add(option);
            shown++;
        }

        for (var i = shown; i < _items.Count; i++) _items[i].Class("md-combo__item--hidden");

        _shown = shown;
        _panel.Add(_empty);
        _empty.ToggleClass("md-combo__empty--hidden", shown > 0);
    }

    /// <summary>Writes the option into a label, with the query part in bold.</summary>
    private static void FillLabel(DomNode span, string option, string query)
    {
        span.SetHtml(string.Empty);

        var at = query.Length == 0 ? -1 : option.IndexOf(query, StringComparison.OrdinalIgnoreCase);
        if (at < 0)
        {
            span.SetText(option);
            return;
        }

        if (at > 0) span.Add(Dom.Span(string.Empty, option[..at]));
        span.Add(Dom.Create("strong", string.Empty, option.Substring(at, query.Length)));
        if (at + query.Length < option.Length)
        {
            span.Add(Dom.Span(string.Empty, option[(at + query.Length)..]));
        }
    }

    private void Choose(int position)
    {
        if (_disabled || position < 0 || position >= _itemValues.Count) return;

        var value = _itemValues[position];
        if (_multi)
        {
            AddPick(value);
            return;
        }

        _field.SetValue(value);
        Open(false);
        _changed?.Invoke(value);
    }

    private void AddPick(string value)
    {
        if (_disabled || _picked.Contains(value)) return;
        if (_max > 0 && _picked.Count >= _max) return;

        _picked.Add(value);
        _field.SetValue(string.Empty);
        ApplyPicks();
        _changed?.Invoke(Value);
        _onSelectionChanged?.Invoke(Values);
    }

    private void RemovePick(string value)
    {
        if (_disabled) return;

        var index = _picked.IndexOf(value);
        if (index < 0) return;

        _picked.RemoveAt(index);
        ApplyPicks();
        _changed?.Invoke(Value);
        _onSelectionChanged?.Invoke(Values);
        Open(true);
        _field.Input.Focus();
    }

    private void Open(bool open)
    {
        Root.ToggleClass("md-combo--open", open);
        _field.Input.Aria("expanded", open ? "true" : "false");
        if (open)
        {
            Build(_field.Value);
        }
        else
        {
            _active = -1;
            _field.Input.RemoveAttr("aria-activedescendant");
        }
    }
}

/// <summary>A select field with one value or several values, shown as chips.</summary>
public sealed class SelectField
{
    private static int _names;

    private readonly string[] _options;
    private readonly List<string> _picked = new();
    private readonly List<Chip> _chipList = new();
    private readonly List<DomNode> _optionNodes = new();
    private readonly List<Action> _watchers = new();
    private readonly string _prefix = "md-select-" + System.Threading.Interlocked.Increment(ref _names);
    private readonly string _labelId;
    private readonly string _selectId;
    private readonly DomNode _label;
    private readonly DomNode _singleBody;
    private readonly DomNode _multiBody;
    private readonly DomNode _trigger;
    private readonly DomNode _chips;
    private readonly DomNode _panel;
    private readonly DomNode _status;
    private readonly Action<string>? _changed;
    private Action<IReadOnlyList<string>>? _onSelectionChanged;
    private DomNode? _support;
    private string? _errorMessage;
    private bool _multi;
    private bool _open;
    private bool _disabled;
    private bool _required;
    private int _active = -1;
    private ControlSize? _size;

    public DomNode Root { get; }

    public DomNode Select { get; private set; }

    internal bool IsMulti => _multi;

    public SelectField(string label, string[] options, string? selected = null, Action<string>? onChange = null, FieldVariant variant = FieldVariant.Outlined)
    {
        _options = options ?? Array.Empty<string>();
        _changed = onChange;
        _labelId = _prefix + "label";
        _selectId = _prefix + "select";

        Root = Dom.Create("div", "md-field md-field--select " + (variant == FieldVariant.Filled ? "md-field--filled" : "md-field--outlined"));
        ControlSizeCss.ApplyDefault(Root);
        _label = Dom.Create("label", "md-field__label", label).Id(_labelId);
        _label.SetAttr("for", _selectId);
        Root.Add(_label);

        _singleBody = Dom.Div("md-field__body");
        Select = Dom.Create("select", "md-field__input").Id(_selectId).Aria("labelledby", _labelId);
        if (selected is null)
        {
            // An empty, hidden first option keeps the label inside the field
            // until the user picks a value, like an input placeholder.
            var placeholder = Dom.Create("option");
            placeholder.SetAttr("value", string.Empty).SetAttr("hidden", string.Empty);
            Select.Add(placeholder);
        }
        foreach (var option in _options)
        {
            var item = Dom.Create("option");
            item.SetAttr("value", option).SetText(option);
            Select.Add(item);
        }
        _singleBody.Add(Select);
        _singleBody.Add(Icons.Create("expand_more", "md-icon md-select__chevron"));
        Root.Add(_singleBody);

        _multiBody = Dom.Div("md-field__body");
        _multiBody.SetAttr("hidden", string.Empty);
        _trigger = Dom.Create("div", "md-select__trigger").SetAttr("tabindex", "0")
            .Role("combobox").Aria("labelledby", _labelId).Aria("haspopup", "listbox")
            .Aria("expanded", "false").Aria("controls", _prefix + "listbox");
        _trigger.On("click", ToggleOpen);
        _trigger.OnKey(TriggerKey);
        _multiBody.Add(_trigger);

        _chips = Dom.Div("md-combo__chips");
        _chips.Role("group").Aria("label", MaterialLocale.Text("select.selectedValues"));
        _multiBody.Add(_chips);
        _multiBody.Add(Icons.Create("expand_more", "md-icon md-select__chevron"));
        Root.Add(_multiBody);

        _panel = Dom.Div("md-combo__panel");
        _panel.Id(_prefix + "listbox").SetAttr("role", "listbox").Aria("multiselectable", "true");
        Root.Add(_panel);

        _status = Dom.Span("md-combo__status");
        _status.Role("status").Aria("live", "polite");
        Root.Add(_status);

        if (selected is not null)
        {
            Select.Value = selected;
            Root.Class("md-field--filled-label");
        }

        Select.OnValue("change", value =>
        {
            Root.ToggleClass("md-field--filled-label", !string.IsNullOrEmpty(value));
            _changed?.Invoke(value);
        });

        Root.Keep(Dom.BindOutside(Root.Handle, Root.Handle));
        Root.On("close", () =>
        {
            if (_open) Open(false);
        });
    }

    public string Value
    {
        get => _multi ? string.Join(", ", _picked) : Select.Value;
        set
        {
            if (_multi)
            {
                SetValues((value ?? string.Empty).Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries));
                return;
            }

            Select.Value = value;
            Root.ToggleClass("md-field--filled-label", !string.IsNullOrEmpty(value));
        }
    }

    /// <summary>The picked values in multi mode, in pick order.</summary>
    public IReadOnlyList<string> Values => _picked.ToArray();

    /// <summary>Takes several values. It turns the field into a multi-select field.</summary>
    public SelectField Multi()
    {
        if (_multi) return this;

        _multi = true;
        Root.Class("md-field--multi").Class("md-combo");
        _singleBody.SetAttr("hidden", string.Empty);
        _multiBody.RemoveAttr("hidden");
        _label.RemoveAttr("for");
        Select.RemoveAttr("name").RemoveAttr("required").RemoveAttr("aria-required")
            .RemoveAttr("aria-invalid").RemoveAttr("aria-describedby");
        Select.SetDisabled(true);
        Select = _trigger;
        if (_required) Required();
        if (_errorMessage is not null) Error(_errorMessage);
        BuildOptions();
        ApplyPicks();
        return this;
    }

    /// <summary>Replaces the picked values in multi mode. Unknown or repeated values are ignored.</summary>
    public SelectField SetValues(IEnumerable<string> values)
    {
        if (!_multi) Multi();

        _picked.Clear();
        if (values is not null)
        {
            foreach (var value in values)
            {
                if (value is null || Array.IndexOf(_options, value) < 0 || _picked.Contains(value)) continue;
                _picked.Add(value);
            }
        }

        ApplyPicks();
        return this;
    }

    /// <summary>Runs with the picked values after a user pick or chip removal.</summary>
    public SelectField OnSelectionChanged(Action<IReadOnlyList<string>> handler)
    {
        _onSelectionChanged = handler;
        return this;
    }

    /// <summary>True makes the control unavailable, so it cannot be opened or changed.</summary>
    public SelectField Disabled(bool disabled = true)
    {
        _disabled = disabled;
        // The multi trigger is a div, not a form control, so it uses
        // aria-disabled and stays focusable, as the Razor control does. The
        // single select is a native select and keeps its native disabled state.
        if (disabled) _trigger.Aria("disabled", "true");
        else _trigger.RemoveAttr("aria-disabled");
        if (!_multi) Select.SetDisabled(disabled);
        foreach (var option in _optionNodes) option.SetDisabled(disabled);
        foreach (var chip in _chipList) chip.RemoveButton?.SetDisabled(disabled);
        Root.ToggleClass("md-field--disabled", disabled);
        return this;
    }

    public SelectField Name(string name)
    {
        Select.SetAttr("name", name);
        return this;
    }

    public SelectField Required()
    {
        _required = true;
        Root.Class("md-field--required");
        if (_multi) _trigger.Aria("required", "true");
        else Select.SetAttr("required", "").Aria("required", "true");
        return this;
    }

    public SelectField Error(string? message)
    {
        _errorMessage = message;
        Root.ToggleClass("md-field--error", message is not null);
        Select.Aria("invalid", message is null ? "false" : "true");
        if (message is null)
        {
            ErrorSupport.Clear(_support, Select);
            if (_support is null) return this;
            _support.Remove();
            _support = null;
            return this;
        }

        if (_support is null)
        {
            _support = Dom.Span("md-field__support md-field__support--error");
            Root.Add(_support);
        }

        _support.SetText(message);
        ErrorSupport.Link(Select, _support, message);
        return this;
    }

    public SelectField OnChange(Action<string> handler)
    {
        Select.OnValue("change", handler);
        return this;
    }

    public SelectField Size(ControlSize size)
    {
        _size = size;
        ControlSizeCss.Apply(Root, size);
        foreach (var chip in _chipList) chip.Size(size);
        return this;
    }

    internal void WhenSelectionChanged(Action handler)
    {
        _watchers.Add(handler);
        Root.Keep(new Subscription(() => _watchers.Remove(handler)));
    }

    private void BuildOptions()
    {
        if (_optionNodes.Count > 0) return;

        for (var i = 0; i < _options.Length; i++)
        {
            var option = _options[i];
            var index = i;
            var button = Dom.Create("button", "md-combo__item")
                .SetAttr("type", "button").SetAttr("tabindex", "-1")
                .Role("option").Id(OptionId(index)).Aria("selected", "false");
            if (_disabled) button.SetDisabled(true);
            button.Add(Dom.Span("md-combo__item-label", option));
            button.On("click", () => TogglePick(index));
            _panel.Add(button);
            _optionNodes.Add(button);
        }
    }

    private string OptionId(int index) => _prefix + "option-" + Numbers.Digits(index);

    private void ApplyPicks()
    {
        foreach (var chip in _chipList) chip.Remove();
        _chipList.Clear();

        foreach (var pick in _picked)
        {
            var value = pick;
            var chip = new Chip(value, null, false, false, true, null, () => RemovePick(value));
            if (_size is not null) chip.Size(_size.Value);
            chip.RemoveButton?.SetDisabled(_disabled);
            _chips.Add(chip.Root);
            _chipList.Add(chip);
        }

        Root.ToggleClass("md-field--filled-label", _picked.Count > 0);
        for (var i = 0; i < _optionNodes.Count; i++)
        {
            var on = _picked.Contains(_options[i]);
            _optionNodes[i].ToggleClass("md-combo__item--selected", on)
                .ToggleClass("md-combo__item--active", i == _active)
                .Aria("selected", on ? "true" : "false");
        }

        _status.SetText(_picked.Count == 0
            ? string.Empty
            : MaterialLocale.Text("select.selected", MaterialLocale.Number(_picked.Count, 0)));
    }

    private void TogglePick(int index)
    {
        if (_disabled || index < 0 || index >= _options.Length) return;

        var option = _options[index];
        var at = _picked.IndexOf(option);
        if (at >= 0) _picked.RemoveAt(at);
        else _picked.Add(option);

        _active = index;
        ApplyPicks();
        UpdateActive();
        NotifySelection();
    }

    private void RemovePick(string value)
    {
        if (_disabled) return;

        var index = _picked.IndexOf(value);
        if (index < 0) return;

        _picked.RemoveAt(index);
        ApplyPicks();
        NotifySelection();
        _trigger.Focus();
    }

    private void NotifySelection()
    {
        _onSelectionChanged?.Invoke(Values);
        foreach (var watcher in _watchers.ToArray()) watcher();
    }

    private void ToggleOpen()
    {
        if (_disabled) return;
        Open(!_open);
    }

    private void Open(bool open)
    {
        _open = open;
        Root.ToggleClass("md-combo--open", open);
        _trigger.Aria("expanded", open ? "true" : "false");
        if (!open)
        {
            _active = -1;
            UpdateActive();
        }
    }

    private void TriggerKey(string key)
    {
        if (_disabled) return;

        switch (key)
        {
            case "ArrowDown":
                if (!_open) Open(true);
                MoveActive(1);
                break;
            case "ArrowUp":
                if (!_open) Open(true);
                MoveActive(-1);
                break;
            case "Home":
                if (!_open) Open(true);
                _active = _options.Length > 0 ? 0 : -1;
                UpdateActive();
                break;
            case "End":
                if (!_open) Open(true);
                _active = _options.Length - 1;
                UpdateActive();
                break;
            case "Enter":
            case " ":
                if (_open && _active >= 0) TogglePick(_active);
                else Open(!_open);
                break;
            case "Escape":
                if (_open) Open(false);
                break;
        }
    }

    private void MoveActive(int step)
    {
        var count = _options.Length;
        if (count == 0) return;

        _active = _active < 0
            ? (step > 0 ? 0 : count - 1)
            : (_active + step + count) % count;
        UpdateActive();
    }

    private void UpdateActive()
    {
        for (var i = 0; i < _optionNodes.Count; i++)
        {
            _optionNodes[i].ToggleClass("md-combo__item--active", i == _active);
        }

        if (_open && _active >= 0) _trigger.Aria("activedescendant", OptionId(_active));
        else _trigger.RemoveAttr("aria-activedescendant");
    }
}

/// <summary>A rounded search field with an inline clear action.</summary>
public sealed class SearchBar
{
    private DomNode? _support;

    public DomNode Root { get; }

    public DomNode Input { get; }

    public SearchBar(string placeholder = "Search", Action<string>? onInput = null, Action? onSubmit = null)
    {
        Root = Dom.Div("md-search");
        ControlSizeCss.ApplyDefault(Root);
        Root.SetAttr("role", "search");
        Root.Add(Icons.Create("search", "md-icon md-search__icon"));
        Input = Dom.Create("input", "md-search__input");
        Input.SetAttr("type", "search").SetAttr("placeholder", placeholder).SetAttr("aria-label", placeholder);
        Root.Add(Input);
        var clear = new IconButton("close", "Clear search");
        clear.Root.Class("md-search__clear");
        clear.OnClick(() =>
        {
            Input.Value = string.Empty;
            Input.Focus();
            onInput?.Invoke(string.Empty);
        });
        Root.Add(clear.Root);

        if (onInput is not null) Input.OnValue("input", onInput);
        if (onSubmit is not null) Input.OnEnter(onSubmit);
    }

    public SearchBar Error(string? message)
    {
        Root.ToggleClass("md-search--error", message is not null);
        Input.Aria("invalid", message is null ? "false" : "true");
        if (message is null)
        {
            ErrorSupport.Clear(_support, Input);
            if (_support is null) return this;
            _support.Remove();
            _support = null;
            return this;
        }

        if (_support is null)
        {
            _support = Dom.Span("md-search__support md-search__support--error");
            Root.Add(_support);
        }

        _support.SetText(message);
        ErrorSupport.Link(Input, _support, message);
        return this;
    }

    public SearchBar Size(ControlSize size)
    {
        ControlSizeCss.Apply(Root, size);
        return this;
    }

    public string Value
    {
        get => Input.Value;
        set => Input.Value = value;
    }
}

/// <summary>A dashed file picker that shows the selected file names.</summary>
public sealed class FileField
{
    private static int _names;
    private readonly string _inputId;
    private readonly string _labelId;
    private readonly DomNode _name;
    private readonly DomNode _actions;
    private readonly DomNode _audio;
    private readonly DomNode _audioControls;
    private readonly Action<string[]>? _onChange;
    private DomNode? _support;
    private Action<PickedFile[]>? _onFiles;

    public DomNode Root { get; }

    public DomNode Input { get; }

    public FileField(string label, string accept = "*/*", bool multiple = false, Action<string[]>? onChange = null)
    {
        _onChange = onChange;
        _inputId = "md-upload-" + System.Threading.Interlocked.Increment(ref _names);
        _labelId = _inputId + "-label";
        Root = Dom.Div("md-upload");
        ControlSizeCss.ApplyDefault(Root);
        Input = Dom.Create("input", "md-upload__input").Id(_inputId).Aria("labelledby", _labelId);
        Input.SetAttr("type", "file").SetAttr("accept", accept);
        if (multiple) Input.SetAttr("multiple", "");

        var pick = Dom.Create("label", "md-upload__pick").SetAttr("for", _inputId);
        pick.Add(Icons.Create("cloud_upload", "md-icon md-upload__icon"));
        var text = Dom.Div("md-upload__text");
        text.Add(Dom.Span("md-upload__label", label).Id(_labelId));
        _name = Dom.Span("md-upload__name", "No file selected").Aria("live", "polite");
        text.Add(_name);
        pick.Add(text);
        Root.Add(pick);

        _actions = Dom.Div("md-upload__actions").SetAttr("hidden", string.Empty);
        _actions.Add(ActionButton("close", "Clear file", () =>
        {
            Clear();
            Dom.Focus(Input.Handle);
        }));

        _audioControls = Dom.Div("md-upload__audio-controls").SetAttr("hidden", string.Empty);
        _audio = Dom.Create("audio", "md-upload__audio").SetAttr("preload", "metadata");
        _audioControls.Add(_audio);
        _audioControls.Add(ActionButton("play_arrow", "Play audio", () => Dom.AudioPlay(_audio.Handle)));
        _audioControls.Add(ActionButton("pause", "Pause audio", () => Dom.AudioPause(_audio.Handle)));
        _audioControls.Add(ActionButton("stop", "Stop audio", () => Dom.AudioStop(_audio.Handle)));
        _actions.Add(_audioControls);
        Root.Add(_actions);
        Root.Add(Input);

        Input.On("change", () =>
        {
            var files = Files;
            var names = ShowFiles(files);
            _onChange?.Invoke(names);
            _onFiles?.Invoke(files);
        });
    }

    /// <summary>The files that the user chose, with the name, the size and the type of each.</summary>
    public PickedFile[] Files
    {
        get
        {
            var lines = Dom.FileInfo(Input.Handle);
            var files = new PickedFile[lines.Length];
            for (var i = 0; i < lines.Length; i++) files[i] = PickedFile.Parse(lines[i]);
            return files;
        }
    }

    /// <summary>
    /// Runs when the user chooses files, with the name, the size and the type of
    /// each, so a page can check a file before it sends it.
    /// </summary>
    public FileField OnFiles(Action<PickedFile[]> handler)
    {
        _onFiles = handler;
        return this;
    }

    /// <summary>
    /// Empties the field, stops its audio and tells the callbacks that the field
    /// is empty. The user can then pick the same file again.
    /// </summary>
    public FileField Clear()
    {
        Dom.ClearFile(Input.Handle);
        ShowFiles(Array.Empty<PickedFile>());
        _onChange?.Invoke(Array.Empty<string>());
        _onFiles?.Invoke(Array.Empty<PickedFile>());
        return this;
    }

    private static DomNode ActionButton(string icon, string label, Action action)
    {
        var button = new IconButton(icon, label, action).Small();
        button.Root.Class("md-upload__action");
        return button.Root;
    }

    private static string[] NamesOf(PickedFile[] files)
    {
        var names = new string[files.Length];
        for (var i = 0; i < files.Length; i++) names[i] = files[i].Name;
        return names;
    }

    private string[] ShowFiles(PickedFile[] files)
    {
        var names = NamesOf(files);
        _name.SetText(names.Length == 0 ? "No file selected" : string.Join(", ", names));
        _actions.SetAttr("hidden", files.Length == 0 ? string.Empty : null);
        _audioControls.SetAttr("hidden", Dom.AudioLoad(_audio.Handle, Input.Handle) ? null : string.Empty);
        return names;
    }

    public FileField Error(string? message)
    {
        Root.ToggleClass("md-upload--error", message is not null);
        Input.Aria("invalid", message is null ? "false" : "true");
        if (message is null)
        {
            ErrorSupport.Clear(_support, Input);
            if (_support is null) return this;
            _support.Remove();
            _support = null;
            return this;
        }

        if (_support is null)
        {
            _support = Dom.Span("md-upload__support md-upload__support--error");
            Root.Add(_support);
        }

        _support.SetText(message);
        ErrorSupport.Link(Input, _support, message);
        return this;
    }

    public FileField Size(ControlSize size)
    {
        ControlSizeCss.Apply(Root, size);
        return this;
    }

    /// <summary>
    /// Marks the picker as required: the input carries the attribute and the
    /// label carries the star.
    /// </summary>
    public FileField Required()
    {
        Input.SetAttr("required", "").Aria("required", "true");
        Root.Class("md-upload--required");
        return this;
    }

    public FileField Name(string name)
    {
        Input.SetAttr("name", name);
        return this;
    }
}

/// <summary>One file that the user chose, with its name, size in bytes and type.</summary>
public sealed class PickedFile
{
    public string Name { get; }

    public long Size { get; }

    public string Type { get; }

    public PickedFile(string name, long size, string type)
    {
        Name = name;
        Size = size;
        Type = type;
    }

    /// <summary>Reads one line of the file list: name, size and type, told apart by a tab.</summary>
    internal static PickedFile Parse(string line)
    {
        var parts = line.Split('\t');
        long size = 0;
        if (parts.Length > 1) long.TryParse(parts[1], out size);

        return new PickedFile(
            parts.Length > 0 ? parts[0] : string.Empty,
            size,
            parts.Length > 2 ? parts[2] : string.Empty);
    }
}

/// <summary>A row of single-digit boxes that collects a one-time code.</summary>
public sealed class OtpField
{
    private readonly DomNode[] _cells;
    private readonly string _hint;
    private DomNode? _support;
    private readonly Action<string>? _changed;
    private readonly Action<string>? _complete;
    private readonly int _length;

    public DomNode Root { get; }

    public OtpField(
        string label = "Verification code",
        int length = 6,
        Action<string>? onChange = null,
        Action<string>? onComplete = null,
        string? supporting = null)
    {
        _length = length < 2 ? 2 : length;
        _changed = onChange;
        _complete = onComplete;

        Root = Dom.Div("md-otp");
        ControlSizeCss.ApplyDefault(Root);
        Root.Role("group").Aria("label", label);
        Root.Add(Dom.Span("md-otp__label", label));

        var boxes = Dom.Div("md-otp__boxes");
        _cells = new DomNode[_length];
        for (var i = 0; i < _length; i++)
        {
            // An even count gets a short dash in the middle, like a printed code.
            if (i == _length / 2 && _length % 2 == 0) boxes.Add(Dom.Span("md-otp__gap", "–"));

            var index = i;
            var cell = Dom.Create("input", "md-otp__cell");
            cell.SetAttr("type", "text")
                .SetAttr("inputmode", "numeric")
                .SetAttr("autocomplete", i == 0 ? "one-time-code" : "off");
            cell.Aria("label", label + " digit " + (i + 1));
            cell.OnValue("input", value => Type(index, value));
            cell.OnKey(key => Press(index, key));
            _cells[i] = cell;
            boxes.Add(cell);
        }

        Root.Add(boxes);

        _hint = supporting ?? string.Empty;
        if (_hint.Length > 0)
        {
            _support = Dom.Span("md-otp__support", _hint);
            Root.Add(_support);
        }
    }

    /// <summary>The code as typed, so far. Gaps stay empty.</summary>
    public string Value
    {
        get
        {
            var text = string.Empty;
            foreach (var cell in _cells) text += cell.Value;
            return text;
        }
        set => Fill(value);
    }

    public bool IsComplete => Value.Length == _length;

    public OtpField Name(string name)
    {
        for (var i = 0; i < _cells.Length; i++) _cells[i].SetAttr("name", name + "-" + (i + 1));
        return this;
    }

    /// <summary>Shows a message on the support line. Null puts the hint back.</summary>
    public OtpField Error(string? message)
    {
        Root.ToggleClass("md-otp--error", message is not null);
        Root.Aria("invalid", message is null ? "false" : "true");
        foreach (var cell in _cells) cell.Aria("invalid", message is null ? "false" : "true");

        if (message is null)
        {
            ErrorSupport.Clear(_support, Root);
            foreach (var cell in _cells) ErrorSupport.Bind(cell, null);

            // Go back to the hint. Drop the line if the field never had one.
            if (_support is null) return this;
            if (_hint.Length == 0)
            {
                _support.Remove();
                _support = null;
                return this;
            }

            _support.ToggleClass("md-otp__support--error", false);
            _support.SetText(_hint);
            return this;
        }

        if (_support is null)
        {
            _support = Dom.Span("md-otp__support md-otp__support--error");
            Root.Add(_support);
        }
        else
        {
            _support.ToggleClass("md-otp__support--error", true);
        }

        _support.SetText(message);
        var errorId = ErrorSupport.Prepare(_support, message);
        ErrorSupport.Bind(Root, errorId);
        foreach (var cell in _cells) ErrorSupport.Bind(cell, errorId);
        return this;
    }

    public OtpField Size(ControlSize size)
    {
        ControlSizeCss.Apply(Root, size);
        return this;
    }

    public OtpField Focus()
    {
        _cells[0].Focus();
        return this;
    }

    public OtpField Clear()
    {
        Fill(string.Empty);
        _cells[0].Focus();
        return this;
    }

    private void Type(int index, string value)
    {
        var digits = OnlyDigits(value);
        if (digits.Length == 0)
        {
            SetCell(index, null);
            Changed();
            return;
        }

        // A paste lands in one box, so the extra digits spread to the right.
        for (var i = 0; i < digits.Length && index + i < _length; i++)
        {
            SetCell(index + i, digits[i]);
        }

        var next = index + digits.Length;
        _cells[next < _length ? next : _length - 1].Focus();
        Changed();
    }

    private void Press(int index, string key)
    {
        switch (key)
        {
            case "Backspace":
                // A filled box clears itself; an empty one steps back.
                if (_cells[index].Value.Length > 0 || index == 0) return;
                SetCell(index - 1, null);
                _cells[index - 1].Focus();
                Changed();
                break;
            case "ArrowLeft":
                if (index > 0) _cells[index - 1].Focus();
                break;
            case "ArrowRight":
                if (index < _length - 1) _cells[index + 1].Focus();
                break;
        }
    }

    private void Fill(string value)
    {
        var digits = OnlyDigits(value);
        for (var i = 0; i < _length; i++)
        {
            SetCell(i, i < digits.Length ? digits[i] : null);
        }

        var next = digits.Length < _length ? digits.Length : _length - 1;
        _cells[next].Focus();
        Changed();
    }

    private void SetCell(int index, char? digit)
    {
        var filled = digit.HasValue;
        _cells[index].Value = filled ? digit!.Value.ToString() : string.Empty;
        _cells[index].ToggleClass("md-otp__cell--filled", filled);
    }

    private void Changed()
    {
        var code = Value;
        _changed?.Invoke(code);
        if (code.Length == _length) _complete?.Invoke(code);
    }

    private static string OnlyDigits(string text)
    {
        var digits = string.Empty;
        foreach (var character in text)
        {
            if (character >= '0' && character <= '9') digits += character;
        }
        return digits;
    }
}

/// <summary>A form whose submit is routed to C# instead of navigating.</summary>
public sealed class MaterialForm
{
    private readonly ErrorProvider _errors = new();

    private bool _attached;

    public DomNode Root { get; }

    public MaterialForm(string? id = null)
    {
        Root = Dom.Create("form", "md-form");
        ControlSizeCss.ApplyDefault(Root);
        if (id is not null) Root.Id(id);
    }

    /// <summary>The list of the custom error messages of this form.</summary>
    public ErrorProvider Errors => _errors;

    /// <summary>True while the form shows at least one custom error.</summary>
    public bool HasErrors => _errors.HasErrors;

    /// <summary>
    /// Shows a message under the control you name, such as an answer from your
    /// server. A null or empty message clears it. The list of messages sits at
    /// the end of the form, and takes no space while it is empty.
    /// </summary>
    public MaterialForm SetError(DomNode control, string? message)
    {
        _errors.SetError(control, message);

        if (!_attached && _errors.HasErrors)
        {
            Root.Add(_errors.Root);
            _attached = true;
        }

        return this;
    }

    /// <summary>Removes every custom error from the form.</summary>
    public MaterialForm ClearErrors()
    {
        _errors.Clear();
        return this;
    }

    public MaterialForm Add(DomNode node)
    {
        Root.Add(node);
        return this;
    }

    public MaterialForm OnSubmit(Action handler)
    {
        Root.OnSubmit(handler);
        return this;
    }

    /// <summary>Stops the browser's own validation bubbles so C# can report errors.</summary>
    public MaterialForm NoValidate()
    {
        Root.SetAttr("novalidate", "");
        return this;
    }

    public bool Validate() => Dom.Validate(Root.Handle);

    public void Reset() => Dom.Reset(Root.Handle);
}
