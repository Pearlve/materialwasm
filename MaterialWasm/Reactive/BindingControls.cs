using System;

namespace MaterialWasm;

/// <summary>
/// The form controls that write both ways to a signal. Each binding is tied to
/// the control's root node, so removing the control stops the binding.
///
/// This file needs the controls, so it compiles where they are, while the
/// <c>Binding</c> half that pairs two subscriptions sits in the runtime layer.
/// <c>Binding.Pair</c> is internal there, and the two assemblies that compile
/// this file may call it.
/// </summary>
public static partial class Binding
{
    /// <summary>Two-way binding between a signal and a text field.</summary>
    public static IDisposable Bind(this Signal<string> signal, TextField field) =>
        field.Root.Keep(Binding.Pair(
            Dom.OnValue(field.Input.Handle, "input", value => signal.Set(value)),
            signal.Subscribe(value => field.SetValue(value))));

    /// <summary>Two-way binding between a signal and a switch.</summary>
    public static IDisposable Bind(this Signal<bool> signal, Switch control) =>
        control.Root.Keep(Binding.Pair(
            Dom.OnChecked(control.Input.Handle, "change", value => signal.Set(value)),
            signal.Subscribe(value => control.IsChecked = value)));

    /// <summary>Two-way binding between a signal and a checkbox.</summary>
    public static IDisposable Bind(this Signal<bool> signal, Checkbox control) =>
        control.Root.Keep(Binding.Pair(
            Dom.OnChecked(control.Input.Handle, "change", value => signal.Set(value)),
            signal.Subscribe(value => control.IsChecked = value)));

    /// <summary>Two-way binding between a signal and a slider.</summary>
    public static IDisposable Bind(this Signal<int> signal, Slider control) =>
        control.Root.Keep(Binding.Pair(
            Dom.OnValue(control.Input.Handle, "input", text =>
            {
                if (int.TryParse(text, out var value)) signal.Set(value);
            }),
            signal.Subscribe(control.SetValue)));

    /// <summary>Two-way binding between a signal and a select field.</summary>
    public static IDisposable Bind(this Signal<string> signal, SelectField field) =>
        field.Root.Keep(Binding.Pair(
            Dom.OnValue(field.Select.Handle, "change", value => signal.Set(value)),
            signal.Subscribe(value => field.Value = value)));

    /// <summary>Two-way binding between a signal and a star rating.</summary>
    public static IDisposable Bind(this Signal<int> signal, Rating rating) =>
        rating.Root.Keep(Binding.Pair(
            rating.OnChange(value => signal.Set(value)),
            signal.Subscribe(value => rating.Value = value)));

    /// <summary>
    /// One Dispose stops both halves of a two-way binding. It sits in this file,
    /// and not in Binding.cs, because only a control binds two ways, and the
    /// runtime layer has no control.
    /// </summary>
    internal static IDisposable Pair(IDisposable fromControl, IDisposable toControl) =>
        new Subscription(() =>
        {
            fromControl.Dispose();
            toControl.Dispose();
        });
}
