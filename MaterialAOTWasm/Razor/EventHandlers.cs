using System;

// This file is compiled into an assembly named Microsoft.AspNetCore.Components.Web.
// The Razor compiler finds the `onclick` names only when that assembly declares
// them, so the attribute and the event argument types live here, with the names.

namespace Microsoft.AspNetCore.Components
{
    [AttributeUsage(AttributeTargets.Class, AllowMultiple = true)]
    public sealed class EventHandlerAttribute : Attribute
    {
        public EventHandlerAttribute(string attributeName, Type eventArgsType)
            : this(attributeName, eventArgsType, false, false)
        {
        }

        public EventHandlerAttribute(string attributeName, Type eventArgsType, bool enableStopPropagation, bool enablePreventDefault)
        {
            AttributeName = attributeName;
            EventArgsType = eventArgsType;
            EnableStopPropagation = enableStopPropagation;
            EnablePreventDefault = enablePreventDefault;
        }

        public string AttributeName { get; }

        public Type EventArgsType { get; }

        public bool EnableStopPropagation { get; }

        public bool EnablePreventDefault { get; }
    }
}

namespace Microsoft.AspNetCore.Components
{
    // The Razor compiler names these namespaces when it writes a handler call,
    // and it names each type where ASP.NET Core has it: the change arguments
    // in Components, the rest in Components.Web.
    public class ChangeEventArgs : EventArgs
    {
        public object? Value { get; set; }
    }

    /// <summary>
    /// The toggle event of a details element. The browser has changed the element
    /// already, so the event carries the state it has now.
    /// </summary>
    public class ToggleEventArgs : EventArgs
    {
        public bool Open { get; set; }
    }
}

namespace Microsoft.AspNetCore.Components.Web
{
    [EventHandler("onclick", typeof(MouseEventArgs), true, true)]
    [EventHandler("ondblclick", typeof(MouseEventArgs), true, true)]
    [EventHandler("oncontextmenu", typeof(MouseEventArgs), true, true)]
    [EventHandler("onmousemove", typeof(MouseEventArgs), true, true)]
    [EventHandler("onmouseenter", typeof(MouseEventArgs), true, true)]
    [EventHandler("onmouseleave", typeof(MouseEventArgs), true, true)]
    [EventHandler("oninput", typeof(ChangeEventArgs), true, true)]
    [EventHandler("onchange", typeof(ChangeEventArgs), true, true)]
    [EventHandler("onkeydown", typeof(KeyboardEventArgs), true, true)]
    [EventHandler("onkeyup", typeof(KeyboardEventArgs), true, true)]
    [EventHandler("onkeypress", typeof(KeyboardEventArgs), true, true)]
    [EventHandler("onfocus", typeof(FocusEventArgs), true, true)]
    [EventHandler("onblur", typeof(FocusEventArgs), true, true)]
    [EventHandler("onsubmit", typeof(EventArgs), true, true)]
    [EventHandler("onclose", typeof(EventArgs), true, true)]
    [EventHandler("ontoggle", typeof(EventArgs), true, true)]
    [EventHandler("onscroll", typeof(EventArgs), true, true)]
    [EventHandler("onwheel", typeof(WheelEventArgs), true, true)]
    public static class EventHandlers
    {
    }

    public class MouseEventArgs : EventArgs
    {
        public long ClientX { get; set; }

        public long ClientY { get; set; }
    }

    public class KeyboardEventArgs : EventArgs
    {
        public string Key { get; set; } = string.Empty;

        public string Code { get; set; } = string.Empty;

        public bool Repeat { get; set; }

        public bool CtrlKey { get; set; }

        public bool ShiftKey { get; set; }

        public bool AltKey { get; set; }

        public bool MetaKey { get; set; }
    }

    public class FocusEventArgs : EventArgs
    {
    }

    public class WheelEventArgs : EventArgs
    {
        public double DeltaX { get; set; }

        public double DeltaY { get; set; }
    }

    /// <summary>
    /// A file that comes over a box or lands on it. The browser keeps the files,
    /// so the handler reads them from the input, and the event carries no data.
    /// </summary>
    public class DragEventArgs : EventArgs
    {
    }
}
