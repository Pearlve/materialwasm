using System;
using System.Collections.Generic;
using System.ComponentModel.DataAnnotations;

namespace MaterialWasm;

/// <summary>
/// Two-way binding between the controls of a form and one model object. Each
/// <c>Bind</c> reads the model into the control, and writes the control back
/// into the model when the user changes it. <see cref="Rule"/> and
/// <see cref="Annotations"/> add validation that <see cref="Validate"/> shows
/// through an <see cref="ErrorProvider"/>. <see cref="IsValid"/>,
/// <see cref="Errors"/> and <see cref="Reset"/> hold the state of the form, as
/// MudForm does.
/// </summary>
public sealed class FormModel<T> where T : class
{
    private readonly List<Link> _links = new();
    private readonly List<CheckRule> _rules = new();
    private readonly List<Action<T>> _changed = new();
    private readonly List<Action> _resets = new();
    private readonly List<Message> _messages = new();
    private ErrorProvider? _errors;

    public FormModel(T model) => Value = model ?? throw new ArgumentNullException(nameof(model));

    /// <summary>The model that the controls read and write.</summary>
    public T Value { get; private set; }

    /// <summary>True while the form holds no error. It starts true.</summary>
    public bool IsValid => _messages.Count == 0;

    /// <summary>True while the form holds at least one error message.</summary>
    public bool HasErrors => _messages.Count > 0;

    /// <summary>The messages of the last <see cref="Validate"/> and of <see cref="SetError"/>, one for each broken control.</summary>
    public string[] Errors
    {
        get
        {
            var list = new string[_messages.Count];
            for (var i = 0; i < _messages.Count; i++) list[i] = _messages[i].Text;
            return list;
        }
    }

    /// <summary>Runs the handler after a control changes the model.</summary>
    public FormModel<T> OnChange(Action<T> handler)
    {
        _changed.Add(handler);
        return this;
    }

    /// <summary>Shows the errors of <see cref="Validate"/> and <see cref="SetError"/> on the given provider.</summary>
    public FormModel<T> ErrorsOn(ErrorProvider provider)
    {
        _errors = provider;
        return this;
    }

    /// <summary>Adds one rule. A null message means the model passes it.</summary>
    public FormModel<T> Rule(Func<T, string?> check, DomNode control)
    {
        _rules.Add(new CheckRule(check, control));
        return this;
    }

    /// <summary>
    /// Adds the data annotations of one field, such as <c>RequiredAttribute</c>
    /// or <c>RangeAttribute</c>, and the model value they check. The first
    /// broken rule gives its message and <see cref="Validate"/> shows it on the
    /// control you name. An ahead-of-time build has no type metadata, so the page
    /// passes the attributes here instead of reading them from the model.
    /// </summary>
    public FormModel<T> Annotations(Func<T, object?> value, DomNode control, params ValidationAttribute[] rules)
    {
        if (rules is null || rules.Length == 0) return this;

        _rules.Add(new CheckRule(model =>
        {
            var current = value(model);
            foreach (var rule in rules)
            {
                var message = Check(rule, current);
                if (message is not null) return message;
            }

            return null;
        }, control));

        return this;
    }

    public FormModel<T> Bind(TextField field, Func<T, string> get, Action<T, string> set)
    {
        Wire(
            () => set(Value, field.Value ?? string.Empty),
            () => field.SetValue(get(Value) ?? string.Empty),
            handler => field.Input.OnValue("input", _ => handler()),
            get,
            set);
        return this;
    }

    public FormModel<T> Bind(TextArea field, Func<T, string> get, Action<T, string> set)
    {
        Wire(
            () => set(Value, field.Value ?? string.Empty),
            () => field.Value = get(Value) ?? string.Empty,
            handler => field.Input.OnValue("input", _ => handler()),
            get,
            set);
        return this;
    }

    public FormModel<T> Bind(SelectField field, Func<T, string> get, Action<T, string> set)
    {
        Wire(
            () => set(Value, field.Value ?? string.Empty),
            () => field.Value = get(Value) ?? string.Empty,
            handler => field.Select.OnValue("change", _ => handler()),
            get,
            set);
        return this;
    }

    public FormModel<T> Bind(Switch control, Func<T, bool> get, Action<T, bool> set)
    {
        Wire(
            () => set(Value, control.IsChecked),
            () => control.IsChecked = get(Value),
            handler => control.Input.OnChecked("change", _ => handler()),
            get,
            set);
        return this;
    }

    public FormModel<T> Bind(Checkbox control, Func<T, bool> get, Action<T, bool> set)
    {
        Wire(
            () => set(Value, control.IsChecked),
            () => control.IsChecked = get(Value),
            handler => control.Input.OnChecked("change", _ => handler()),
            get,
            set);
        return this;
    }

    public FormModel<T> Bind(Slider control, Func<T, int> get, Action<T, int> set)
    {
        Wire(
            () => set(Value, control.Value),
            () => control.SetValue(get(Value)),
            handler => control.Input.OnValue("input", _ => handler()),
            get,
            set);
        return this;
    }

    public FormModel<T> Bind(NumberField field, Func<T, double> get, Action<T, double> set)
    {
        Wire(
            () => set(Value, field.Value),
            () => field.Value = get(Value),
            null,
            get,
            set);

        field.OnChange(value =>
        {
            set(Value, value);
            Notify();
        });
        return this;
    }

    public FormModel<T> Bind(DatePicker picker, Func<T, DateTime?> get, Action<T, DateTime?> set)
    {
        Wire(
            () => set(Value, picker.Value),
            () => picker.Value = get(Value),
            null,
            get,
            set);

        picker.OnChange(date =>
        {
            set(Value, date);
            Notify();
        });
        return this;
    }

    /// <summary>Writes every control into the model. Call it before you save.</summary>
    public T Read()
    {
        foreach (var link in _links) link.Pull();
        return Value;
    }

    /// <summary>Writes the model into every control.</summary>
    public FormModel<T> Write()
    {
        foreach (var link in _links) link.Push();
        return this;
    }

    /// <summary>Replaces the model and writes it into every control.</summary>
    public FormModel<T> SetModel(T model)
    {
        Value = model ?? throw new ArgumentNullException(nameof(model));
        return Write();
    }

    /// <summary>
    /// Puts the values from when each field was bound back into the model and
    /// the controls, clears every message and runs <see cref="OnChange"/>. The
    /// form returns to a valid state, as with <c>MudForm.ResetAsync</c>.
    /// </summary>
    public FormModel<T> Reset()
    {
        ClearErrors();
        foreach (var reset in _resets) reset();
        Notify();
        return this;
    }

    /// <summary>
    /// Reads the controls, runs every rule and shows the messages. Returns false
    /// while at least one rule fails. Add <c>ErrorsOn(provider)</c> to see them.
    /// </summary>
    public bool Validate()
    {
        Read();
        ClearErrors();

        foreach (var rule in _rules)
        {
            string? message;
            try
            {
                message = rule.Check(Value);
            }
            catch (Exception error)
            {
                message = error.GetType().Name;
            }

            if (message is not null) Show(rule.Control, message);
        }

        return IsValid;
    }

    public FormModel<T> ClearErrors()
    {
        _messages.Clear();
        _errors?.Clear();
        return this;
    }

    /// <summary>
    /// Shows a message that does not come from a rule, such as an answer from
    /// your server, under the control you name. A null or empty message clears
    /// it. Add <c>ErrorsOn(provider)</c> to see it on the page.
    /// </summary>
    public FormModel<T> SetError(DomNode control, string? message)
    {
        Show(control, message);
        return this;
    }

    private void Wire<TValue>(
        Action pull,
        Action push,
        Action<Action>? watch,
        Func<T, TValue> get,
        Action<T, TValue> set)
    {
        var start = get(Value);
        _links.Add(new Link(pull, push));
        _resets.Add(() =>
        {
            set(Value, start);
            push();
        });

        watch?.Invoke(() =>
        {
            pull();
            Notify();
        });

        push();
    }

    private void Show(DomNode control, string? message)
    {
        _errors?.SetError(control, message);

        var entry = Find(control);
        if (string.IsNullOrWhiteSpace(message))
        {
            if (entry is not null) _messages.Remove(entry);
            return;
        }

        if (entry is not null)
        {
            entry.Text = message;
            return;
        }

        _messages.Add(new Message(control, message));
    }

    private Message? Find(DomNode control)
    {
        foreach (var entry in _messages)
        {
            if (ReferenceEquals(entry.Control, control)) return entry;
        }

        return null;
    }

    private void Notify()
    {
        foreach (var handler in _changed.ToArray()) handler(Value);
    }

    /// <summary>Runs one data annotation, and gives the message of a broken value.</summary>
    private static string? Check(ValidationAttribute rule, object? value)
    {
        var result = rule.GetValidationResult(value, new ValidationContext(value ?? string.Empty) { DisplayName = "value" });
        if (result is null || result == ValidationResult.Success) return null;

        return result.ErrorMessage ?? "The value is not valid.";
    }

    private sealed class Link
    {
        public Link(Action pull, Action push)
        {
            Pull = pull;
            Push = push;
        }

        /// <summary>Control to model.</summary>
        public Action Pull { get; }

        /// <summary>Model to control.</summary>
        public Action Push { get; }
    }

    private sealed class CheckRule
    {
        public CheckRule(Func<T, string?> check, DomNode control)
        {
            Check = check;
            Control = control;
        }

        public Func<T, string?> Check { get; }

        public DomNode Control { get; }
    }

    private sealed class Message
    {
        public Message(DomNode control, string text)
        {
            Control = control;
            Text = text;
        }

        public DomNode Control { get; }

        public string Text { get; set; }
    }
}
