using System;

namespace MaterialWasm;

/// <summary>Connects signals to DOM nodes and form controls.</summary>
public static class Binding
{
    /// <summary>Two-way binding between a signal and a text field.</summary>
    public static IDisposable Bind(this Signal<string> signal, TextField field)
    {
        var input = field.Input.OnValue("input", value => signal.Set(value));
        var output = signal.Subscribe(value => field.SetValue(value));
        return new Subscription(() =>
        {
            input.Dispose();
            output.Dispose();
        });
    }

    /// <summary>Two-way binding between a signal and a switch.</summary>
    public static IDisposable Bind(this Signal<bool> signal, Switch control)
    {
        var input = control.Input.OnChecked("change", value => signal.Set(value));
        var output = signal.Subscribe(value => control.IsChecked = value);
        return new Subscription(() =>
        {
            input.Dispose();
            output.Dispose();
        });
    }

    /// <summary>Two-way binding between a signal and a checkbox.</summary>
    public static IDisposable Bind(this Signal<bool> signal, Checkbox control)
    {
        var input = control.Input.OnChecked("change", value => signal.Set(value));
        var output = signal.Subscribe(value => control.IsChecked = value);
        return new Subscription(() =>
        {
            input.Dispose();
            output.Dispose();
        });
    }

    /// <summary>Two-way binding between a signal and a slider.</summary>
    public static IDisposable Bind(this Signal<int> signal, Slider control)
    {
        var input = control.Input.OnValue("input", text =>
        {
            if (int.TryParse(text, out var value)) signal.Set(value);
        });
        var output = signal.Subscribe(control.SetValue);
        return new Subscription(() =>
        {
            input.Dispose();
            output.Dispose();
        });
    }

    /// <summary>Two-way binding between a signal and a select field.</summary>
    public static IDisposable Bind(this Signal<string> signal, SelectField field)
    {
        var input = field.Select.OnValue("change", value => signal.Set(value));
        var output = signal.Subscribe(value => field.Value = value);
        return new Subscription(() =>
        {
            input.Dispose();
            output.Dispose();
        });
    }

    /// <summary>Two-way binding between a signal and a star rating.</summary>
    public static IDisposable Bind(this Signal<int> signal, Rating rating)
    {
        var input = rating.OnChange(value => signal.Set(value));
        var output = signal.Subscribe(value => rating.Value = value);
        return new Subscription(() =>
        {
            input.Dispose();
            output.Dispose();
        });
    }

    /// <summary>Writes the signal text into a node.</summary>
    public static IDisposable Text(this IReadSignal<string> signal, DomNode node) =>
        signal.Subscribe(value => node.SetText(value ?? string.Empty));

    /// <summary>Writes the signal value into a node with a format function.</summary>
    public static IDisposable Text<T>(this IReadSignal<T> signal, DomNode node, Func<T, string> format) =>
        signal.Subscribe(value => node.SetText(format(value)));

    /// <summary>Shows the node while the signal is true and hides it while false.</summary>
    public static IDisposable Show(this IReadSignal<bool> signal, DomNode node) =>
        signal.Subscribe(value => node.ToggleClass("md-hidden", !value));

    /// <summary>Adds a class to the node while the signal is true.</summary>
    public static IDisposable Class(this IReadSignal<bool> signal, DomNode node, string className) =>
        signal.Subscribe(value => node.ToggleClass(className, value));

    /// <summary>Sets an attribute from the signal value.</summary>
    public static IDisposable Attribute<T>(this IReadSignal<T> signal, DomNode node, string name, Func<T, string> format) =>
        signal.Subscribe(value => node.SetAttr(name, format(value)));

    /// <summary>Sets one style property from the signal value.</summary>
    public static IDisposable Style<T>(this IReadSignal<T> signal, DomNode node, string property, Func<T, string> format) =>
        signal.Subscribe(value => node.Style(property, format(value)));
}
