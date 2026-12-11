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
    // in Components, the mouse arguments in Components.Web.
    public class ChangeEventArgs : EventArgs
    {
        public object? Value { get; set; }
    }
}

namespace Microsoft.AspNetCore.Components.Web
{
    public class MouseEventArgs : EventArgs
    {
        public long ClientX { get; set; }

        public long ClientY { get; set; }
    }
}

namespace Microsoft.AspNetCore.Components.Web
{
    [EventHandler("onclick", typeof(MouseEventArgs), true, true)]
    [EventHandler("oninput", typeof(ChangeEventArgs), true, true)]
    [EventHandler("onchange", typeof(ChangeEventArgs), true, true)]
    public static class EventHandlers
    {
    }
}
