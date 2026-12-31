using System;
using System.Collections.Generic;
using System.Globalization;

namespace MaterialWasm;

/// <summary>A Material checkbox. The input stays in the DOM for native form semantics.</summary>
public sealed class Checkbox
{
    private DomNode? _error;

    public DomNode Root { get; }

    public DomNode Input { get; }

    public Checkbox(string label, bool isChecked = false, Action<bool>? onChange = null)
    {
        Root = Dom.Create("label", "md-check");
        ControlSizeCss.ApplyDefault(Root);
        Input = Dom.Create("input", "md-check__input");
        Input.SetAttr("type", "checkbox");
        Input.Checked = isChecked;
        Root.Add(Input);
        Root.Add(Dom.Span("md-check__box"));
        Root.Add(Dom.Span("md-check__label", label));
        if (onChange is not null) Input.OnChecked("change", onChange);
    }

    public bool IsChecked
    {
        get => Input.Checked;
        set => Input.Checked = value;
    }

    public Checkbox Required()
    {
        Input.SetAttr("required", "").Aria("required", "true");
        Root.Class("md-check--required");
        return this;
    }

    public Checkbox Name(string name)
    {
        Input.SetAttr("name", name);
        return this;
    }

    public Checkbox Error(string? message)
    {
        Root.ToggleClass("md-check--error", message is not null);
        Input.Aria("invalid", message is null ? "false" : "true");
        if (message is null)
        {
            ErrorSupport.Clear(_error, Input);
            if (_error is null) return this;
            _error.Remove();
            _error = null;
            return this;
        }

        if (_error is null)
        {
            _error = Dom.Span("md-check__error");
            Root.Add(_error);
        }

        _error.SetText(message);
        ErrorSupport.Link(Input, _error, message);
        return this;
    }

    public Checkbox Size(ControlSize size)
    {
        ControlSizeCss.Apply(Root, size);
        return this;
    }
}

/// <summary>A group of radio buttons that reports the selected value.</summary>
public sealed class RadioGroup
{
    private DomNode? _support;

    public DomNode Root { get; }

    public RadioGroup(string name, string[] options, string? selected = null, Action<string>? onChange = null)
    {
        Root = Dom.Div("md-radio-group");
        ControlSizeCss.ApplyDefault(Root);
        Root.SetAttr("role", "radiogroup");

        foreach (var option in options)
        {
            var label = Dom.Create("label", "md-radio");
            var input = Dom.Create("input", "md-radio__input");
            input.SetAttr("type", "radio").SetAttr("name", name).SetAttr("value", option);
            input.Checked = option == selected;
            label.Add(input);
            label.Add(Dom.Span("md-radio__box"));
            label.Add(Dom.Span("md-radio__label", option));
            Root.Add(label);

            if (onChange is not null)
            {
                var value = option;
                input.OnChecked("change", on =>
                {
                    if (on) onChange(value);
                });
            }
        }
    }

    /// <summary>The error text under the group. A value adds the error style.</summary>
    public RadioGroup Error(string? message)
    {
        Root.ToggleClass("md-field--error", message is not null);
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
            _support = Dom.Span("md-field__support md-field__support--error");
            Root.Add(_support);
        }

        _support.SetText(message);
        ErrorSupport.Link(Root, _support, message);
        return this;
    }

    /// <summary>Vertical stacks the choices; horizontal puts them in one row.</summary>
    public RadioGroup Direction(StackDirection direction)
    {
        Root.ToggleClass("md-radio-group--row", direction == StackDirection.Horizontal);
        return this;
    }

    public RadioGroup Size(ControlSize size)
    {
        ControlSizeCss.Apply(Root, size);
        return this;
    }
}

/// <summary>A Material switch with a native checkbox underneath.</summary>
public sealed class Switch
{
    private DomNode? _support;

    public DomNode Root { get; }

    public DomNode Input { get; }

    public Switch(string label, bool isChecked = false, Action<bool>? onChange = null)
    {
        Root = Dom.Create("label", "md-switch");
        ControlSizeCss.ApplyDefault(Root);
        Input = Dom.Create("input", "md-switch__input");
        Input.SetAttr("type", "checkbox").SetAttr("role", "switch");
        Input.Checked = isChecked;
        Root.Add(Input);
        Root.Add(Dom.Span("md-switch__track"));
        Root.Add(Dom.Span("md-switch__label", label));
        if (onChange is not null) Input.OnChecked("change", onChange);
    }

    public bool IsChecked
    {
        get => Input.Checked;
        set => Input.Checked = value;
    }

    public Switch Name(string name)
    {
        Input.SetAttr("name", name);
        return this;
    }

    /// <summary>The error text under the switch. A value adds the error style.</summary>
    public Switch Error(string? message)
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

    public Switch Size(ControlSize size)
    {
        ControlSizeCss.Apply(Root, size);
        return this;
    }
}

/// <summary>A labelled range input with a live value readout.</summary>
public sealed class Slider
{
    private readonly DomNode _output;
    private readonly int _min;
    private readonly int _max;
    private readonly string _suffix;
    private Action<int>? _changed;
    private DomNode? _support;
    private bool _commitBound;

    public DomNode Root { get; }

    public DomNode Input { get; }

    public Slider(string label, int min, int max, int value, Action<int>? onInput = null, string suffix = "")
    {
        _min = min;
        _max = max;
        _suffix = suffix;
        Root = Dom.Div("md-slider-field");
        ControlSizeCss.ApplyDefault(Root);
        var head = Dom.Div("md-slider-field__head");
        head.Add(Dom.Span("md-slider-field__label", label));
        _output = Dom.Span("md-slider-field__value", value + suffix);
        head.Add(_output);

        Input = Dom.Create("input", "md-slider");
        Input.SetAttr("type", "range")
            .SetAttr("min", Numbers.Digits(min))
            .SetAttr("max", Numbers.Digits(max))
            .SetAttr("value", Numbers.Digits(value))
            .Style("--md-slider-fill", Percent(value, min, max));

        Root.Add(head);
        Root.Add(Input);

        Input.OnValue("input", text =>
        {
            _output.SetText(text + suffix);
            if (int.TryParse(text, out var parsed))
            {
                Input.Style("--md-slider-fill", Percent(parsed, min, max));
                onInput?.Invoke(parsed);
            }
        });
    }

    public int Value
    {
        get => int.TryParse(Input.Value, out var value) ? value : 0;
        set => SetValue(value);
    }

    /// <summary>
    /// Runs once when the user lets go of the handle, with the value. The input
    /// handler runs on every move, so use this one to save or to ask the server.
    /// </summary>
    public Slider OnChange(Action<int> handler)
    {
        _changed = handler;
        if (_commitBound) return this;
        _commitBound = true;
        Input.OnValue("change", text =>
        {
            if (int.TryParse(text, out var parsed)) _changed?.Invoke(parsed);
        });
        return this;
    }

    /// <summary>Sets the value and updates the readout and the filled track.</summary>
    public void SetValue(int value)
    {
        var clamped = Math.Clamp(value, _min, _max);
        Input.Value = Numbers.Digits(clamped);
        _output.SetText(clamped + _suffix);
        Input.Style("--md-slider-fill", Percent(clamped, _min, _max));
    }

    /// <summary>The error text under the slider. A value adds the error style.</summary>
    public Slider Error(string? message)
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

    public Slider Name(string name)
    {
        Input.SetAttr("name", name);
        return this;
    }

    public Slider Size(ControlSize size)
    {
        ControlSizeCss.Apply(Root, size);
        return this;
    }

    private static string Percent(int value, int min, int max)
    {
        if (max <= min) return "0%";
        var percent = (value - min) * 100.0 / (max - min);
        // The fill is read by CSS, so the decimal point stays a dot and not
        // the comma of a culture.
        return Math.Clamp(percent, 0, 100).ToString("0.#", CultureInfo.InvariantCulture) + "%";
    }
}

/// <summary>A compact Material chip. Filter chips toggle selected state.</summary>
public sealed class Chip
{
    private bool _selected;
    private readonly bool _filter;
    private readonly Action<bool>? _onToggle;
    private readonly DomNode _action;
    private DomNode? _remove;

    public DomNode Root { get; }

    public Chip(string label, string? icon = null, bool selected = false, bool filter = false, bool removable = false, Action<bool>? onToggle = null, Action? onRemove = null)
    {
        _selected = selected;
        _filter = filter;
        _onToggle = onToggle;

        Root = Dom.Create("span", "md-chip");
        ControlSizeCss.ApplyDefault(Root);
        _action = Dom.Create("button", "md-chip__action");
        _action.SetAttr("type", "button");
        if (icon is not null) _action.Add(Icons.Create(icon, "md-icon md-chip__icon"));
        _action.Add(Dom.Span("md-chip__label", label));
        _action.Add(Icons.Create("check", "md-icon md-chip__check"));
        _action.On("click", Toggle);
        Root.Add(_action);

        if (removable)
        {
            _remove = Dom.Create("button", "md-chip__remove");
            _remove.SetAttr("type", "button").SetAttr("aria-label", "Remove " + label);
            _remove.Add(Icons.Create("close"));
            _remove.On("click", () => onRemove?.Invoke());
            Root.Add(_remove);
        }

        Apply();
    }

    public bool IsSelected => _selected;

    /// <summary>The remove button of a removable chip, or null when the chip has none.</summary>
    public DomNode? RemoveButton => _remove;

    /// <summary>
    /// Takes the chip off the page and frees the handlers on its own buttons, so
    /// a list that you add to and clear again keeps nothing.
    /// </summary>
    public Chip Remove()
    {
        _action.Dispose();
        _remove?.Dispose();
        Root.Remove();
        return this;
    }

    public Chip Size(ControlSize size)
    {
        ControlSizeCss.Apply(Root, size);
        return this;
    }

    public Chip SetSelected(bool selected)
    {
        _selected = selected;
        Apply();
        return this;
    }

    private void Toggle()
    {
        if (!_filter) return;
        _selected = !_selected;
        Apply();
        _onToggle?.Invoke(_selected);
    }

    private void Apply()
    {
        Root.ToggleClass("md-chip--selected", _selected);
        if (_filter) Root.Aria("pressed", _selected ? "true" : "false");
    }
}

/// <summary>A wrapping row of chips.</summary>
public sealed class ChipSet
{
    public DomNode Root { get; }

    public ChipSet()
    {
        Root = Dom.Div("md-chip-set");
        ControlSizeCss.ApplyDefault(Root);
    }

    public ChipSet Add(Chip chip)
    {
        Root.Add(chip.Root);
        return this;
    }
}

/// <summary>A connected set of buttons where exactly one is selected.</summary>
/// <summary>A row of stars that records a score from one to five.</summary>
public sealed class Rating
{
    private readonly DomNode[] _stars;
    private readonly int _max;
    private readonly Action<int>? _changed;
    private readonly List<Action<int>> _listeners = new();
    private DomNode? _support;

    private int _value;

    public DomNode Root { get; }

    public Rating(int value = 0, int max = 5, Action<int>? onChange = null)
    {
        _max = Math.Max(1, max);
        _value = Math.Clamp(value, 0, _max);
        _changed = onChange;
        _stars = new DomNode[_max];

        Root = Dom.Div("md-rating");
        ControlSizeCss.ApplyDefault(Root);
        Root.SetAttr("role", "radiogroup").Aria("label", "Rating");

        // The stars are reversed so CSS can fill the hovered star and every star
        // before it without extra JavaScript.
        for (var i = _max; i >= 1; i--)
        {
            var score = i;
            var star = Dom.Create("button", "md-rating__star");
            star.SetAttr("type", "button");
            star.Aria("label", score + (score == 1 ? " star" : " stars"));
            star.Add(Icons.Create("star"));
            star.On("click", () => SetValue(score));
            _stars[i - 1] = star;
            Root.Add(star);
        }

        Update();
    }

    public int Value
    {
        get => _value;
        set => SetValue(value);
    }

    /// <summary>The error text under the stars. A value adds the error style.</summary>
    public Rating Error(string? message)
    {
        Root.ToggleClass("md-field--error", message is not null);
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
            _support = Dom.Span("md-field__support md-field__support--error");
            Root.Add(_support);
        }

        _support.SetText(message);
        ErrorSupport.Link(Root, _support, message);
        return this;
    }

    public Rating Size(ControlSize size)
    {
        ControlSizeCss.Apply(Root, size);
        return this;
    }

    /// <summary>Calls the handler after a click on a star. Dispose to stop.</summary>
    public IDisposable OnChange(Action<int> handler)
    {
        _listeners.Add(handler);
        return new Subscription(() => _listeners.Remove(handler));
    }

    private void SetValue(int value)
    {
        _value = Math.Clamp(value, 0, _max);
        Update();
        _changed?.Invoke(_value);
        foreach (var listener in _listeners.ToArray()) listener(_value);
    }

    private void Update()
    {
        for (var i = 0; i < _max; i++)
        {
            var on = i < _value;
            _stars[i].ToggleClass("md-rating__star--on", on);
            _stars[i].Aria("checked", on ? "true" : "false");
        }
    }
}

public sealed class Segmented
{
    private readonly DomNode[] _items;
    private int _selected;
    private readonly Action<int>? _onSelect;

    public DomNode Root { get; }

    public Segmented(string[] labels, int selected = 0, Action<int>? onSelect = null, string? icon = null)
    {
        _onSelect = onSelect;
        Root = Dom.Div("md-segmented");
        ControlSizeCss.ApplyDefault(Root);
        Root.SetAttr("role", "tablist");
        _items = new DomNode[labels.Length];

        for (var i = 0; i < labels.Length; i++)
        {
            var index = i;
            var item = Dom.Create("button", "md-segmented__item");
            item.SetAttr("type", "button").SetAttr("role", "tab");
            if (icon is not null) item.Add(Icons.Create(icon, "md-icon"));
            item.Add(Dom.Span("md-segmented__label", labels[i]));
            item.On("click", () => Choose(index));
            _items[i] = item;
            Root.Add(item);
        }

        _selected = Math.Clamp(selected, 0, labels.Length - 1);
        Apply();
    }

    public int Selected => _selected;

    public Segmented Size(ControlSize size)
    {
        ControlSizeCss.Apply(Root, size);
        return this;
    }

    /// <summary>Moves the selection without firing the change handler.</summary>
    public void Select(int index)
    {
        if (index < 0 || index >= _items.Length) return;
        _selected = index;
        Apply();
    }

    public void Choose(int index)
    {
        if (index < 0 || index >= _items.Length) return;
        _selected = index;
        Apply();
        _onSelect?.Invoke(index);
    }

    private void Apply()
    {
        for (var i = 0; i < _items.Length; i++)
        {
            var active = i == _selected;
            _items[i].ToggleClass("md-segmented__item--selected", active);
            _items[i].Aria("selected", active ? "true" : "false");
        }
    }
}
