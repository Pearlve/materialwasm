using System;
using System.Collections.Generic;

namespace MaterialWasm;

/// <summary>The star that marks a label as required, with a word for screen readers.</summary>
public sealed class RequiredMark
{
    public DomNode Root { get; }

    public RequiredMark(bool required = true)
    {
        Root = Dom.Span("md-required");
        ControlSizeCss.ApplyDefault(Root);
        Root.Add(Dom.Create("span", "md-required__star", "*"));
        Root.Add(Dom.Create("span", "md-required__text", " required"));
        Show(required);
    }

    /// <summary>Shows or hides the star, for a form whose rules change at run time.</summary>
    public RequiredMark Show(bool required)
    {
        Root.ToggleClass("md-required--off", !required);
        return this;
    }
}

/// <summary>
/// A label with the required star, for a control that makes no label of its own,
/// such as a segmented control or a group of chips.
/// </summary>
public sealed class RequiredLabel
{
    public DomNode Root { get; }

    public RequiredMark Mark { get; }

    public RequiredLabel(string text, bool required = true)
    {
        Root = Dom.Span("md-required-label", text);
        ControlSizeCss.ApplyDefault(Root);
        Mark = new RequiredMark(required);
        Root.Add(Mark.Root);
    }

    public RequiredLabel Show(bool required)
    {
        Mark.Show(required);
        return this;
    }
}

/// <summary>
/// One error message per control that you name, with an icon. Use it for the
/// controls that keep no error text of their own: <see cref="ValidationProvider"/>
/// covers the fields it knows.
/// </summary>
public sealed class ErrorProvider
{
    private static int _next;

    private readonly string _prefix = "md-error-" + Numbers.Digits(++_next);
    private readonly List<Entry> _entries = new();

    public DomNode Root { get; }

    public ErrorProvider()
    {
        Root = Dom.Create("ul", "md-errors");
        ControlSizeCss.ApplyDefault(Root);
        Root.Role("status").Aria("live", "polite");
    }

    /// <summary>True while at least one message is shown.</summary>
    public bool HasErrors
    {
        get
        {
            foreach (var entry in _entries)
            {
                if (entry.Message is not null) return true;
            }
            return false;
        }
    }

    /// <summary>Shows a message for one control. A null or empty message clears it.</summary>
    public ErrorProvider SetError(DomNode control, string? message)
    {
        var text = string.IsNullOrWhiteSpace(message) ? null : message;
        var entry = Find(control);

        if (entry is null)
        {
            if (text is null) return this;

            var id = _prefix + "-" + Numbers.Digits(_entries.Count + 1);
            var item = Dom.Create("li", "md-errors__item");
            item.Id(id);
            item.Add(Dom.Span("md-errors__icon", "!"));

            var line = Dom.Span("md-errors__text");
            item.Add(line);
            Root.Add(item);

            entry = new Entry { Control = control, Item = item, Text = line, Id = id };
            _entries.Add(entry);
        }

        entry.Message = text;
        entry.Text.SetText(text ?? string.Empty);
        entry.Item.ToggleClass("md-errors__item--on", text is not null);

        control.Aria("invalid", text is null ? "false" : "true");
        if (text is null) control.RemoveAttr("aria-describedby");
        else control.Aria("describedby", entry.Id);

        return this;
    }

    /// <summary>The message for one control, or null when it shows none.</summary>
    public string? Message(DomNode control) => Find(control)?.Message;

    /// <summary>Removes every message.</summary>
    public ErrorProvider Clear()
    {
        foreach (var entry in _entries)
        {
            if (entry.Message is null) continue;
            SetError(entry.Control, null);
        }
        return this;
    }

    private Entry? Find(DomNode control)
    {
        foreach (var entry in _entries)
        {
            if (ReferenceEquals(entry.Control, control)) return entry;
        }
        return null;
    }

    private sealed class Entry
    {
        public DomNode Control { get; init; } = null!;

        public DomNode Item { get; init; } = null!;

        public DomNode Text { get; init; } = null!;

        public string Id { get; init; } = string.Empty;

        public string? Message { get; set; }
    }
}

/// <summary>
/// Holds one rule per field and shows the error text on that field. Call
/// <see cref="Validate"/> on submit. Each field also clears its own error when
/// the user edits it.
/// </summary>
public sealed class ValidationProvider
{
    private const string RequiredMessage = "This field is required.";

    private readonly List<Rule> _rules = new();

    public ValidationProvider(MaterialForm form, bool clearOnInput = true)
    {
        Form = form;
        ClearOnInput = clearOnInput;

        // The provider shows its own messages, so the browser must not stop the
        // submit event with its native bubbles first.
        form.NoValidate();
    }

    public MaterialForm Form { get; }

    public bool ClearOnInput { get; }

    public ValidationProvider Required(TextField field, string message = RequiredMessage) =>
        Add(
            field,
            () => field.Value,
            text => string.IsNullOrWhiteSpace(text) ? message : null,
            message => field.Error(message),
            () => field.Focus(),
            handler => field.Input.OnValue("input", value => handler()));

    public ValidationProvider Required(TextArea field, string message = RequiredMessage) =>
        Add(
            field,
            () => field.Value,
            text => string.IsNullOrWhiteSpace(text) ? message : null,
            message => field.Error(message),
            () => field.Focus(),
            handler => field.Input.OnValue("input", value => handler()));

    public ValidationProvider Required(SelectField field, string message = "Choose an option.") =>
        Add(
            field,
            () => field.IsMulti ? (field.Values.Count > 0 ? "selected" : string.Empty) : field.Value,
            text => string.IsNullOrWhiteSpace(text) ? message : null,
            message => field.Error(message),
            () => field.Select.Focus(),
            handler =>
            {
                if (field.IsMulti) field.WhenSelectionChanged(handler);
                else field.Select.OnValue("change", value => handler());
            });

    public ValidationProvider Email(TextField field, string message = "Enter a valid email address.") =>
        Add(
            field,
            () => field.Value,
            text => TextRules.IsEmail(text) ? null : message,
            message => field.Error(message),
            () => field.Focus(),
            handler => field.Input.OnValue("input", value => handler()));

    public ValidationProvider Required(Checkbox field, string message = "Please confirm this item.") =>
        Add(
            field,
            () => field.IsChecked ? "true" : string.Empty,
            text => text.Length == 0 ? message : null,
            message => field.Error(message),
            () => field.Input.Focus(),
            handler => field.Input.OnChecked("change", value => handler()));

    public ValidationProvider Check(TextField field, Func<string, string?> check) =>
        Add(
            field,
            () => field.Value,
            check,
            message => field.Error(message),
            () => field.Focus(),
            handler => field.Input.OnValue("input", value => handler()));

    public ValidationProvider Check(TextArea field, Func<string, string?> check) =>
        Add(
            field,
            () => field.Value,
            check,
            message => field.Error(message),
            () => field.Focus(),
            handler => field.Input.OnValue("input", value => handler()));

    /// <summary>Shows every error and focuses the first field that fails.</summary>
    public bool Validate()
    {
        // A field can hold more than one rule. Keep the first message for it.
        var order = new List<Rule>();
        var messages = new Dictionary<object, string?>();

        foreach (var rule in _rules)
        {
            if (!messages.ContainsKey(rule.Key))
            {
                messages[rule.Key] = null;
                order.Add(rule);
            }

            var message = rule.Check(rule.Read());
            if (messages[rule.Key] is null && message is not null) messages[rule.Key] = message;
        }

        var valid = true;
        Action? first = null;

        foreach (var rule in order)
        {
            var message = messages[rule.Key];
            rule.Show(message);
            if (message is null) continue;

            valid = false;
            first ??= rule.Focus;
        }

        first?.Invoke();
        return valid;
    }

    /// <summary>Removes every error message, from the rules and from the form.</summary>
    public void Clear()
    {
        foreach (var rule in _rules) rule.Show(null);
        Form.ClearErrors();
    }

    /// <summary>
    /// Shows a message that does not come from a rule, such as an answer from
    /// your server. A null or empty message clears it.
    /// </summary>
    public ValidationProvider SetError(DomNode control, string? message)
    {
        Form.SetError(control, message);
        return this;
    }

    private ValidationProvider Add(
        object key,
        Func<string> read,
        Func<string, string?> check,
        Action<string?> show,
        Action focus,
        Action<Action> watch)
    {
        _rules.Add(new Rule
        {
            Key = key,
            Read = read,
            Check = check,
            Show = show,
            Focus = focus,
        });

        if (ClearOnInput) watch(() => show(null));
        return this;
    }

    private sealed class Rule
    {
        public object Key { get; init; } = new();

        public Func<string> Read { get; init; } = () => string.Empty;

        public Func<string, string?> Check { get; init; } = _ => null;

        public Action<string?> Show { get; init; } = _ => { };

        public Action Focus { get; init; } = () => { };
    }
}
