using System;

namespace MaterialWasm;

/// <summary>
/// Connects signals to DOM nodes. A binding is tied to the node it writes to, so
/// removing or disposing that node stops the binding. The form controls are in
/// <c>BindingControls.cs</c>.
/// </summary>
public static partial class Binding
{
    /// <summary>
    /// A computed value that this node owns. Remove or Dispose on the node drops
    /// the signals the value reads, so nothing needs a manual call. Make the
    /// value on the node that shows it, one value per node.
    /// </summary>
    public static Computed<T> Computed<T>(this DomNode node, Func<T> compute)
    {
        var value = new Computed<T>(compute);
        node.Keep(value);
        return value;
    }

    /// <summary>Writes the signal text into a node.</summary>
    public static IDisposable Text(this IReadSignal<string> signal, DomNode node) =>
        node.Keep(signal.Subscribe(value => node.SetText(value ?? string.Empty)));

    /// <summary>Writes the signal value into a node with a format function.</summary>
    public static IDisposable Text<T>(this IReadSignal<T> signal, DomNode node, Func<T, string> format) =>
        node.Keep(signal.Subscribe(value => node.SetText(format(value))));

    /// <summary>Shows the node while the signal is true and hides it while false.</summary>
    public static IDisposable Show(this IReadSignal<bool> signal, DomNode node) =>
        node.Keep(signal.Subscribe(value => node.ToggleClass("md-hidden", !value)));

    /// <summary>Adds a class to the node while the signal is true.</summary>
    public static IDisposable Class(this IReadSignal<bool> signal, DomNode node, string className) =>
        node.Keep(signal.Subscribe(value => node.ToggleClass(className, value)));

    /// <summary>Sets an attribute from the signal value.</summary>
    public static IDisposable Attribute<T>(this IReadSignal<T> signal, DomNode node, string name, Func<T, string> format) =>
        node.Keep(signal.Subscribe(value => node.SetAttr(name, format(value))));

    /// <summary>Sets one style property from the signal value.</summary>
    public static IDisposable Style<T>(this IReadSignal<T> signal, DomNode node, string property, Func<T, string> format) =>
        node.Keep(signal.Subscribe(value => node.Style(property, format(value))));

    /// <summary>One Dispose stops both halves of a two-way binding.</summary>
    internal static IDisposable Pair(IDisposable fromControl, IDisposable toControl) =>
        new Subscription(() =>
        {
            fromControl.Dispose();
            toControl.Dispose();
        });
}
