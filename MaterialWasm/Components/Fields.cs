using System;
using System.Collections.Generic;

namespace MaterialWasm;

/// <summary>A number field with its minus and its plus inside the field.</summary>
public sealed class NumberField
{
    private readonly TextField _field;
    private readonly IconButton _minus;
    private readonly IconButton _plus;
    private readonly double _min;
    private readonly double _max;
    private readonly double _step;
    private readonly Action<double>? _changed;
    private readonly List<Action<double>> _listeners = new();
    private double _value;

    public DomNode Root { get; }

    public DomNode Input => _field.Input;

    public NumberField(
        string label,
        double min = 0,
        double max = 100,
        double value = 0,
        double step = 1,
        Action<double>? onChange = null,
        string? supporting = null)
    {
        _min = min;
        _max = max;
        _step = step;
        _changed = onChange;
        _value = Clamp(value);

        Root = Dom.Div("md-number");

        _minus = new IconButton("remove", "Decrease");
        _minus.Root.Class("md-icon-button--small").Class("md-number__step");
        _minus.Root.On("click", () => Step(-_step));

        _field = new TextField(label, TextFieldType.Number, FieldVariant.Outlined, supporting)
            .Attribute("min", Numbers.Format(min))
            .Attribute("max", Numbers.Format(max))
            .Attribute("step", Numbers.Format(step));
        _field.Root.Class("md-field--steps");
        _field.SetValue(Numbers.Format(_value));
        _field.OnInput(text =>
        {
            if (!Numbers.TryNumber(text, out var parsed)) return;
            _value = Clamp(parsed);
            Notify();
        });

        _plus = new IconButton("add", "Increase");
        _plus.Root.Class("md-icon-button--small").Class("md-number__step");
        _plus.Root.On("click", () => Step(_step));

        // The two steps sit over the end of the field, so the row holds one
        // control and not three.
        // The steps stay at their own small size, whatever the global size is.
        ControlSizeCss.Apply(_minus.Root, ControlSize.Normal);
        ControlSizeCss.Apply(_plus.Root, ControlSize.Normal);

        var steps = Dom.Span("md-number__steps");
        steps.Add(_minus.Root, _plus.Root);
        _field.Trailing(steps);

        Root.Add(_field.Root);
    }

    public double Value
    {
        get => _value;
        set => Set(value);
    }

    public NumberField Set(double value)
    {
        _value = Clamp(value);
        _field.SetValue(Numbers.Format(_value));
        _changed?.Invoke(_value);
        return this;
    }

    /// <summary>Runs when the user types a number or presses a step button.</summary>
    public NumberField OnChange(Action<double> handler)
    {
        _listeners.Add(handler);
        return this;
    }

    /// <summary>The error text under the field. A value adds the error style.</summary>
    public NumberField Error(string? message)
    {
        _field.Error(message);
        return this;
    }

    /// <summary>Sets the size of the field. The two steps stay small, so they fit inside it.</summary>
    public NumberField Size(ControlSize size)
    {
        _field.Size(size);
        return this;
    }

    private void Step(double delta)
    {
        Set(_value + delta);
        Notify();
    }

    private void Notify()
    {
        foreach (var handler in _listeners.ToArray()) handler(_value);
    }

    private double Clamp(double value) => value < _min ? _min : (value > _max ? _max : value);

    
}

/// <summary>A text field that turns what you type into a chip when you press Enter.</summary>
public sealed class TagInput
{
    private readonly TextField _field;
    private readonly DomNode _list;
    private readonly List<string> _values = new();
    private readonly List<Chip> _chips = new();
    private readonly Action<string[]>? _changed;
    private readonly int _max;

    public DomNode Root { get; }

    public TagInput(string label, int max = 8, Action<string[]>? onChange = null, string[]? initial = null)
    {
        _max = max;
        _changed = onChange;

        Root = Dom.Div("md-tags");
        ControlSizeCss.ApplyDefault(Root);
        _field = new TextField(label, supporting: "Press Enter to add a tag");
        _list = Dom.Div("md-tags__list md-cluster");
        Root.Add(_field.Root, _list);

        _field.Input.OnEnter(() =>
        {
            Add(_field.Value);
            _field.SetValue(string.Empty);
        });

        if (initial is not null)
        {
            foreach (var tag in initial) Add(tag);
        }
    }

    public string[] Values => _values.ToArray();

    /// <summary>Adds a tag. An empty tag, a tag already there, or a tag above the limit is ignored.</summary>
    public TagInput Add(string tag)
    {
        var text = (tag ?? string.Empty).Trim();
        if (text.Length == 0) return this;
        if (_values.Contains(text)) return this;
        if (_max > 0 && _values.Count >= _max) return this;

        _values.Add(text);
        var chip = new Chip(text, null, false, false, true, null, () => Remove(text));
        _list.Add(chip.Root);
        _chips.Add(chip);
        _changed?.Invoke(Values);
        return this;
    }

    public TagInput Remove(string tag)
    {
        var index = _values.IndexOf(tag);
        if (index < 0) return this;

        _values.RemoveAt(index);
        _chips[index].Remove();
        _chips.RemoveAt(index);
        _changed?.Invoke(Values);
        return this;
    }

    /// <summary>The error text under the field. A value adds the error style.</summary>
    public TagInput Error(string? message)
    {
        _field.Error(message);
        return this;
    }
}

/// <summary>An icon button that copies text and flashes a check mark.</summary>
public sealed class CopyButton
{
    private readonly IconButton _button;
    private readonly DomNode _check;
    private readonly string _text;
    private readonly Action? _copied;
    private bool _flip;

    public DomNode Root => _button.Root;

    public CopyButton(string text, string label = "Copy", Action? onCopied = null)
    {
        _text = text ?? string.Empty;
        _copied = onCopied;

        _button = new IconButton("content_copy", label, Copy);
        _button.Root.Class("md-copy");

        _check = Dom.Span("md-copy__check");
        _check.Add(Icons.Create("check"));
        _button.Root.Add(_check);
    }

    public CopyButton Size(ControlSize size)
    {
        _button.Size(size);
        return this;
    }

    private void Copy()
    {
        if (!Dom.CopyText(_text)) return;

        _flip = !_flip;
        _check.RemoveClass("md-copy__check--a").RemoveClass("md-copy__check--b");
        _check.Class(_flip ? "md-copy__check--a" : "md-copy__check--b");
        _copied?.Invoke();
    }
}

/// <summary>A label and a helper or error line around any node.</summary>
public sealed class Field
{
    private readonly string? _supporting;
    private DomNode? _support;

    public DomNode Root { get; }

    public DomNode Content { get; }

    public Field(string label, DomNode content, string? supporting = null, string? error = null, string className = "")
    {
        Root = Dom.Div(("md-field-wrap " + className).Trim());
        ControlSizeCss.ApplyDefault(Root);
        Content = content;
        _supporting = supporting;
        if (!string.IsNullOrEmpty(label)) Root.Add(Dom.Span("md-field-wrap__label", label));
        Root.Add(content);

        var hasError = !string.IsNullOrEmpty(error);
        if (hasError) Root.Class("md-field-wrap--error");
        var text = hasError ? error : supporting;
        if (!string.IsNullOrEmpty(text))
        {
            _support = Dom.Span("md-field-wrap__support", text);
            Root.Add(_support);
            if (hasError) ErrorSupport.Link(Root, _support, error);
        }
    }

    /// <summary>The error text under the content. A value adds the error style.</summary>
    public Field Error(string? message)
    {
        var hasError = !string.IsNullOrEmpty(message);
        Root.ToggleClass("md-field-wrap--error", hasError);
        var text = hasError ? message : _supporting;

        if (string.IsNullOrEmpty(text))
        {
            ErrorSupport.Clear(_support, Root);
            if (_support is null) return this;
            _support.Remove();
            _support = null;
            return this;
        }

        if (_support is null)
        {
            _support = Dom.Span("md-field-wrap__support");
            Root.Add(_support);
        }

        _support.SetText(text);
        if (hasError) ErrorSupport.Link(Root, _support, message);
        else ErrorSupport.Clear(_support, Root);
        return this;
    }
}
