using System;

namespace MaterialWasm;

/// <summary>
/// Connects a field to its error text with an id and a polite live region. A
/// reader hears the message when it appears and the field names it through
/// aria-describedby.
/// </summary>
internal static class ErrorSupport
{
    private static int _next;

    public static string? Prepare(DomNode support, string? message)
    {
        if (message is null) return null;

        var id = "md-error-" + Numbers.Digits(++_next);
        support.Id(id).Aria("live", "polite");
        return id;
    }

    public static void Bind(DomNode? control, string? id)
    {
        if (control is null) return;
        if (id is null) control.RemoveAttr("aria-describedby");
        else control.Aria("describedby", id);
    }

    public static void Attach(string? message, DomNode support, params DomNode[] controls)
    {
        var id = Prepare(support, message);
        foreach (var control in controls) Bind(control, id);
    }

    public static void Link(DomNode control, DomNode support, string? message) =>
        Attach(message, support, control);

    public static void Clear(DomNode? support, params DomNode[] controls)
    {
        foreach (var control in controls) control.RemoveAttr("aria-describedby");
        if (support is null) return;
        support.RemoveAttr("aria-live");
        support.RemoveAttr("id");
    }
}
