using System;
using System.Collections.Generic;

namespace MaterialWasm;

/// <summary>
/// A field with a fixed pattern. In the pattern a <c>#</c> is a digit and any
/// other character is a literal. The text is put into shape when the field
/// loses focus or Enter is pressed.
/// </summary>
public sealed class MaskedField
{
    private readonly TextField _field;
    private readonly string _pattern;
    private readonly Action<string>? _changed;

    public DomNode Root => _field.Root;

    public DomNode Input => _field.Input;

    public MaskedField(string label, string pattern, Action<string>? onChange = null, string? supporting = null)
    {
        _pattern = pattern;
        _changed = onChange;

        _field = new TextField(label, TextFieldType.Tel, FieldVariant.Outlined, supporting ?? pattern)
            .MaxLength(pattern.Length)
            .Attribute("inputmode", "numeric")
            .Attribute("autocomplete", "off");

        _field.Input.OnValue("change", Commit);
    }

    /// <summary>The text with the pattern applied.</summary>
    public string Value => _field.Value;

    /// <summary>Only the digits of the value.</summary>
    public string Digits => OnlyDigits(_field.Value);

    public MaskedField SetValue(string value)
    {
        _field.SetValue(Format(value));
        return this;
    }

    /// <summary>The error text under the field. A value adds the error style.</summary>
    public MaskedField Error(string? message)
    {
        _field.Error(message);
        return this;
    }

    private void Commit(string text)
    {
        var formatted = Format(text);
        _field.SetValue(formatted);
        _changed?.Invoke(formatted);
    }

    private string Format(string text)
    {
        var source = text ?? string.Empty;
        var result = string.Empty;
        var index = 0;

        foreach (var symbol in _pattern)
        {
            if (symbol != '#')
            {
                result += symbol;
                continue;
            }

            while (index < source.Length && !OnlyDigit(source[index])) index++;
            if (index >= source.Length) break;

            result += source[index];
            index++;
        }

        return result;
    }

    private static bool OnlyDigit(char c) => c >= '0' && c <= '9';

    private static string OnlyDigits(string text)
    {
        var digits = string.Empty;
        foreach (var c in text ?? string.Empty)
        {
            if (OnlyDigit(c)) digits += c;
        }
        return digits;
    }
}

/// <summary>Two sliders for a low and a high value. The low one cannot pass the high one.</summary>
public sealed class RangeSlider
{
    private readonly Slider _low;
    private readonly Slider _high;
    private readonly Action<int, int>? _changed;
    private DomNode? _support;
    private Action<int, int>? _committed;
    private bool _commitBound;
    private int _lowValue;
    private int _highValue;

    public DomNode Root { get; }

    public int Low => _lowValue;

    public int High => _highValue;

    public RangeSlider(
        string label,
        int min,
        int max,
        int low,
        int high,
        Action<int, int>? onChange = null,
        string suffix = "")
    {
        _changed = onChange;

        _lowValue = Clamp(low, min, max);
        _highValue = Clamp(high, min, max);
        if (_lowValue > _highValue)
        {
            var swap = _lowValue;
            _lowValue = _highValue;
            _highValue = swap;
        }

        Root = Dom.Div("md-range");
        ControlSizeCss.ApplyDefault(Root);

        _low = new Slider(label + " low", min, max, _lowValue, value =>
        {
            _lowValue = value;
            if (value > _highValue)
            {
                _lowValue = _highValue;
                _low?.SetValue(_highValue);
            }
            _changed?.Invoke(_lowValue, _highValue);
        }, suffix);

        _high = new Slider(label + " high", min, max, _highValue, value =>
        {
            _highValue = value;
            if (value < _lowValue)
            {
                _highValue = _lowValue;
                _high?.SetValue(_lowValue);
            }
            _changed?.Invoke(_lowValue, _highValue);
        }, suffix);

        Root.Add(_low.Root, _high.Root);
    }

    /// <summary>The error text under the sliders. A value adds the error style.</summary>
    public RangeSlider Error(string? message)
    {
        Root.ToggleClass("md-range--error", message is not null);
        Root.Aria("invalid", message is null ? "false" : "true");
        _low.Input.Aria("invalid", message is null ? "false" : "true");
        _high.Input.Aria("invalid", message is null ? "false" : "true");
        if (message is null)
        {
            ErrorSupport.Clear(_support, Root, _low.Input, _high.Input);
            if (_support is null) return this;
            _support.Remove();
            _support = null;
            return this;
        }

        if (_support is null)
        {
            _support = Dom.Span("md-range__support md-range__support--error");
            Root.Add(_support);
        }

        _support.SetText(message);
        ErrorSupport.Attach(message, _support, Root, _low.Input, _high.Input);
        return this;
    }

    /// <summary>
    /// Runs once when the user lets go of a handle, with the two values. The
    /// constructor handler runs on every move, so use this one to save.
    /// </summary>
    public RangeSlider OnChange(Action<int, int> handler)
    {
        _committed = handler;
        if (_commitBound) return this;
        _commitBound = true;
        _low.OnChange(_ => _committed?.Invoke(_lowValue, _highValue));
        _high.OnChange(_ => _committed?.Invoke(_lowValue, _highValue));
        return this;
    }

    private static int Clamp(int value, int min, int max) => value < min ? min : (value > max ? max : value);
}

/// <summary>A row of colour buttons with one chosen.</summary>
public sealed class ColorField
{
    private static readonly string[] Defaults =
    {
        "#6750a4", "#0b57d0", "#146c2e", "#b26a00", "#b3261e", "#006a67",
    };

    private readonly List<DomNode> _swatches = new();
    private readonly Action<string>? _changed;
    private DomNode? _support;

    public DomNode Root { get; }

    public string Value { get; private set; }

    public ColorField(string label, string selected, Action<string>? onChange = null, string[]? colors = null)
    {
        Value = selected;
        _changed = onChange;

        Root = Dom.Div("md-color-field");
        ControlSizeCss.ApplyDefault(Root);
        Root.Add(Dom.Span("md-color-field__label", label));

        var row = Dom.Div("md-colors");
        foreach (var color in colors ?? Defaults)
        {
            var swatch = Dom.Create("button", "md-color");
            swatch.SetAttr("type", "button");
            swatch.Aria("label", color);
            swatch.Style("background", color);
            if (color == selected) swatch.Class("md-color--active");
            swatch.On("click", () => Pick(color, swatch));
            row.Add(swatch);
            _swatches.Add(swatch);
        }

        Root.Add(row);
    }

    /// <summary>The error text under the palette. A value adds the error style.</summary>
    public ColorField Error(string? message)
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

    private void Pick(string color, DomNode swatch)
    {
        foreach (var item in _swatches) item.RemoveClass("md-color--active");
        swatch.Class("md-color--active");
        Value = color;
        _changed?.Invoke(color);
    }
}

/// <summary>A button that shows a spinner while its work runs and blocks a second click.</summary>
public sealed class ProgressButton
{
    private readonly DomNode _spinner;

    public DomNode Root { get; }

    public bool IsBusy { get; private set; }

    public ProgressButton(string label, Action work, ButtonVariant variant = ButtonVariant.Filled)
    {
        Root = Dom.Create("button", "md-button md-button--filled md-progress-button");
        ControlSizeCss.ApplyDefault(Root);
        Root.SetAttr("type", "button");

        _spinner = Dom.Span("md-progress-button__spinner");
        Root.Add(Dom.Span("md-button__label", label), _spinner);

        Root.On("click", () =>
        {
            if (IsBusy) return;

            Busy(true);
            try
            {
                work();
            }
            finally
            {
                Busy(false);
            }
        });
    }

    public ProgressButton Busy(bool busy)
    {
        IsBusy = busy;
        Root.ToggleClass("md-progress-button--busy", busy);
        Root.SetDisabled(busy);
        return this;
    }
}
