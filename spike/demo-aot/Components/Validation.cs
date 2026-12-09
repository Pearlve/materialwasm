using System;
using System.Collections.Generic;

namespace MaterialWasm;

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
            () => field.Value,
            text => string.IsNullOrWhiteSpace(text) ? message : null,
            message => field.Error(message),
            () => field.Select.Focus(),
            handler => field.Select.OnValue("change", value => handler()));

    public ValidationProvider Email(TextField field, string message = "Enter a valid email address.") =>
        Add(
            field,
            () => field.Value,
            text => IsEmail(text) ? null : message,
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

    /// <summary>Removes every error message.</summary>
    public void Clear()
    {
        foreach (var rule in _rules) rule.Show(null);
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

    private static bool IsEmail(string text)
    {
        var at = text.IndexOf('@');
        if (at <= 0 || at == text.Length - 1) return false;
        if (text.IndexOf(' ') >= 0) return false;
        var dot = text.IndexOf('.', at);
        return dot > at + 1 && dot < text.Length - 1;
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
