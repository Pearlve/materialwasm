using System;
using System.Collections.Generic;

namespace MaterialWasm;

/// <summary>Small number helpers, so the module keeps the runtime formatter out.</summary>
internal static class Numbers
{
    public static string Digits(long value)
    {
        if (value == 0) return "0";

        Span<char> buffer = stackalloc char[20];
        var index = buffer.Length;
        while (value > 0 && index > 0)
        {
            buffer[--index] = (char)('0' + (int)(value % 10));
            value /= 10;
        }
        return new string(buffer[index..]);
    }
}

/// <summary>A number with a minus button, a field and a plus button.</summary>
public sealed class NumberField
{
    private readonly TextField _field;
    private readonly IconButton _minus;
    private readonly IconButton _plus;
    private readonly double _min;
    private readonly double _max;
    private readonly double _step;
    private readonly Action<double>? _changed;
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
        _minus.Root.On("click", () => Set(_value - _step));

        _field = new TextField(label, "number", FieldVariant.Outlined, supporting)
            .Attribute("min", Format(min))
            .Attribute("max", Format(max))
            .Attribute("step", Format(step));
        _field.SetValue(Format(_value));
        _field.OnInput(text =>
        {
            if (TryNumber(text, out var parsed)) _value = Clamp(parsed);
        });

        _plus = new IconButton("add", "Increase");
        _plus.Root.On("click", () => Set(_value + _step));

        Root.Add(_minus.Root, _field.Root, _plus.Root);
    }

    public double Value
    {
        get => _value;
        set => Set(value);
    }

    public NumberField Set(double value)
    {
        _value = Clamp(value);
        _field.SetValue(Format(_value));
        _changed?.Invoke(_value);
        return this;
    }

    public NumberField Size(ControlSize size)
    {
        _minus.Size(size);
        _plus.Size(size);
        _field.Size(size);
        return this;
    }

    private double Clamp(double value) => value < _min ? _min : (value > _max ? _max : value);

    // A small reader and writer for numbers. double.TryParse and ToString pull in
    // the full number code of the runtime, which is tens of KB in a wasm module.
    private static bool TryNumber(string text, out double value)
    {
        value = 0;
        var negative = false;
        var index = 0;

        if (text.Length > 0 && (text[0] == '-' || text[0] == '+'))
        {
            negative = text[0] == '-';
            index = 1;
        }

        var digits = 0;
        var scale = 1.0;
        var dot = false;

        for (; index < text.Length; index++)
        {
            var c = text[index];
            if (c == '.' && !dot)
            {
                dot = true;
                continue;
            }
            if (c < '0' || c > '9') return false;

            digits++;
            if (dot)
            {
                scale *= 10;
                value += (c - '0') / scale;
            }
            else
            {
                value = value * 10 + (c - '0');
            }
        }

        if (digits == 0) return false;
        if (negative) value = -value;
        return true;
    }

    private static string Format(double value)
    {
        var scaled = (long)Math.Round(value * 1000);
        var negative = scaled < 0;
        if (negative) scaled = -scaled;

        var text = Numbers.Digits(scaled / 1000);
        var part = scaled % 1000;
        if (part > 0)
        {
            var fraction = Numbers.Digits(part);
            while (fraction.Length < 3) fraction = "0" + fraction;
            while (fraction.Length > 0 && fraction[fraction.Length - 1] == '0')
            {
                fraction = fraction.Substring(0, fraction.Length - 1);
            }
            text = text + "." + fraction;
        }

        return negative ? "-" + text : text;
    }
}

/// <summary>A text field that turns what you type into a chip when you press Enter.</summary>
public sealed class TagInput
{
    private readonly TextField _field;
    private readonly DomNode _list;
    private readonly List<string> _values = new();
    private readonly List<DomNode> _nodes = new();
    private readonly Action<string[]>? _changed;
    private readonly int _max;

    public DomNode Root { get; }

    public TagInput(string label, int max = 8, Action<string[]>? onChange = null, string[]? initial = null)
    {
        _max = max;
        _changed = onChange;

        Root = Dom.Div("md-tags");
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
        _nodes.Add(chip.Root);
        _changed?.Invoke(Values);
        return this;
    }

    public TagInput Remove(string tag)
    {
        var index = _values.IndexOf(tag);
        if (index < 0) return this;

        _values.RemoveAt(index);
        _nodes[index].Remove();
        _nodes.RemoveAt(index);
        _changed?.Invoke(Values);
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
