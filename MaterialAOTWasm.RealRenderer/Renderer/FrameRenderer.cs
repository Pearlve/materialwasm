using System;
using System.Collections.Generic;
using System.Globalization;
using System.Threading.Tasks;
using MaterialWasm;
using Microsoft.AspNetCore.Components;
using Microsoft.AspNetCore.Components.RenderTree;
using Microsoft.AspNetCore.Components.Web;
using Microsoft.Extensions.Logging.Abstractions;

namespace MaterialWasm.Real;

/// <summary>
/// A renderer on the real <see cref="Renderer"/>. The real component model runs
/// the lifecycle and gives a batch of edits; this class applies those edits to
/// the page, so one paint touches only the places that changed.
///
/// It runs behind the current path. The .razor site switches to it when its
/// tests pass for the whole page.
/// </summary>
public sealed class FrameRenderer : Renderer
{
    private readonly DomNode _host;
    private readonly IComponent _page;
    private readonly InlineDispatcher _dispatcher = new();

    // The places at the top of the page, and the places of the parents that the
    // edits of one diff step into.
    private readonly List<Slot> _slots = new();
    private readonly List<Level> _levels = new();
    private readonly List<int> _moves = new();

    // The place of every control on the page, by its id. A control keeps no node
    // of its own: its frames go where the control sits, so the page holds no
    // wrapper element around them.
    private readonly Dictionary<int, Place> _components = new();

    private int _pageId;
    private bool _mounted;

    /// <summary>
    /// The arguments of an event of a type that the page owns, which this renderer
    /// cannot name.
    /// </summary>
    private readonly Func<Type, string, Dictionary<string, string>, EventArgs?>? _extra;

    public FrameRenderer(IComponent page, DomNode host, Func<Type, string, Dictionary<string, string>, EventArgs?>? extra = null)
        : base(NoServices.Instance, NullLoggerFactory.Instance)
    {
        _page = page;
        _host = host;
        _extra = extra;
    }

    /// <summary>
    /// The page of this build is one thread, so work runs where it is asked for.
    /// A queued dispatcher would never run: nothing pumps its queue.
    /// </summary>
    public override Dispatcher Dispatcher => _dispatcher;

    /// <summary>Puts the page under a selector and makes its first paint.</summary>
    public void Mount(string selector)
    {
        if (_mounted) throw new InvalidOperationException("The page is already on screen.");

        _mounted = true;
        Dom.Mount(selector, _host);

        _pageId = AssignRootComponentId(_page);

        // The first render runs through the same queue as every later one.
        _ = _dispatcher.InvokeAsync(() => RenderRootComponentAsync(_pageId));
    }

    /// <summary>Takes the page off the screen and lets its controls go.</summary>
    public void Unmount()
    {
        if (!_mounted) return;

        _mounted = false;
        foreach (var slot in _slots) Drop(slot);
        _slots.Clear();
        _components.Clear();
        Dom.Remove(_host.Handle);
    }

    protected override void HandleException(Exception error) => Dom.Error("[page] " + error);



    protected override Task UpdateDisplayAsync(in RenderBatch batch)
    {
        if (!_mounted) return Task.CompletedTask;

        var components = batch.UpdatedComponents;
        for (var i = 0; i < components.Count; i++)
        {
            var diff = components.Array[i];

            if (diff.ComponentId == _pageId)
            {
                Apply(batch, diff, new Level(_host, _slots));
                continue;
            }

            // A control has a place when its frame came in an edit of this batch,
            // or in a paint before this one.
            if (_components.TryGetValue(diff.ComponentId, out var place))
            {
                Apply(batch, diff, new Level(place.Parent, place.Slot.Children, place.Slot));
            }
        }

        return Task.CompletedTask;
    }

    protected override void Dispose(bool disposing)
    {
        if (disposing) Unmount();
        base.Dispose(disposing);
    }

    /// <summary>
    /// Applies one diff. The edits come in the order of a walk of the tree, so
    /// StepIn and StepOut name the parent that the next edit works in, and every
    /// other edit names one place under it.
    /// </summary>
    private void Apply(in RenderBatch batch, RenderTreeDiff diff, Level root)
    {
        _levels.Clear();
        _levels.Add(root);

        var references = batch.ReferenceFrames;
        var edits = diff.Edits;

        for (var i = 0; i < edits.Count; i++)
        {
            // The edits of a diff are a part of the batch's buffer, so read them
            // through the segment and not from the start of the buffer.
            var edit = edits[i];
            var here = _levels[_levels.Count - 1];

            switch (edit.Type)
            {
                case RenderTreeEditType.PrependFrame:
                    Insert(here, edit.SiblingIndex, references, edit.ReferenceFrameIndex);
                    break;

                case RenderTreeEditType.RemoveFrame:
                    Remove(here, edit.SiblingIndex);
                    break;

                case RenderTreeEditType.UpdateText:
                    SetText(here, edit.SiblingIndex, references.Array[edit.ReferenceFrameIndex].TextContent);
                    break;

                case RenderTreeEditType.UpdateMarkup:
                    SetMarkup(here, edit.SiblingIndex, references.Array[edit.ReferenceFrameIndex].MarkupContent);
                    break;

                case RenderTreeEditType.SetAttribute:
                {
                    var attribute = references.Array[edit.ReferenceFrameIndex];
                    Set(Child(here, edit.SiblingIndex), attribute.AttributeName, attribute.AttributeValue,
                        attribute.AttributeEventHandlerId);
                    break;
                }

                case RenderTreeEditType.RemoveAttribute:
                    Unset(Child(here, edit.SiblingIndex), edit.RemovedAttributeName ?? string.Empty);
                    break;

                case RenderTreeEditType.StepIn:
                {
                    // A control has no node of its own, so a step into it works in
                    // the node of the parent it sits in.
                    var child = Child(here, edit.SiblingIndex);
                    _levels.Add(new Level(child.Dom ?? here.Parent, child.Children));
                    break;
                }

                case RenderTreeEditType.StepOut:
                    if (_levels.Count > 1) _levels.RemoveAt(_levels.Count - 1);
                    break;

                case RenderTreeEditType.PermutationListEntry:
                {
                    // The entries move places at the same time, so read the whole
                    // list before any node goes to a new index.
                    _moves.Clear();
                    while (i < edits.Count && edits[i].Type == RenderTreeEditType.PermutationListEntry)
                    {
                        _moves.Add(edits[i].SiblingIndex);
                        _moves.Add(edits[i].MoveToSiblingIndex);
                        i++;
                    }

                    Permute(here, _moves);
                    continue;
                }

                default:
                    // PermutationListEnd carries no work of its own.
                    break;
            }
        }
    }

    /// <summary>Puts the new frames of one place on the page, at one index.</summary>
    private void Insert(Level here, int index, ArrayRange<RenderTreeFrame> frames, int start)
    {
        // The anchor comes first: a place that is not there yet cannot be one.
        var anchor = Anchor(here, index);

        // A region keeps no node and takes no place of its own, so one set of
        // frames may make more than one place.
        var added = Build(frames, start, here.Parent, here.Slots, index);

        for (var i = 0; i < added; i++) Attach(here.Parent, here.Slots[index + i], anchor);
    }

    /// <summary>
    /// Makes the places of the frames from one index, in order, and puts them in
    /// the list from one position. Returns how many places it added, because a
    /// region may make more than one.
    /// </summary>
    private int Build(ArrayRange<RenderTreeFrame> frames, int start, DomNode parent, List<Slot> into, int at)
    {
        var frame = frames.Array[start];

        switch (frame.FrameType)
        {
            case RenderTreeFrameType.Element:
            {
                var slot = new Slot(Dom.Create(frame.ElementName)) { Siblings = into };
                var end = start + frame.ElementSubtreeLength;
                var i = start + 1;

                while (i < end && frames.Array[i].FrameType == RenderTreeFrameType.Attribute)
                {
                    var attribute = frames.Array[i];
                    Set(slot, attribute.AttributeName, attribute.AttributeValue, attribute.AttributeEventHandlerId);
                    i++;
                }

                var first = slot.Children.Count;
                while (i < end)
                {
                    Build(frames, i, slot.Dom!, slot.Children, slot.Children.Count);
                    i += Length(frames.Array[i]);
                }

                for (var k = first; k < slot.Children.Count; k++) Attach(slot.Dom!, slot.Children[k], null);

                // A select takes its value only after its options exist. The value
                // went in before them, so it goes in again now.
                if (frame.ElementName == "select" && slot.Attributes.TryGetValue("value", out var chosen))
                    Dom.SetAttribute(slot.Dom.Handle, "value", chosen);

                into.Insert(at, slot);
                return 1;
            }

            case RenderTreeFrameType.Component:
            {
                // The frames of the control come in its own diff, which follows
                // this one in the batch. This place holds them.
                var slot = new Slot(null) { ComponentId = frame.ComponentId, Siblings = into };
                if (frame.ComponentId > 0) _components[frame.ComponentId] = new Place(parent, slot);
                into.Insert(at, slot);
                return 1;
            }

            case RenderTreeFrameType.Region:
            {
                // The frames of a region, such as the markup a page passes into
                // a control, keep no node of their own: they are the places of
                // the parent, one after another. The edits of a later paint name
                // them in that order too.
                var end = start + frame.RegionSubtreeLength;
                var i = start + 1;
                var added = 0;
                while (i < end)
                {
                    added += Build(frames, i, parent, into, at + added);
                    i += Length(frames.Array[i]);
                }

                return added;
            }

            case RenderTreeFrameType.Text:
            {
                var dom = Dom.Span(string.Empty);
                Dom.SetText(dom.Handle, frame.TextContent);
                into.Insert(at, new Slot(dom) { Text = frame.TextContent, Siblings = into });
                return 1;
            }

            case RenderTreeFrameType.Markup:
            {
                var dom = Dom.Create("span");
                Dom.SetHtml(dom.Handle, frame.MarkupContent);
                into.Insert(at, new Slot(dom) { Markup = frame.MarkupContent, Siblings = into });
                return 1;
            }

            case RenderTreeFrameType.ElementReferenceCapture:
            {
                if (frame.ElementReferenceCaptureId is { } id) ElementReferenceNodeExtensions.Set(id, parent);
                return 0;
            }

            default:
                return 0;
        }
    }

    /// <summary>How many frames one frame and the frames under it take.</summary>
    private static int Length(RenderTreeFrame frame)
    {
        return frame.FrameType switch
        {
            RenderTreeFrameType.Element => frame.ElementSubtreeLength,
            RenderTreeFrameType.Component => frame.ComponentSubtreeLength,
            RenderTreeFrameType.Region => frame.RegionSubtreeLength,
            _ => 1,
        };
    }

    /// <summary>Takes one place and its nodes off the page.</summary>
    private void Remove(Level here, int index)
    {
        var slot = here.Slots[index];
        Drop(slot);
        here.Slots.RemoveAt(index);
    }

    /// <summary>
    /// Puts the places of one parent in the order of the batch. A pair holds the
    /// index a place has, then the index it takes; a place that no pair names
    /// keeps its place in the order of the others.
    /// </summary>
    private void Permute(Level here, List<int> moves)
    {
        var slots = here.Slots;
        var next = new Slot[slots.Count];
        var used = new bool[slots.Count];

        for (var i = 0; i < moves.Count; i += 2)
        {
            next[moves[i + 1]] = slots[moves[i]];
            used[moves[i]] = true;
        }

        var cursor = 0;
        for (var i = 0; i < next.Length; i++)
        {
            if (next[i] is not null) continue;

            while (used[cursor]) cursor++;
            next[i] = slots[cursor];
            used[cursor] = true;
        }

        // Walk back, so each node goes before the one that follows it for good.
        DomNode? anchor = null;
        for (var i = next.Length - 1; i >= 0; i--)
        {
            var slot = next[i];
            if (!ReferenceEquals(slot, slots[i])) Attach(here.Parent, slot, anchor);

            anchor = First(slot) ?? anchor;
        }

        for (var i = 0; i < next.Length; i++) slots[i] = next[i];
    }

    private static void SetText(Level here, int index, string text)
    {
        var slot = Child(here, index);
        if (slot.Dom is null || slot.Text == text) return;

        slot.Text = text;
        Dom.SetText(slot.Dom.Handle, text);
    }

    private static void SetMarkup(Level here, int index, string markup)
    {
        var slot = Child(here, index);
        if (slot.Dom is null || slot.Markup == markup) return;

        slot.Markup = markup;
        Dom.SetHtml(slot.Dom.Handle, markup);
    }

    /// <summary>Puts one attribute on the page, or takes it off when it has no value.</summary>
    private void Set(Slot slot, string name, object? value, ulong handlerId)
    {
        // A control keeps no node, so it has no attribute to set. Its parameters
        // are the work of the component model.
        if (slot.Dom is null) return;

        // An event handler is kept, and run when the event comes. The page keeps
        // the handler under an id of its own, which works for every shape of
        // handler: a plain delegate, a callback, and a callback with an argument.
        if (IsHandler(value))
        {
            if (handlerId > 0) slot.Handlers[name] = new Handler(handlerId, ArgumentsType(value!, name));
            Listen(slot, name);
            return;
        }

        var text = Value(value);
        if (text is null)
        {
            Unset(slot, name);
            return;
        }

        if (slot.Attributes.TryGetValue(name, out var was) && was == text) return;

        slot.Attributes[name] = text;
        Dom.SetAttribute(slot.Dom.Handle, name, text);
    }

    /// <summary>Takes one attribute, and its listener, off the page.</summary>
    private static void Unset(Slot slot, string name)
    {
        if (slot.Dom is not null && slot.Attributes.Remove(name)) Dom.RemoveAttribute(slot.Dom.Handle, name);

        slot.Handlers.Remove(name);
        if (slot.Listeners.Remove(name, out var listener)) listener.Dispose();
    }

    /// <summary>
    /// Keeps the handler of one name, and listens once for it. The listener reads
    /// the handler of the latest paint when it fires.
    /// </summary>
    private void Listen(Slot slot, string attributeName)
    {
        if (slot.Dom is null || slot.Listeners.ContainsKey(attributeName)) return;

        // Razor names the attribute "onclick"; the page listens to "click".
        var eventName = attributeName.StartsWith("on", StringComparison.Ordinal)
            ? attributeName.Substring(2)
            : attributeName;

        slot.Listeners[attributeName] =
            Dom.OnEventData(slot.Dom.Handle, eventName, data => Fire(slot, attributeName, data));
    }

    /// <summary>
    /// Runs the handler of one name as a real event, through the page's own
    /// dispatch: it knows which component the handler belongs to, so that
    /// component paints again after the handler runs. The arguments of the event
    /// come from the fields that the page sent.
    /// </summary>
    private void Fire(Slot slot, string attributeName, string data)
    {
        if (!slot.Handlers.TryGetValue(attributeName, out var handler)) return;

        // Razor names the attribute "onclick"; the event is "click".
        var eventName = attributeName.StartsWith("on", StringComparison.Ordinal)
            ? attributeName.Substring(2)
            : attributeName;

        var args = Arguments(handler.Args, data);

        // The page may know a fuller set of arguments, for an event of its own or
        // for one whose arguments this renderer fills with nothing.
        if (args is null || ReferenceEquals(args, EventArgs.Empty))
            args = _extra?.Invoke(handler.Args!, eventName, Fields(data)) ?? args;

        // A null reports an event that has no arguments, which a class takes. A
        // value type would throw on the cast, so that event gives nothing, and
        // the paint of the page is not lost.
        if (args is null && handler.Args is { IsValueType: true }) return;

        _ = DispatchEventAsync(handler.Id, fieldInfo: null, eventArgs: args);
    }

    /// <summary>The type of the arguments that one handler takes.</summary>
    private static Type? ArgumentsType(object value, string name)
    {
        var type = value.GetType();

        // A .razor page hands its handler over as EventCallback<T>, where T is the
        // type of the arguments that the handler takes.
        if (type.IsGenericType && type.GetGenericTypeDefinition() == typeof(EventCallback<>))
            return type.GetGenericArguments()[0];

        if (value is MulticastDelegate action)
        {
            var parameters = action.Method.GetParameters();
            return parameters.Length == 1 ? parameters[0].ParameterType : typeof(EventArgs);
        }

        // A plain EventCallback and a binder from @bind keep their arguments to
        // themselves, so the name of the event says what they take.
        return name switch
        {
            "onclick" or "ondblclick" or "onmousedown" or "onmouseup" or "onmousemove"
                or "onmouseover" or "onmouseout" or "onmouseenter" or "onmouseleave"
                or "oncontextmenu" => typeof(MouseEventArgs),
            "onkeydown" or "onkeyup" or "onkeypress" => typeof(KeyboardEventArgs),
            "onwheel" => typeof(WheelEventArgs),
            "onchange" or "oninput" => typeof(ChangeEventArgs),
            "onfocus" or "onblur" => typeof(FocusEventArgs),
            _ => typeof(EventArgs),
        };
    }

    /// <summary>
    /// The arguments of one event, from the fields that the page sent. A type that
    /// this renderer does not fill gives no arguments.
    /// </summary>
    private static EventArgs? Arguments(Type? type, string data)
    {
        if (type is null || type == typeof(EventArgs)) return EventArgs.Empty;

        var fields = Fields(data);

        // A click carries where it happened.
        if (type == typeof(MouseEventArgs))
        {
            return new MouseEventArgs
            {
                ClientX = Whole(fields, "clientX"),
                ClientY = Whole(fields, "clientY"),
            };
        }

        // A key event carries the key, and the keys that were held.
        if (type == typeof(KeyboardEventArgs))
        {
            return new KeyboardEventArgs
            {
                Key = Text(fields, "key"),
                Code = Text(fields, "code"),
                Repeat = Flag(fields, "repeat"),
                CtrlKey = Flag(fields, "ctrlKey"),
                ShiftKey = Flag(fields, "shiftKey"),
                AltKey = Flag(fields, "altKey"),
                MetaKey = Flag(fields, "metaKey"),
            };
        }

        if (type == typeof(WheelEventArgs))
        {
            return new WheelEventArgs
            {
                DeltaX = Part(fields, "deltaX"),
                DeltaY = Part(fields, "deltaY"),
            };
        }

        // A box that changes carries the value it holds now. A check gives a
        // bool, as Blazor gives one, and every other box gives its text.
        if (type == typeof(ChangeEventArgs))
        {
            object value = Text(fields, "field") == "checkbox"
                ? string.Equals(Text(fields, "value"), "true", StringComparison.Ordinal)
                : Text(fields, "value");

            return new ChangeEventArgs { Value = value };
        }

        if (type == typeof(FocusEventArgs)) return new FocusEventArgs();

        return null;
    }

    /// <summary>The fields of one event, by name.</summary>
    private static Dictionary<string, string> Fields(string data)
    {
        var fields = new Dictionary<string, string>(StringComparer.Ordinal);

        var start = 0;
        while (start < data.Length)
        {
            var end = data.IndexOf('\n', start);
            if (end < 0) end = data.Length;

            var line = data.Substring(start, end - start);
            var split = line.IndexOf('=');
            if (split > 0) fields[line.Substring(0, split)] = line.Substring(split + 1);

            start = end + 1;
        }

        return fields;
    }

    private static string Text(Dictionary<string, string> fields, string name) =>
        fields.TryGetValue(name, out var value) ? value : string.Empty;

    private static bool Flag(Dictionary<string, string> fields, string name) =>
        Text(fields, name) == "1";

    private static long Whole(Dictionary<string, string> fields, string name) =>
        long.TryParse(Text(fields, name), NumberStyles.Integer, CultureInfo.InvariantCulture, out var value)
            ? value
            : 0;

    private static double Part(Dictionary<string, string> fields, string name) =>
        double.TryParse(Text(fields, name), NumberStyles.Float, CultureInfo.InvariantCulture, out var value)
            ? value
            : 0;

    /// <summary>Takes one node and its children off the page, and stops their listeners.</summary>
    private void Drop(Slot slot)
    {
        foreach (var child in slot.Children) Drop(child);
        slot.Children.Clear();

        foreach (var listener in slot.Listeners.Values) listener.Dispose();
        slot.Listeners.Clear();

        if (slot.ComponentId > 0) _components.Remove(slot.ComponentId);
        if (slot.Dom is not null) Dom.Remove(slot.Dom.Handle);
    }

    /// <summary>
    /// Puts every node of one place in a parent, before an anchor or at the end.
    /// A control adds no node of its own, so its places go in one after another.
    /// </summary>
    private static void Attach(DomNode parent, Slot slot, DomNode? anchor)
    {
        foreach (var node in Nodes(slot))
        {
            if (anchor is null) Dom.Append(parent.Handle, node.Handle);
            else Dom.InsertBefore(parent.Handle, node.Handle, anchor.Handle);
        }
    }

    /// <summary>The nodes of one place, in order. An element holds its own children.</summary>
    private static IEnumerable<DomNode> Nodes(Slot slot)
    {
        if (slot.Dom is not null)
        {
            yield return slot.Dom;
            yield break;
        }

        foreach (var child in slot.Children)
        {
            foreach (var node in Nodes(child)) yield return node;
        }
    }

    /// <summary>The first node of one place, or null for a control with no frames.</summary>
    private static DomNode? First(Slot slot)
    {
        if (slot.Dom is not null) return slot.Dom;

        foreach (var child in slot.Children)
        {
            var node = First(child);
            if (node is not null) return node;
        }

        return null;
    }

    /// <summary>The node that the place at one index must go before, or null.</summary>
    private static DomNode? Anchor(Level here, int index)
    {
        for (var i = index; i < here.Slots.Count; i++)
        {
            var node = First(here.Slots[i]);
            if (node is not null) return node;
        }

        // A control keeps no node of its own, so its content goes before the
        // places that follow the control in the parent, not at the end of it.
        if (here.Owner?.Siblings is not { } siblings) return null;

        var at = siblings.IndexOf(here.Owner);
        if (at < 0) return null;

        for (var i = at + 1; i < siblings.Count; i++)
        {
            var node = First(siblings[i]);
            if (node is not null) return node;
        }

        return null;
    }

    private static Slot Child(Level here, int index) => here.Slots[index];

    /// <summary>True for an attribute that carries an event handler of any shape.</summary>
    private static bool IsHandler(object? value)
    {
        if (value is MulticastDelegate || value is EventCallback) return true;

        // A .razor page hands its handler over as EventCallback<T>, which is a
        // different type from EventCallback and carries the event arguments.
        return value is not null && value.GetType().IsGenericType
            && value.GetType().GetGenericTypeDefinition() == typeof(EventCallback<>);
    }

    private static string? Value(object? value)
    {
        return value switch
        {
            null => null,
            bool flag => flag ? "true" : null,
            string literal => literal,
            _ => Convert.ToString(value, System.Globalization.CultureInfo.InvariantCulture),
        };
    }

    /// <summary>One parent of the batch, and the places under it.</summary>
    private readonly struct Level
    {
        public Level(DomNode parent, List<Slot> slots, Slot? owner = null)
        {
            Parent = parent;
            Slots = slots;
            Owner = owner;
        }

        public DomNode Parent { get; }

        public List<Slot> Slots { get; }

        /// <summary>The place of a control, or null when this level is not one.</summary>
        public Slot? Owner { get; }
    }

    /// <summary>One event handler: the id the model gave it, and the type of the arguments it takes.</summary>
    private readonly struct Handler
    {
        public Handler(ulong id, Type? args)
        {
            Id = id;
            Args = args;
        }

        public ulong Id { get; }

        public Type? Args { get; }
    }

    /// <summary>The node of one control, and the node it sits in.</summary>
    private readonly struct Place
    {
        public Place(DomNode parent, Slot slot)
        {
            Parent = parent;
            Slot = slot;
        }

        public DomNode Parent { get; }

        public Slot Slot { get; }
    }

    /// <summary>What the page holds for one place in the frames.</summary>
    private sealed class Slot
    {
        public Slot(DomNode? dom) => Dom = dom;

        /// <summary>The node of this place, or null for a control.</summary>
        public DomNode? Dom { get; }

        /// <summary>The id of the control, or 0 for a place that is not a control.</summary>
        public int ComponentId;

        public string? Text;
        public string? Markup;

        /// <summary>The list of places this one sits in, which it never leaves.</summary>
        public List<Slot>? Siblings;

        public Dictionary<string, string> Attributes { get; } = new(StringComparer.Ordinal);
        public Dictionary<string, Handler> Handlers { get; } = new(StringComparer.Ordinal);
        public Dictionary<string, Subscription> Listeners { get; } = new(StringComparer.Ordinal);
        public List<Slot> Children { get; } = new();
    }

    /// <summary>The page asks this renderer for no service.</summary>
    private sealed class NoServices : IServiceProvider
    {
        public static readonly NoServices Instance = new();

        public object? GetService(Type serviceType) => null;
    }

    /// <summary>A dispatcher that runs its work where it is asked for.</summary>
    private sealed class InlineDispatcher : Dispatcher
    {
        public override bool CheckAccess() => true;

        public override Task InvokeAsync(Action work)
        {
            work();
            return Task.CompletedTask;
        }

        public override Task InvokeAsync(Func<Task> work) => work();

        public override Task<TResult> InvokeAsync<TResult>(Func<TResult> work) => Task.FromResult(work());

        public override Task<TResult> InvokeAsync<TResult>(Func<Task<TResult>> work) => work();
    }
}
