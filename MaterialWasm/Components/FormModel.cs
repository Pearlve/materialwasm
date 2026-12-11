using System;
using System.Collections.Generic;

namespace MaterialWasm;

/// <summary>
/// Two-way binding between the controls of a form and one model object. Each
/// <c>Bind</c> reads the model into the control, and writes the control back
/// into the model when the user changes it. <see cref="Rule"/> adds validation
/// that <see cref="Validate"/> shows through an <see cref="ErrorProvider"/>.
/// </summary>
public sealed class FormModel<T> where T : class
{
    private readonly List<Link> _links = new();
    private readonly List<CheckRule> _rules = new();
    private readonly List<Action<T>> _changed = new();
    private ErrorProvider? _errors;

    public FormModel(T model) => Value = model ?? throw new ArgumentNullException(nameof(model));

    /// <summary>The model that the controls read and write.</summary>
    public T Value { get; private set; }

    /// <summary>True while the error provider shows at least one message.</summary>
    public bool HasErrors => _errors?.HasErrors ?? false;

    /// <summary>Runs the handler after a control changes the model.</summary>
    public FormModel<T> OnChange(Action<T> handler)
    {
        _changed.Add(handler);
        return this;
    }

    /// <summary>Shows the errors of <see cref="Validate"/> on the given provider.</summary>
    public FormModel<T> Errors(ErrorProvider provider)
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

    public FormModel<T> Bind(TextField field, Func<T, string> get, Action<T, string> set)
    {
        Wire(
            () => set(Value, field.Value ?? string.Empty),
            () => field.SetValue(get(Value) ?? string.Empty),
            handler => field.Input.OnValue("input", _ => handler()));
        return this;
    }

    public FormModel<T> Bind(TextArea field, Func<T, string> get, Action<T, string> set)
    {
        Wire(
            () => set(Value, field.Value ?? string.Empty),
            () => field.Value = get(Value) ?? string.Empty,
            handler => field.Input.OnValue("input", _ => handler()));
        return this;
    }

    public FormModel<T> Bind(SelectField field, Func<T, string> get, Action<T, string> set)
    {
        Wire(
            () => set(Value, field.Value ?? string.Empty),
            () => field.Value = get(Value) ?? string.Empty,
            handler => field.Select.OnValue("change", _ => handler()));
        return this;
    }

    public FormModel<T> Bind(Switch control, Func<T, bool> get, Action<T, bool> set)
    {
        Wire(
            () => set(Value, control.IsChecked),
            () => control.IsChecked = get(Value),
            handler => control.Input.OnChecked("change", _ => handler()));
        return this;
    }

    public FormModel<T> Bind(Checkbox control, Func<T, bool> get, Action<T, bool> set)
    {
        Wire(
            () => set(Value, control.IsChecked),
            () => control.IsChecked = get(Value),
            handler => control.Input.OnChecked("change", _ => handler()));
        return this;
    }

    public FormModel<T> Bind(Slider control, Func<T, int> get, Action<T, int> set)
    {
        Wire(
            () => set(Value, control.Value),
            () => control.SetValue(get(Value)),
            handler => control.Input.OnValue("input", _ => handler()));
        return this;
    }

    public FormModel<T> Bind(DatePicker picker, Func<T, DateTime?> get, Action<T, DateTime?> set)
    {
        Wire(
            () => set(Value, picker.Value),
            () => picker.Value = get(Value),
            null);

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
    /// Reads the controls, runs every rule and shows the messages. Returns false
    /// while at least one rule fails. Add <c>Errors(provider)</c> to see them.
    /// </summary>
    public bool Validate()
    {
        Read();
        ClearErrors();

        var valid = true;
        foreach (var rule in _rules)
        {
            var message = rule.Check(Value);
            if (message is null) continue;

            valid = false;
            _errors?.SetError(rule.Control, message);
        }

        return valid;
    }

    public FormModel<T> ClearErrors()
    {
        _errors?.Clear();
        return this;
    }

    /// <summary>
    /// Shows a message that does not come from a rule, such as an answer from
    /// your server, under the control you name. Add <c>Errors(provider)</c> to
    /// see it.
    /// </summary>
    public FormModel<T> SetError(DomNode control, string? message)
    {
        _errors?.SetError(control, message);
        return this;
    }

    private void Wire(Action pull, Action push, Action<Action>? watch)
    {
        _links.Add(new Link(pull, push));

        watch?.Invoke(() =>
        {
            pull();
            Notify();
        });

        push();
    }

    private void Notify()
    {
        foreach (var handler in _changed.ToArray()) handler(Value);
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
}
