using System;
using System.Collections.Generic;
using System.Runtime.InteropServices.JavaScript;

namespace MaterialWasm;

public enum FieldVariant
{
    Outlined,
    Filled,
}

/// <summary>A single-line text field with a floating Material label.</summary>
public sealed class TextField
{
    private readonly DomNode _body;
    private DomNode? _support;

    public DomNode Root { get; }

    public DomNode Input { get; }

    public TextField(string label, string type = "text", FieldVariant variant = FieldVariant.Outlined, string? supporting = null, string? leadingIcon = null)
    {
        Root = Dom.Create("label", "md-field " + VariantClass(variant));
        _body = Dom.Div("md-field__body");
        if (leadingIcon is not null)
        {
            Root.Class("md-field--leading");
            _body.Add(Icons.Create(leadingIcon, "md-icon md-field__leading"));
        }

        Input = Dom.Create("input", "md-field__input");
        Input.SetAttr("type", type).SetAttr("placeholder", " ");
        _body.Add(Input);
        _body.Add(Dom.Span("md-field__label", label));
        Root.Add(_body);

        if (type is "date" or "time" or "month" or "datetime-local") Root.Class("md-field--fixed-label");

        if (!string.IsNullOrEmpty(supporting))
        {
            _support = Dom.Span("md-field__support", supporting);
            Root.Add(_support);
        }
    }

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

    public TextField Error(string? message)
    {
        Root.ToggleClass("md-field--error", message is not null);
        Input.Aria("invalid", message is null ? "false" : "true");
        if (message is null) return this;

        if (_support is null)
        {
            _support = Dom.Span("md-field__support");
            Root.Add(_support);
        }

        _support.SetText(message);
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

    public TextArea Error(string? message)
    {
        Root.ToggleClass("md-field--error", message is not null);
        Input.Aria("invalid", message is null ? "false" : "true");
        if (message is null) return this;
        if (_support is null)
        {
            _support = Dom.Span("md-field__support");
            Root.Add(_support);
        }
        _support.SetText(message);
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
    private readonly TextField _field;
    private readonly DomNode _panel;
    private readonly DomNode _empty;
    private readonly DomNode[] _items;
    private readonly string[] _options;
    private readonly List<int> _visible = new();
    private readonly JSSubscription _outside;
    private readonly Action<string>? _changed;
    private int _active = -1;

    public DomNode Root { get; }

    public Autocomplete(string label, string[] options, Action<string>? onChange = null, string? leadingIcon = "search")
    {
        _options = options;
        _changed = onChange;

        Root = Dom.Div("md-combo");
        _field = new TextField(label, leadingIcon: leadingIcon).Autocomplete("off");
        Root.Add(_field.Root);

        _panel = Dom.Div("md-combo__panel");
        _panel.SetAttr("role", "listbox");
        Root.Add(_panel);

        _items = new DomNode[options.Length];
        for (var i = 0; i < options.Length; i++)
        {
            var index = i;
            var item = Dom.Create("button", "md-combo__item");
            item.SetAttr("type", "button").SetAttr("role", "option");
            item.Add(Icons.Create("search", "md-icon md-combo__item-icon"));
            item.Add(Dom.Span("md-combo__item-label", options[i]));
            item.On("click", () => Choose(index));
            _items[i] = item;
            _panel.Add(item);
        }

        _empty = Dom.Span("md-combo__empty", "No matches");
        _panel.Add(_empty);

        _field.OnInput(text =>
        {
            Filter(text);
            Open(true);
        });
        _field.Input.On("focus", () => Open(true));
        _field.Input.OnKey(HandleKey);
        _outside = Dom.BindOutside(Root.Handle, _field.Root.Handle);
    }

    public string Value
    {
        get => _field.Value;
        set => _field.SetValue(value);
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

    public Autocomplete Error(string? message)
    {
        _field.Error(message);
        return this;
    }

    public Autocomplete Size(ControlSize size)
    {
        ControlSizeCss.Apply(Root, size);
        return this;
    }

    private void HandleKey(string key)
    {
        switch (key)
        {
            case "ArrowDown":
                Move(1);
                break;
            case "ArrowUp":
                Move(-1);
                break;
            case "Enter":
                if (_active >= 0 && _active < _visible.Count)
                {
                    Choose(_visible[_active]);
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
        if (_visible.Count == 0) return;

        _active = _active < 0
            ? (step > 0 ? 0 : _visible.Count - 1)
            : (_active + step + _visible.Count) % _visible.Count;

        for (var i = 0; i < _visible.Count; i++)
        {
            _items[_visible[i]].ToggleClass("md-combo__item--active", i == _active);
        }
    }

    private void Filter(string text)
    {
        _visible.Clear();
        _active = -1;

        for (var i = 0; i < _options.Length; i++)
        {
            var match = text.Length == 0 || _options[i].Contains(text, StringComparison.OrdinalIgnoreCase);
            _items[i].ToggleClass("md-combo__item--hidden", !match);
            _items[i].ToggleClass("md-combo__item--active", false);
            if (match) _visible.Add(i);
        }

        _empty.ToggleClass("md-combo__empty--hidden", _visible.Count > 0);
    }

    private void Choose(int index)
    {
        _field.SetValue(_options[index]);
        Open(false);
        _changed?.Invoke(_options[index]);
    }

    private void Open(bool open)
    {
        Root.ToggleClass("md-combo--open", open);
        if (open) Filter(_field.Value);
        else
        {
            _active = -1;
            for (var i = 0; i < _items.Length; i++) _items[i].ToggleClass("md-combo__item--active", false);
        }
    }
}

/// <summary>A native select presented as a filled Material field.</summary>
public sealed class SelectField
{
    private DomNode? _support;

    public DomNode Root { get; }

    public DomNode Select { get; }

    public SelectField(string label, string[] options, string? selected = null, Action<string>? onChange = null, FieldVariant variant = FieldVariant.Outlined)
    {
        Root = Dom.Create("label", "md-field md-field--select " + (variant == FieldVariant.Filled ? "md-field--filled" : "md-field--outlined"));
        Root.Add(Dom.Span("md-field__label", label));
        var body = Dom.Div("md-field__body");
        Select = Dom.Create("select", "md-field__input");
        if (selected is null)
        {
            // An empty, hidden first option keeps the label inside the field
            // until the user picks a value, like an input placeholder.
            var placeholder = Dom.Create("option");
            placeholder.SetAttr("value", string.Empty).SetAttr("hidden", string.Empty);
            Select.Add(placeholder);
        }
        foreach (var option in options)
        {
            var item = Dom.Create("option");
            item.SetAttr("value", option).SetText(option);
            Select.Add(item);
        }
        body.Add(Select);
        body.Add(Icons.Create("expand_more", "md-icon md-select__chevron"));
        Root.Add(body);

        if (selected is not null)
        {
            Select.Value = selected;
            Root.Class("md-field--filled-label");
        }

        Select.OnValue("change", value =>
        {
            Root.ToggleClass("md-field--filled-label", !string.IsNullOrEmpty(value));
            onChange?.Invoke(value);
        });
    }

    public string Value
    {
        get => Select.Value;
        set
        {
            Select.Value = value;
            Root.ToggleClass("md-field--filled-label", !string.IsNullOrEmpty(value));
        }
    }

    public SelectField Name(string name)
    {
        Select.SetAttr("name", name);
        return this;
    }

    public SelectField Required()
    {
        Select.SetAttr("required", "").Aria("required", "true");
        Root.Class("md-field--required");
        return this;
    }

    public SelectField Error(string? message)
    {
        Root.ToggleClass("md-field--error", message is not null);
        Select.Aria("invalid", message is null ? "false" : "true");
        if (message is null) return this;

        if (_support is null)
        {
            _support = Dom.Span("md-field__support");
            Root.Add(_support);
        }

        _support.SetText(message);
        return this;
    }

    public SelectField OnChange(Action<string> handler)
    {
        Select.OnValue("change", handler);
        return this;
    }

    public SelectField Size(ControlSize size)
    {
        ControlSizeCss.Apply(Root, size);
        return this;
    }
}

/// <summary>A rounded search field with an inline clear action.</summary>
public sealed class SearchBar
{
    public DomNode Root { get; }

    public DomNode Input { get; }

    public SearchBar(string placeholder = "Search", Action<string>? onInput = null, Action? onSubmit = null)
    {
        Root = Dom.Div("md-search");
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
    private readonly DomNode _name;

    public DomNode Root { get; }

    public DomNode Input { get; }

    public FileField(string label, string accept = "*/*", bool multiple = false, Action<string[]>? onChange = null)
    {
        Root = Dom.Create("label", "md-upload");
        Input = Dom.Create("input", "md-upload__input");
        Input.SetAttr("type", "file").SetAttr("accept", accept);
        if (multiple) Input.SetAttr("multiple", "");

        Root.Add(Icons.Create("cloud_upload", "md-icon md-upload__icon"));
        var text = Dom.Div("md-upload__text");
        text.Add(Dom.Span("md-upload__label", label));
        _name = Dom.Span("md-upload__name", "No file selected");
        text.Add(_name);
        Root.Add(text);
        Root.Add(Input);

        Input.On("change", () =>
        {
            var names = Dom.FileNames(Input.Handle);
            _name.SetText(names.Length == 0 ? "No file selected" : string.Join(", ", names));
            onChange?.Invoke(names);
        });
    }

    public FileField Size(ControlSize size)
    {
        ControlSizeCss.Apply(Root, size);
        return this;
    }

    public FileField Required()
    {
        Input.SetAttr("required", "");
        return this;
    }

    public FileField Name(string name)
    {
        Input.SetAttr("name", name);
        return this;
    }
}

/// <summary>A form whose submit is routed to C# instead of navigating.</summary>
public sealed class MaterialForm
{
    public DomNode Root { get; }

    public MaterialForm(string? id = null)
    {
        Root = Dom.Create("form", "md-form");
        if (id is not null) Root.Id(id);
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
