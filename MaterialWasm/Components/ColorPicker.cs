using System;
using System.Collections.Generic;

namespace MaterialWasm;

/// <summary>
/// A row of colour swatches with one chosen, and an optional hex field. The
/// class names are the ones of the `.razor` control, so one stylesheet covers
/// both paths.
/// </summary>
public sealed class ColorPicker
{
    private static readonly string[] Defaults =
    {
        "#6750a4", "#0b57d0", "#146c2e", "#b26a00", "#b3261e", "#006a67",
    };

    private readonly List<DomNode> _swatches = new();
    private readonly List<string> _swatchColors = new();
    private readonly DomNode _swatchRow;
    private readonly DomNode _field;
    private readonly DomNode _input;
    private readonly DomNode _hint;
    private DomNode? _error;

    private string[] _colors = Defaults;
    private Action<string>? _changed;
    private bool _disabled;
    private bool _invalid;

    // The text the field holds now, kept from the keystrokes, so Enter and a
    // move away report what the user typed and not what the page passed.
    private string _text = string.Empty;

    // The colour the control reported last, so one colour is reported once.
    private string _last = string.Empty;

    public DomNode Root { get; }

    /// <summary>The colour the control shows, as "#rrggbb".</summary>
    public string Value { get; private set; }

    /// <summary>The hex field, for a page that wants the value at once.</summary>
    public DomNode Input => _input;

    public ColorPicker(string label, string value, Action<string>? onChange = null)
    {
        _changed = onChange;
        Value = Normalize(value);
        _last = Value;
        _text = value ?? string.Empty;

        Root = Dom.Div("md-color-picker");
        ControlSizeCss.ApplyDefault(Root);

        if (!string.IsNullOrEmpty(label))
        {
            Root.Add(Dom.Span("md-color-picker__label", label));
        }

        _swatchRow = Dom.Div("md-color-picker__swatches");
        _swatchRow.Role("listbox").Aria("label", string.IsNullOrEmpty(label) ? "Colours" : label);
        Root.Add(_swatchRow);
        BuildSwatches();

        _field = Dom.Create("label", "md-color-picker__field");
        _input = Dom.Create("input", "md-color-picker__input");
        _input.SetAttr("type", "text").SetAttr("placeholder", "#rrggbb").Aria("label", "Hex colour");
        _input.Value = _text;

        // The keystrokes need no report, and Enter and a move away do, as the
        // field of a form works.
        _input.OnValue("input", text => _text = text);
        _input.OnKeyDown("Enter", () => Report(_input.Value));
        _input.On("blur", () => Report(_input.Value));
        _field.Add(_input);
        Root.Add(_field);

        // The hint waits in the page, so a broken text shows it at once and a
        // good text takes it away again.
        _hint = Dom.Span("md-color-picker__hint", "Use #rrggbb or #rgb");
        _hint.SetAttr("hidden", string.Empty);
        Root.Add(_hint);

        ApplyPicked();
    }

    /// <summary>Runs with the colour the user picked or typed.</summary>
    public ColorPicker OnChange(Action<string> handler)
    {
        _changed = handler;
        return this;
    }

    /// <summary>The swatches to offer. Null or empty keeps the colours of the theme.</summary>
    public ColorPicker Colors(params string[] colors)
    {
        if (colors is null || colors.Length == 0) return this;

        // Each old swatch leaves the row on its own, so the row holds the new
        // colours and nothing else.
        foreach (var swatch in _swatches)
        {
            swatch.Dispose();
            swatch.Remove();
        }

        _swatches.Clear();
        _swatchColors.Clear();

        _colors = colors;
        BuildSwatches();
        ApplyPicked();
        return this;
    }

    /// <summary>True shows the hex field beside the swatches.</summary>
    public ColorPicker ShowInput(bool show)
    {
        _field.SetAttr("hidden", show ? null : string.Empty);
        return this;
    }

    /// <summary>True keeps the user from a swatch and from the field.</summary>
    public ColorPicker Disabled(bool disabled)
    {
        _disabled = disabled;

        foreach (var swatch in _swatches) swatch.SetDisabled(disabled);
        _input.SetDisabled(disabled);
        return this;
    }

    /// <summary>Sets the colour, and marks the swatch that shows it.</summary>
    public ColorPicker SetValue(string value)
    {
        Value = Normalize(value);
        _last = Value;
        _text = Value;
        _input.Value = Value;
        ShowHint(false);
        ApplyPicked();
        return this;
    }

    /// <summary>The error text under the control. A value adds the error style.</summary>
    public ColorPicker Error(string? message)
    {
        Root.ToggleClass("md-field--error", message is not null);
        _input.Aria("invalid", message is null ? "false" : "true");
        if (message is null)
        {
            ErrorSupport.Clear(_error, Root, _input);
            if (_error is not null)
            {
                _error.Remove();
                _error = null;
            }
            ShowHint(_invalid);
            return this;
        }

        if (_error is null)
        {
            _error = Dom.Span("md-color-picker__hint md-color-picker__hint--error");
            Root.Add(_error);
        }

        _error.SetText(message);
        ErrorSupport.Attach(message, _error, Root, _input);
        ShowHint(_invalid);
        return this;
    }

    public ColorPicker Size(ControlSize size)
    {
        ControlSizeCss.Apply(Root, size);
        return this;
    }

    public ColorPicker Small() => Size(ControlSize.Small);

    public ColorPicker Large() => Size(ControlSize.Large);

    /// <summary>Makes one swatch for a colour, and its click.</summary>
    private void BuildSwatches()
    {
        foreach (var color in _colors)
        {
            var swatch = Dom.Create("button", "md-color-picker__swatch");
            swatch.SetAttr("type", "button").SetAttr("title", color).Aria("label", color);
            swatch.Role("option").Aria("selected", "false");
            swatch.Style("background", color);
            swatch.On("click", () => Pick(color));
            _swatchRow.Add(swatch);
            _swatches.Add(swatch);
            _swatchColors.Add(color);
        }
    }

    /// <summary>A click on a swatch reports it at once, as the page gave the colour.</summary>
    private void Pick(string color)
    {
        if (_disabled) return;

        // A second click on the colour in use reports nothing, so one colour is
        // reported once, as the .razor control does.
        var value = Normalize(color);
        ShowHint(false);
        if (value == _last) return;

        Apply(value);
    }

    /// <summary>Reports a colour the user typed, and only one of the two hex forms.</summary>
    private void Report(string? text)
    {
        var value = Normalize(text);
        if (!IsHex(value))
        {
            ShowHint((text ?? string.Empty).Trim().Length > 0);
            return;
        }

        ShowHint(false);
        if (value == _last) return;

        Apply(value);
    }

    private void Apply(string value)
    {
        Value = value;
        _text = value;
        _last = value;
        _input.Value = value;
        ApplyPicked();
        _changed?.Invoke(value);
    }

    /// <summary>Marks the swatch of the colour in use, in either hex form.</summary>
    private void ApplyPicked()
    {
        for (var i = 0; i < _swatches.Count; i++)
        {
            var on = string.Equals(Normalize(_swatchColors[i]), Value, StringComparison.OrdinalIgnoreCase);
            _swatches[i].ToggleClass("md-color-picker__swatch--selected", on).Aria("selected", on ? "true" : "false");
        }
    }

    private void ShowHint(bool show)
    {
        _invalid = show;
        _hint.SetAttr("hidden", show && _error is null ? null : string.Empty);
    }

    /// <summary>True for "#rgb" and for "#rrggbb", in either case.</summary>
    private static bool IsHex(string text)
    {
        if (text.Length != 4 && text.Length != 7) return false;
        if (text[0] != '#') return false;

        for (var i = 1; i < text.Length; i++)
        {
            var c = text[i];
            var digit = (c >= '0' && c <= '9') || (c >= 'a' && c <= 'f') || (c >= 'A' && c <= 'F');
            if (!digit) return false;
        }

        return true;
    }

    /// <summary>
    /// The long, lower-case form of a colour, so "#FFF" and "#ffffff" are one
    /// colour. A text that is not a colour comes back without the spaces round it.
    /// </summary>
    private static string Normalize(string? text)
    {
        var value = (text ?? string.Empty).Trim();
        if (!IsHex(value)) return value;

        if (value.Length == 7) return value.ToLowerInvariant();

        var shortForm = value.Substring(1);
        return ("#" + shortForm[0] + shortForm[0] + shortForm[1] + shortForm[1] + shortForm[2] + shortForm[2])
            .ToLowerInvariant();
    }
}
