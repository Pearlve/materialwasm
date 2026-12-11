// The spike: the smallest set of names the Razor compiler calls.
// Only what a simple .razor file needs: elements, attributes, text, if, foreach
// and one event handler. The builder now makes a tree, not a text log.
using System;
using System.Collections.Generic;
using System.Globalization;
using System.Threading.Tasks;

namespace Microsoft.AspNetCore.Components
{
    [AttributeUsage(AttributeTargets.Property, AllowMultiple = false)]
    public sealed class ParameterAttribute : Attribute
    {
        public bool CaptureUnmatchedValues { get; set; }
    }

    [AttributeUsage(AttributeTargets.Property, AllowMultiple = false)]
    public sealed class CascadingParameterAttribute : Attribute
    {
    }

    public interface IComponent
    {
        void Attach(RenderHandle renderHandle);

        Task SetParametersAsync(ParameterView parameters);
    }

    public readonly struct ParameterView
    {
    }

    public readonly struct RenderHandle
    {
    }

    public delegate void RenderFragment(Rendering.RenderTreeBuilder builder);

    public delegate RenderFragment RenderFragment<in T>(T value);

    /// <summary>Lets the renderer fire either callback shape without a type switch.</summary>
    public interface IEventCallback
    {
        void Fire();

        /// <summary>True for a binder from @bind: the page hands it the field text.</summary>
        bool IsTextBinder { get; }

        void FireText(string? text);
    }

    /// <summary>The value a field shows, for @bind.</summary>
    public static class BindConverter
    {
        public static string? FormatValue(string? value, CultureInfo? culture = null) => value;

        public static string? FormatValue(bool value, CultureInfo? culture = null) => value ? "true" : "false";

        public static string? FormatValue<T>(T value, string? format, CultureInfo? culture) =>
            value?.ToString();
    }

    public struct EventCallback : IEventCallback
    {
        private readonly object? _receiver;
        private readonly object? _callback;

        public EventCallback(object? receiver, object? callback)
        {
            _receiver = receiver;
            _callback = callback;
        }

        public static readonly EventCallbackFactory Factory = new();

        private readonly Action<string?>? _binder;

        /// <summary>The binder a @bind attribute makes: the field text sets the value.</summary>
        internal EventCallback(Action<string?> binder)
        {
            _receiver = null;
            _callback = binder;
            _binder = binder;
        }

        public bool HasDelegate => _receiver is not null || _binder is not null;

        public bool IsTextBinder => _binder is not null;

        public void FireText(string? text) => _binder?.Invoke(text);

        public Task InvokeAsync() => _callback is Action action ? Run(action) : Task.CompletedTask;

        public void Fire() => InvokeAsync();

        private static Task Run(Action action)
        {
            action();
            return Task.CompletedTask;
        }
    }

    public readonly struct EventCallback<T> : IEventCallback
    {
        public bool IsTextBinder => false;

        public void FireText(string? text)
        {
        }

        private readonly object? _callback;

        public EventCallback(object? receiver, object? callback)
        {
            _callback = callback;
        }

        public bool HasDelegate => _callback is not null;

        public Task InvokeAsync(T arg)
        {
            return _callback switch
            {
                Action<T> action => Run(action, arg),
                Func<T, Task> async => async(arg),
                _ => Task.CompletedTask,
            };
        }

        /// <summary>The spike passes no event data; the handler ignores it.</summary>
        public void Fire() => InvokeAsync(default!);

        private static Task Run(Action<T> action, T arg)
        {
            action(arg);
            return Task.CompletedTask;
        }
    }

    public sealed class EventCallbackFactory
    {
        /// <summary>What @bind makes: a callback that writes the field text into the value.</summary>
        public EventCallback CreateBinder<T>(object receiver, Action<T> setter, T existingValue) =>
            new(text =>
            {
                if (text is T value) setter(value);
            });

        public EventCallback Create(object receiver, Action callback) => new(receiver, callback);

        public EventCallback Create(object receiver, Func<Task> callback) => new(receiver, callback);

        public EventCallback<T> Create<T>(object receiver, Action<T> callback) => new(receiver, callback);

        public EventCallback<T> Create<T>(object receiver, Func<T, Task> callback) => new(receiver, callback);

        // A component that passes one of its own EventCallback parameters straight
        // to an element makes this call, as it does in Blazor.
        public EventCallback Create(object receiver, EventCallback callback) => callback;

        public EventCallback<T> Create<T>(object receiver, EventCallback<T> callback) => callback;

    }

    /// <summary>
    /// What @bind makes, as Blazor has it: an extension on the factory that returns a
    /// callback which writes the field text into the value. The factory itself also
    /// carries the method, because the Razor bind check looks for it there.
    /// </summary>
    public static class EventCallbackFactoryBinderExtensions
    {
        public static EventCallback CreateBinder(this EventCallbackFactory factory, object receiver, Action<string?> setter, string? existingValue) =>
            new(text => setter(text));

        public static EventCallback CreateBinder<T>(this EventCallbackFactory factory, object receiver, Action<T> setter, T existingValue) =>
            new(text =>
            {
                if (text is T value) setter(value);
            });

        public static EventCallback CreateBinder<T>(this EventCallbackFactory factory, object receiver, Action<T> setter, T existingValue, CultureInfo? culture) =>
            factory.CreateBinder(receiver, setter, existingValue);

        public static EventCallback CreateBinder<T>(this EventCallbackFactory factory, object receiver, Action<T> setter, T existingValue, string? format) =>
            factory.CreateBinder(receiver, setter, existingValue);
    }

    public class ComponentBase : IComponent
    {
        public void Attach(RenderHandle renderHandle)
        {
        }

        public virtual Task SetParametersAsync(ParameterView parameters) => Task.CompletedTask;

        protected virtual void BuildRenderTree(Rendering.RenderTreeBuilder builder)
        {
        }

        ///
        /// <summary>
        /// Lets a renderer build the tree. BuildRenderTree stays protected, as it is
        /// in Blazor, so a .razor file's override keeps working.
        /// </summary>
        public void Render(Rendering.RenderTreeBuilder builder) => BuildRenderTree(builder);

        protected void StateHasChanged()
        {
        }

        protected virtual void OnInitialized()
        {
        }

        protected virtual void OnParametersSet()
        {
        }
    }
}

namespace Microsoft.AspNetCore.Components.Rendering
{
    /// <summary>One item the component asked to render.</summary>
    public abstract class RenderNode
    {
    }

    public sealed class ElementNode : RenderNode
    {
        public ElementNode(string tag)
        {
            Tag = tag;
            Attributes = new List<AttributeEntry>();
            Children = new List<RenderNode>();
        }

        public string Tag { get; }

        public List<AttributeEntry> Attributes { get; }

        public List<RenderNode> Children { get; }

        public string? Key { get; set; }
    }

    public sealed class TextNode : RenderNode
    {
        public TextNode(string text)
        {
            Text = text;
        }

        public string Text { get; }
    }

    /// <summary>Markup the Razor compiler folded into one string, for example a static paragraph.</summary>
    public sealed class MarkupNode : RenderNode
    {
        public MarkupNode(string markup)
        {
            Markup = markup;
        }

        public string Markup { get; }
    }

    public sealed class AttributeEntry
    {
        public AttributeEntry(string name, object? value)
        {
            Name = name;
            Value = value;
        }

        public string Name { get; }

        public object? Value { get; }
    }

    /// <summary>Collects what a component asked to render, as a tree.</summary>
    public sealed class RenderTreeBuilder
    {
        private readonly List<RenderNode> _root = new();
        private readonly Stack<ElementNode> _open = new();

        public IReadOnlyList<RenderNode> Root => _root;

        public void OpenElement(int sequence, string elementName)
        {
            var element = new ElementNode(elementName);
            Add(element);
            _open.Push(element);
        }

        public void CloseElement() => _open.Pop();

        public void OpenComponent<TComponent>(int sequence) => OpenElement(sequence, "component");

        public void CloseComponent() => CloseElement();

        public void AddAttribute(int sequence, string name, object? value) => Set(name, value);

        public void AddAttribute(int sequence, string name, bool value) => Set(name, value);

        /// <summary>@attributes writes a whole dictionary of attributes this way.</summary>
        public void AddMultipleAttributes(int sequence, IEnumerable<KeyValuePair<string, object?>>? attributes)
        {
            if (attributes is null) return;

            foreach (var pair in attributes) Set(pair.Key, pair.Value);
        }

        public void AddAttribute(int sequence, string name, EventCallback value) => Set(name, value);

        public void AddAttribute<T>(int sequence, string name, EventCallback<T> value) => Set(name, value);

        public void AddAttribute(int sequence, string name, Action value) => Set(name, value);

        // Blazor calls the fragment here, so the items it writes land in this tree.
        public void AddContent(int sequence, RenderFragment? fragment) => fragment?.Invoke(this);

        public void AddContent(int sequence, object? value) => AddText(Convert.ToString(value, CultureInfo.InvariantCulture));

        public void AddContent(int sequence, string? value) => AddText(value);

        public void AddMarkupContent(int sequence, string? markup)
        {
            if (!string.IsNullOrEmpty(markup)) Add(new MarkupNode(markup));
        }

        public void AddComponentParameter(int sequence, string name, object? value) => Set(name, value);

        /// <summary>@bind asks the page to follow the value attribute after a change.</summary>
        public void SetUpdatesAttributeName(string name)
        {
        }

        public void SetKey(object? value)
        {
            var element = Current();
            if (element is not null) element.Key = Convert.ToString(value, CultureInfo.InvariantCulture);
        }

        private ElementNode? Current() => _open.Count == 0 ? null : _open.Peek();

        private void Add(RenderNode node)
        {
            var parent = Current();
            if (parent is null) _root.Add(node);
            else parent.Children.Add(node);
        }

        private void AddText(string? text)
        {
            if (string.IsNullOrEmpty(text)) return;
            Add(new TextNode(text));
        }

        private void Set(string name, object? value)
        {
            var element = Current();
            if (element is null) return;
            element.Attributes.Add(new AttributeEntry(name, value));
        }
    }
}

namespace Microsoft.AspNetCore.Components.CompilerServices
{
    /// <summary>
    /// What the Razor compiler calls when an attribute value has a type it checks,
    /// as it does for @attributes and for a value passed to a child component.
    /// </summary>
    public static class RuntimeHelpers
    {
        public static T TypeCheck<T>(T value) => value;

        public static void SetKey(object? obj, object? key)
        {
        }
    }
}
