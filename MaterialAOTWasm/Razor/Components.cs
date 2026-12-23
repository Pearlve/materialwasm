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

    /// <summary>The route template of a page, which the Razor compiler writes.</summary>
    [AttributeUsage(AttributeTargets.Class, AllowMultiple = true, Inherited = true)]
    public sealed class RouteAttribute : Attribute
    {
        public RouteAttribute(string template) => Template = template;

        public string Template { get; }
    }

    /// <summary>The layout type of a page, which the Razor compiler writes.</summary>
    [AttributeUsage(AttributeTargets.Class, AllowMultiple = false, Inherited = true)]
    public sealed class LayoutAttribute : Attribute
    {
        public LayoutAttribute(Type layoutType) => Layout = layoutType;

        public Type Layout { get; }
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

        /// <summary>True for a handler of ChangeEventArgs, which wants the field text too.</summary>
        bool WantsText { get; }

        /// <summary>True for a handler of KeyboardEventArgs, which wants the key.</summary>
        bool WantsKey { get; }

        /// <summary>True for a handler of a plain event argument, which a toggle
        /// gives the open state as.</summary>
        bool WantsOpen { get; }

        void FireText(string? text);

        void FireKey(string? key);

        void FireOpen(bool open);
    }

    /// <summary>
    /// HTML a component means as markup, as an icon's SVG. The renderer reads it
    /// into nodes, so the page holds a real element and not the text of one.
    /// </summary>
    public readonly struct MarkupString
    {
        public MarkupString(string value)
        {
            Value = value;
        }

        public string Value { get; }

        public override string ToString() => Value ?? string.Empty;
    }

    /// <summary>A reference to a rendered element, which @ref gives the page.</summary>
    public readonly struct ElementReference
    {
        public ElementReference(MaterialWasm.DomNode node) => Node = node;

        /// <summary>The DOM node of the element.</summary>
        public MaterialWasm.DomNode Node { get; }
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

        public bool WantsText => false;

        public bool WantsKey => false;

        public bool WantsOpen => false;

        public void FireText(string? text) => _binder?.Invoke(text);

        public void FireKey(string? key)
        {
        }

        public void FireOpen(bool open)
        {
        }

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

        /// <summary>A change handler reads the field text, as it does in Blazor.</summary>
        public bool WantsText => typeof(T) == typeof(ChangeEventArgs);

        /// <summary>A key handler reads the key that was pressed.</summary>
        public bool WantsKey => typeof(T) == typeof(Web.KeyboardEventArgs);

        /// <summary>
        /// A handler of EventArgs can carry the open state of a toggle. The
        /// renderer binds this only for a toggle event, so the other EventArgs
        /// handlers keep their own path.
        /// </summary>
        public bool WantsOpen => typeof(T) == typeof(EventArgs);

        public void FireText(string? text)
        {
            if (typeof(T) != typeof(ChangeEventArgs)) return;
            InvokeAsync((T)(object)new ChangeEventArgs { Value = text });
        }

        public void FireKey(string? key)
        {
            if (typeof(T) != typeof(Web.KeyboardEventArgs)) return;
            InvokeAsync((T)(object)new Web.KeyboardEventArgs { Key = key ?? string.Empty });
        }

        public void FireOpen(bool open)
        {
            if (typeof(T) != typeof(EventArgs)) return;
            InvokeAsync((T)(object)new ToggleEventArgs { Open = open });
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

    /// <summary>
    /// Turns the text of a field into the type a value binds to, so @bind-Value
    /// works for a number or a switch and not only for text.
    /// </summary>
    public static class TextValues
    {
        public static bool TryFrom<T>(string? text, out T value)
        {
            value = default!;
            var raw = text ?? string.Empty;

            if (typeof(T) == typeof(string))
            {
                value = (T)(object)raw;
                return true;
            }

            if (typeof(T) == typeof(bool))
            {
                value = (T)(object)(raw is "true" or "on" or "1");
                return true;
            }

            if (!MaterialWasm.Numbers.TryNumber(raw, out var number)) return false;

            if (typeof(T) == typeof(int)) { value = (T)(object)(int)number; return true; }
            if (typeof(T) == typeof(long)) { value = (T)(object)(long)number; return true; }
            if (typeof(T) == typeof(double)) { value = (T)(object)number; return true; }
            if (typeof(T) == typeof(float)) { value = (T)(object)(float)number; return true; }
            if (typeof(T).IsEnum) { value = (T)Enum.ToObject(typeof(T), (int)number); return true; }

            return false;
        }
    }

    public sealed class EventCallbackFactory
    {
        /// <summary>What @bind makes: a callback that writes the field text into the value.</summary>
        public EventCallback CreateBinder<T>(object receiver, Action<T> setter, T existingValue) =>
            new(text =>
            {
                if (TextValues.TryFrom(text, out T value)) setter(value);
            });

        public EventCallback Create(object receiver, Action callback) => new(receiver, callback);

        public EventCallback Create(object receiver, Func<Task> callback) => new(receiver, callback);

        public EventCallback<T> Create<T>(object receiver, Action<T> callback) => new(receiver, callback);

        public EventCallback<T> Create<T>(object receiver, Func<T, Task> callback) => new(receiver, callback);

        /// <summary>
        /// A handler that takes no argument, on an event that carries one. A
        /// clear button's Click method is written that way.
        /// </summary>
        public EventCallback<T> Create<T>(object receiver, Action callback) =>
            new(receiver, (Action<T>)(_ => callback()));

        public EventCallback<T> Create<T>(object receiver, Func<Task> callback) =>
            new(receiver, (Func<T, Task>)(_ => callback()));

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
                if (TextValues.TryFrom(text, out T value)) setter(value);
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

        /// <summary>
        /// Runs work the page asks to run. This page has no task loop, so the work
        /// runs now and the caller gets its task.
        /// </summary>
        protected Task InvokeAsync(Action work)
        {
            work();
            return Task.CompletedTask;
        }

        /// <summary>Runs the async work now and gives back its task.</summary>
        protected Task InvokeAsync(Func<Task> work) => work();

        /// <summary>
        /// Paints the page again with the values the control now holds. A handler
        /// of an event paints by itself, so this call is for a change that comes
        /// from elsewhere, such as a timer or the after-render step.
        /// </summary>
        protected void StateHasChanged()
        {
            MaterialWasm.PageRenderer.PaintIfMounted();
        }

        /// <summary>
        /// True when the control wants to paint now. The renderer asks it before
        /// every paint after the first, as Blazor does. False keeps the tree the
        /// last paint showed, so a control that reports a change only sometimes
        /// costs nothing in between.
        /// </summary>
        protected virtual bool ShouldRender() => true;

        /// <summary>True when the control wants to paint now.</summary>
        internal bool WantsPaint() => ShouldRender();

        /// <summary>
        /// Runs after the page holds the tree of this paint, so a control can read
        /// the place of an element here and then ask for a paint with what it
        /// read. The first paint of the control passes true. A paint that
        /// ShouldRender refused does not reach this step.
        /// </summary>
        protected virtual void OnAfterRender(bool firstRender)
        {
        }

        /// <summary>
        /// The same step as OnAfterRender, for a control that writes it async.
        /// This page has no task loop: the call runs up to its first await, and
        /// the work after the await needs a screen that can run tasks.
        /// </summary>
        protected virtual Task OnAfterRenderAsync(bool firstRender) => Task.CompletedTask;

        private bool _rendered;

        /// <summary>
        /// Runs the after-render step once for each paint that showed this
        /// control, and gives back the task of the async part. The renderer takes
        /// the task, so a failure shows in the page's console.
        /// </summary>
        internal Task NotifyAfterRender()
        {
            var first = !_rendered;
            _rendered = true;

            OnAfterRender(first);
            return OnAfterRenderAsync(first);
        }

        private bool _initialized;

        protected virtual void OnInitialized()
        {
        }

        /// <summary>
        /// Runs the step a control takes once, when it enters the page, and gives
        /// back the task of the async part, or null when the step already ran. The
        /// renderer takes the task, so a failure shows in the page's console.
        /// </summary>
        internal Task? NotifyInitialized()
        {
            if (_initialized) return null;
            _initialized = true;

            OnInitialized();
            return OnInitializedAsync();
        }

        /// <summary>
        /// The same step as OnInitialized, for a control that writes it async. A
        /// control that overrides only this one still runs, and it runs after the
        /// sync step. This page has no task loop: the call runs up to its first
        /// await, and the work after the await needs a screen that can run tasks.
        /// </summary>
        protected virtual Task OnInitializedAsync() => Task.CompletedTask;

        protected virtual void OnParametersSet()
        {
        }

        /// <summary>
        /// The same step as OnParametersSet, for a control that writes it async. A
        /// control that overrides only this one still runs, and it runs after the
        /// sync step and before the render.
        /// </summary>
        protected virtual Task OnParametersSetAsync() => Task.CompletedTask;

        /// <summary>
        /// Runs the step a control takes after it gets its parameters, and gives
        /// back the task of the async part. The renderer calls it before each
        /// render, as Blazor does, so a control that copies a value into its own
        /// state shows that value.
        /// </summary>
        internal Task NotifyParametersSet()
        {
            OnParametersSet();
            return OnParametersSetAsync();
        }
    }

    /// <summary>Sets one parameter of a component through the typed code the build generated.</summary>
    public delegate void ComponentSetter(ComponentBase instance, string name, object? value);

    /// <summary>
    /// The typed setter a component registers in its static constructor. A component
    /// without a generated setter leaves it null, and a parameter it does not take
    /// fails with the same message as before.
    /// </summary>
    public static class ComponentSetter<T> where T : ComponentBase
    {
        public static ComponentSetter? Set;
    }

    /// <summary>Shared helpers for the generated parameter setters.</summary>
    public static class ComponentParameters
    {
        /// <summary>Stops the build of a page with the control and the name it does not take.</summary>
        public static void Missing(ComponentBase instance, string name) =>
            throw new InvalidOperationException(
                "The component " + instance.GetType().Name + " has no parameter named \"" + name + "\".");

        /// <summary>
        /// Adds a name the control does not know to its Attributes dictionary, as the
        /// copied controls do with [Parameter(CaptureUnmatchedValues = true)].
        /// </summary>
        public static void Capture<TComponent, TValue>(
            TComponent component, TValue? current, string name, object? value, Action<TComponent, TValue?> set)
            where TComponent : ComponentBase
            where TValue : class, IReadOnlyDictionary<string, object>
        {
            if (current is Dictionary<string, object> live)
            {
                live[name] = value!;
                return;
            }

            var attributes = new Dictionary<string, object>(StringComparer.Ordinal);
            if (current is not null)
            {
                foreach (var pair in current) attributes[pair.Key] = pair.Value;
            }

            attributes[name] = value!;
            set(component, (TValue)(object)attributes);
        }
    }

    /// <summary>A layout component: it wraps the page it shows as Body.</summary>
    public abstract class LayoutComponentBase : ComponentBase
    {
        [Parameter]
        public RenderFragment? Body { get; set; }

        protected override void BuildRenderTree(Rendering.RenderTreeBuilder builder)
        {
            Body?.Invoke(builder);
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

        /// <summary>The action that @ref on the element gives the page.</summary>
        public Action<ElementReference>? Capture { get; set; }
    }

    public sealed class TextNode : RenderNode
    {
        public TextNode(string text)
        {
            Text = text;
        }

        public string Text { get; }
    }

    /// <summary>A child component the markup names, with the parameters it was given.</summary>
    public sealed class ComponentNode : RenderNode
    {
        public ComponentNode(int sequence, Type type, Func<ComponentBase> create, ComponentSetter setParameter)
        {
            Sequence = sequence;
            Type = type;
            Create = create;
            SetParameter = setParameter;
            Parameters = new List<KeyValuePair<string, object?>>();
        }

        public int Sequence { get; }

        /// <summary>A key that gives a component a new instance when the key changes.</summary>
        public string? Key { get; set; }

        public Type Type { get; }

        /// <summary>Makes the instance, so the renderer needs no reflection for that.</summary>
        public Func<ComponentBase> Create { get; }

        /// <summary>The typed setter the build generated for this component.</summary>
        public ComponentSetter SetParameter { get; }

        public List<KeyValuePair<string, object?>> Parameters { get; }

        /// <summary>The action that @ref gives the page, which takes the instance.</summary>
        public Action<object>? Capture { get; set; }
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

    /// <summary>
    /// One attribute of an element. It is a value, so a paint of a large page
    /// makes no object for each attribute it walks.
    /// </summary>
    public readonly struct AttributeEntry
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

        // What is open: an element, or a child component waiting for its parameters.
        private readonly Stack<object> _open = new();

        // The key for the next root component, set before the component opens.
        private string? _nextKey;

        public IReadOnlyList<RenderNode> Root => _root;

        public void OpenElement(int sequence, string elementName)
        {
            var element = new ElementNode(elementName);
            Add(element);
            _open.Push(element);
        }

        public void CloseElement() => _open.Pop();

        public void OpenComponent<TComponent>(int sequence)
            where TComponent : ComponentBase, new()
        {
            var component = new ComponentNode(sequence, typeof(TComponent), () => new TComponent(), SetParameter<TComponent>);
            if (_open.Count == 0 && _nextKey is not null)
            {
                component.Key = _nextKey;
                _nextKey = null;
            }

            Add(component);
            _open.Push(component);
        }

        private static void SetParameter<TComponent>(ComponentBase instance, string name, object? value)
            where TComponent : ComponentBase
        {
            var set = ComponentSetter<TComponent>.Set;
            if (set is null)
            {
                ComponentParameters.Missing(instance, name);
                return;
            }

            set(instance, name, value);
        }

        public void CloseComponent() => _open.Pop();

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

        // A nullable MarkupString arrives here boxed, so the check is needed: an
        // icon passed as MarkupString? must reach the page as markup, not as text.
        public void AddContent(int sequence, object? value)
        {
            if (value is MarkupString markup)
            {
                AddMarkupContent(sequence, markup.Value);
                return;
            }

            AddText(Convert.ToString(value, CultureInfo.InvariantCulture));
        }

        public void AddContent(int sequence, string? value) => AddText(value);

        /// <summary>A value a component means as markup, as an icon's SVG.</summary>
        public void AddContent(int sequence, MarkupString markup) => AddMarkupContent(sequence, markup.Value);

        public void AddMarkupContent(int sequence, string? markup)
        {
            if (!string.IsNullOrEmpty(markup)) Add(new MarkupNode(markup));
        }

        public void AddComponentParameter(int sequence, string name, object? value) => Set(name, value);

        /// <summary>@ref on a child component: the renderer hands the instance to this action.</summary>
        public void AddComponentReferenceCapture(int sequence, Action<object> capture)
        {
            if (_open.Count == 0) return;
            if (_open.Peek() is ComponentNode component) component.Capture = capture;
        }

        /// <summary>@ref on an element: the renderer hands its DOM node to this action.</summary>
        public void AddElementReferenceCapture(int sequence, Action<ElementReference> capture)
        {
            if (_open.Count == 0) return;
            if (_open.Peek() is ElementNode element) element.Capture = capture;
        }

        /// <summary>@bind asks the page to follow the value attribute after a change.</summary>
        public void SetUpdatesAttributeName(string name)
        {
        }

        public void SetKey(object? value)
        {
            var key = Convert.ToString(value, CultureInfo.InvariantCulture);
            if (_open.Count == 0)
            {
                _nextKey = key;
                return;
            }

            if (_open.Peek() is ElementNode element) element.Key = key;
            else if (_open.Peek() is ComponentNode component) component.Key = key;
        }

        private void Add(RenderNode node)
        {
            if (_open.Count == 0)
            {
                if (node is not ComponentNode) _nextKey = null;
                _root.Add(node);
                return;
            }

            if (_open.Peek() is ElementNode element) element.Children.Add(node);
        }

        private void AddText(string? text)
        {
            if (string.IsNullOrEmpty(text)) return;
            Add(new TextNode(text));
        }

        private void Set(string name, object? value)
        {
            if (_open.Count == 0) return;

            // An open child component takes a parameter; an open element takes an attribute.
            if (_open.Peek() is ComponentNode component)
            {
                component.Parameters.Add(new KeyValuePair<string, object?>(name, value));
                return;
            }

            if (_open.Peek() is ElementNode element) element.Attributes.Add(new AttributeEntry(name, value));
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

        /// <summary>
        /// What @bind-Value on a component calls: the page's setter as the event
        /// callback of the value, so a field binds to a property of a model.
        /// </summary>
        public static EventCallback<T> CreateInferredEventCallback<T>(object receiver, Action<T> callback, T value) =>
            new(receiver, callback);

        public static void SetKey(object? obj, object? key)
        {
        }
    }
}

namespace MaterialWasm
{
    /// <summary>Reads the DOM node behind an element reference.</summary>
    public static class ElementReferenceNodeExtensions
    {
        public static DomNode Node(this Microsoft.AspNetCore.Components.ElementReference element) => element.Node;
    }
}
