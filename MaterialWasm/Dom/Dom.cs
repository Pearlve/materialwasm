using System;
using System.Collections.Generic;
using System.Runtime.InteropServices.JavaScript;

namespace MaterialWasm;

/// <summary>
/// A handle to a DOM element. Components expose their <see cref="Root"/> so
/// they can be composed the same way as plain elements.
/// </summary>
public sealed class DomNode : IDisposable
{
    private readonly List<JSSubscription> _subscriptions = new();

    internal JSObject Handle { get; }

    internal DomNode(JSObject handle) => Handle = handle;

    public DomNode Class(string name)
    {
        if (!string.IsNullOrEmpty(name)) Dom.AddClass(Handle, name);
        return this;
    }

    public DomNode RemoveClass(string name)
    {
        if (!string.IsNullOrEmpty(name)) Dom.RemoveClass(Handle, name);
        return this;
    }

    public DomNode ToggleClass(string name, bool on)
    {
        Dom.ToggleClass(Handle, name, on);
        return this;
    }

    public DomNode Id(string id) => SetAttr("id", id);

    public DomNode SetAttr(string name, string? value)
    {
        if (value is null) Dom.RemoveAttribute(Handle, name);
        else Dom.SetAttribute(Handle, name, value);
        return this;
    }

    public DomNode RemoveAttr(string name)
    {
        Dom.RemoveAttribute(Handle, name);
        return this;
    }

    public DomNode Aria(string name, string value) => SetAttr("aria-" + name, value);

    public DomNode Role(string role) => SetAttr("role", role);

    public DomNode SetText(string? text)
    {
        Dom.SetText(Handle, text ?? string.Empty);
        return this;
    }

    /// <summary>Sets trusted markup, such as inline SVG icons.</summary>
    public DomNode SetHtml(string html)
    {
        Dom.SetHtml(Handle, html);
        return this;
    }

    public DomNode Style(string property, string value)
    {
        Dom.SetStyle(Handle, property, value);
        return this;
    }

    public DomNode Add(DomNode child)
    {
        Dom.Append(Handle, child.Handle);
        return this;
    }

    public DomNode Add(params DomNode[] children)
    {
        foreach (var child in children) Dom.Append(Handle, child.Handle);
        return this;
    }

    public DomNode Add(string text) => Add(Dom.Span(string.Empty, text));

    /// <summary>Inserts a child before the current first child.</summary>
    public DomNode Prepend(DomNode child)
    {
        Dom.Prepend(Handle, child.Handle);
        return this;
    }

    /// <summary>Removes the element from the document.</summary>
    public DomNode Remove()
    {
        Dom.Remove(Handle);
        return this;
    }

    public DomNode On(string eventName, Action handler)
    {
        _subscriptions.Add(Dom.OnEvent(Handle, eventName, handler));
        return this;
    }

    public DomNode OnValue(string eventName, Action<string> handler)
    {
        _subscriptions.Add(Dom.OnValue(Handle, eventName, handler));
        return this;
    }

    public DomNode OnChecked(string eventName, Action<bool> handler)
    {
        _subscriptions.Add(Dom.OnChecked(Handle, eventName, handler));
        return this;
    }

    public DomNode OnSubmit(Action handler)
    {
        _subscriptions.Add(Dom.OnSubmit(Handle, handler));
        return this;
    }

    public DomNode OnEnter(Action handler)
    {
        _subscriptions.Add(Dom.OnEnter(Handle, handler));
        return this;
    }

    /// <summary>Runs a handler with the key name for every keydown event.</summary>
    public DomNode OnKey(Action<string> handler)
    {
        _subscriptions.Add(Dom.OnKey(Handle, handler));
        return this;
    }

    public bool HasClass(string name) => Dom.HasClass(Handle, name);

    public string Value
    {
        get => Dom.GetValue(Handle);
        set => Dom.SetValue(Handle, value);
    }

    public bool Checked
    {
        get => Dom.GetChecked(Handle);
        set => Dom.SetChecked(Handle, value);
    }

    public DomNode SetDisabled(bool disabled)
    {
        Dom.SetDisabled(Handle, disabled);
        if (disabled) Aria("disabled", "true");
        else RemoveAttr("aria-disabled");
        return this;
    }

    public DomNode Focus()
    {
        Dom.Focus(Handle);
        return this;
    }

    public DomNode ScrollIntoView()
    {
        Dom.ScrollIntoView(Handle);
        return this;
    }

    public DomNode WithTooltip(string text)
    {
        Class("md-tooltip");
        return SetAttr("data-tooltip", text);
    }

    public void Dispose()
    {
        foreach (var subscription in _subscriptions) subscription.Dispose();
        _subscriptions.Clear();
    }
}

/// <summary>The JavaScript-backed DOM primitives every component is built on.</summary>
public static partial class Dom
{
    private const string Module = "material.dom";

    [JSImport("create", Module)]
    private static extern JSObject CreateElement(string tag, string className);

    [JSImport("setText", Module)]
    private static extern void JS_SetText(JSObject element, string text);

    [JSImport("setHtml", Module)]
    private static extern void JS_SetHtml(JSObject element, string html);

    [JSImport("setAttr", Module)]
    private static extern void JS_SetAttribute(JSObject element, string name, string value);

    [JSImport("removeAttr", Module)]
    private static extern void JS_RemoveAttribute(JSObject element, string name);

    [JSImport("addClass", Module)]
    private static extern void JS_AddClass(JSObject element, string name);

    [JSImport("removeClass", Module)]
    private static extern void JS_RemoveClass(JSObject element, string name);

    [JSImport("toggleClass", Module)]
    private static extern void JS_ToggleClass(JSObject element, string name, bool on);

    [JSImport("hasClass", Module)]
    private static extern bool JS_HasClass(JSObject element, string name);

    [JSImport("style", Module)]
    private static extern void JS_SetStyle(JSObject element, string property, string value);

    [JSImport("append", Module)]
    private static extern void JS_Append(JSObject parent, JSObject child);

    [JSImport("prepend", Module)]
    private static extern void JS_Prepend(JSObject parent, JSObject child);

    [JSImport("sortTable", Module)]
    private static extern void JS_SortTable(JSObject table, int column, bool ascending);

    [JSImport("appendToBody", Module)]
    private static extern void JS_AppendToBody(JSObject element);

    [JSImport("mount", Module)]
    private static extern void JS_Mount(string selector, JSObject element);

    [JSImport("remove", Module)]
    private static extern void JS_Remove(JSObject element);

    [JSImport("on", Module)]
    private static extern JSSubscription JS_On(JSObject element, string eventName, Action handler);

    [JSImport("onValue", Module)]
    private static extern JSSubscription JS_OnValue(JSObject element, string eventName, Action<string> handler);

    [JSImport("onChecked", Module)]
    private static extern JSSubscription JS_OnChecked(JSObject element, string eventName, Action<bool> handler);

    [JSImport("onEnter", Module)]
    private static extern JSSubscription JS_OnEnter(JSObject element, Action handler);

    [JSImport("onSubmit", Module)]
    private static extern JSSubscription JS_OnSubmit(JSObject form, Action handler);

    [JSImport("getValue", Module)]
    private static extern string JS_GetValue(JSObject element);

    [JSImport("setValue", Module)]
    private static extern void JS_SetValue(JSObject element, string value);

    [JSImport("getChecked", Module)]
    private static extern bool JS_GetChecked(JSObject element);

    [JSImport("setChecked", Module)]
    private static extern void JS_SetChecked(JSObject element, bool value);

    [JSImport("setDisabled", Module)]
    private static extern void JS_SetDisabled(JSObject element, bool value);

    [JSImport("focus", Module)]
    private static extern void JS_Focus(JSObject element);

    [JSImport("scrollToId", Module)]
    private static extern void JS_ScrollToId(string id);

    [JSImport("scrollIntoView", Module)]
    private static extern void JS_ScrollIntoView(JSObject element);

    [JSImport("setTheme", Module)]
    private static extern void JS_SetTheme(string theme);

    [JSImport("setAccent", Module)]
    private static extern void JS_SetAccent(string accent);

    [JSImport("setDialog", Module)]
    private static extern void JS_SetDialog(JSObject dialog, bool open);

    [JSImport("showSnackbar", Module)]
    private static extern void JS_ShowSnackbar(JSObject element, int milliseconds);

    [JSImport("hideSnackbar", Module)]
    private static extern void JS_HideSnackbar(JSObject element);

    [JSImport("bindMenu", Module)]
    private static extern JSSubscription JS_BindMenu(JSObject trigger, JSObject menu);

    [JSImport("closeMenu", Module)]
    private static extern void JS_CloseMenu(JSObject menu);

    [JSImport("bindContextMenu", Module)]
    private static extern JSSubscription JS_BindContextMenu(JSObject target, JSObject menu);

    [JSImport("onKey", Module)]
    private static extern JSSubscription JS_OnKey(JSObject element, Action<string> handler);

    [JSImport("bindOutside", Module)]
    private static extern JSSubscription JS_BindOutside(JSObject panel, JSObject except);

    [JSImport("fileNames", Module)]
    private static extern string[] JS_FileNames(JSObject input);

    [JSImport("validate", Module)]
    private static extern bool JS_Validate(JSObject form);

    [JSImport("reset", Module)]
    private static extern void JS_Reset(JSObject form);

    [JSImport("scrollTop", Module)]
    private static extern void JS_ScrollTop();

    [JSImport("setTitle", Module)]
    private static extern void JS_SetTitle(string title);

    internal static void AddClass(JSObject element, string name) => JS_AddClass(element, name);

    internal static void RemoveClass(JSObject element, string name) => JS_RemoveClass(element, name);

    internal static void ToggleClass(JSObject element, string name, bool on) => JS_ToggleClass(element, name, on);

    internal static bool HasClass(JSObject element, string name) => JS_HasClass(element, name);

    internal static void SetText(JSObject element, string text) => JS_SetText(element, text);

    internal static void SetHtml(JSObject element, string html) => JS_SetHtml(element, html);

    internal static void SetAttribute(JSObject element, string name, string value) => JS_SetAttribute(element, name, value);

    internal static void RemoveAttribute(JSObject element, string name) => JS_RemoveAttribute(element, name);

    internal static void SetStyle(JSObject element, string property, string value) => JS_SetStyle(element, property, value);

    internal static void Append(JSObject parent, JSObject child) => JS_Append(parent, child);

    internal static void Prepend(JSObject parent, JSObject child) => JS_Prepend(parent, child);

    internal static void SortTable(JSObject table, int column, bool ascending) => JS_SortTable(table, column, ascending);

    internal static void Remove(JSObject element) => JS_Remove(element);

    internal static JSSubscription OnEvent(JSObject element, string eventName, Action handler) => JS_On(element, eventName, handler);

    internal static JSSubscription OnValue(JSObject element, string eventName, Action<string> handler) => JS_OnValue(element, eventName, handler);

    internal static JSSubscription OnChecked(JSObject element, string eventName, Action<bool> handler) => JS_OnChecked(element, eventName, handler);

    internal static JSSubscription OnEnter(JSObject element, Action handler) => JS_OnEnter(element, handler);

    internal static JSSubscription OnSubmit(JSObject form, Action handler) => JS_OnSubmit(form, handler);

    internal static string GetValue(JSObject element) => JS_GetValue(element);

    internal static void SetValue(JSObject element, string value) => JS_SetValue(element, value);

    internal static bool GetChecked(JSObject element) => JS_GetChecked(element);

    internal static void SetChecked(JSObject element, bool value) => JS_SetChecked(element, value);

    internal static void SetDisabled(JSObject element, bool value) => JS_SetDisabled(element, value);

    internal static void Focus(JSObject element) => JS_Focus(element);

    internal static void ScrollIntoView(JSObject element) => JS_ScrollIntoView(element);

    internal static void SetDialog(JSObject dialog, bool open) => JS_SetDialog(dialog, open);

    internal static void ShowSnackbar(JSObject element, int milliseconds) => JS_ShowSnackbar(element, milliseconds);

    internal static void HideSnackbar(JSObject element) => JS_HideSnackbar(element);

    internal static void CloseMenu(JSObject menu) => JS_CloseMenu(menu);

    internal static string[] FileNames(JSObject input) => JS_FileNames(input);

    internal static bool Validate(JSObject form) => JS_Validate(form);

    internal static void Reset(JSObject form) => JS_Reset(form);

    internal static JSSubscription BindMenu(JSObject trigger, JSObject menu) => JS_BindMenu(trigger, menu);

    internal static JSSubscription BindContextMenu(JSObject target, JSObject menu) => JS_BindContextMenu(target, menu);

    internal static JSSubscription OnKey(JSObject element, Action<string> handler) => JS_OnKey(element, handler);

    internal static JSSubscription BindOutside(JSObject panel, JSObject except) => JS_BindOutside(panel, except);

    /// <summary>Creates an element with an optional class and text.</summary>
    public static DomNode Create(string tag, string className = "", string? text = null)
    {
        var node = new DomNode(CreateElement(tag, className));
        if (text is not null) node.SetText(text);
        return node;
    }

    public static DomNode Div(string className = "") => Create("div", className);

    public static DomNode Span(string className = "", string? text = null) => Create("span", className, text);

    public static DomNode Paragraph(string className, string text) => Create("p", className, text);

    public static DomNode Link(string className, string href, string text)
    {
        return Create("a", className, text).SetAttr("href", href);
    }

    public static DomNode Icon(string name, string className = "md-icon") => Icons.Create(name, className);

    /// <summary>Appends a node to a parent matched by selector.</summary>
    public static void Mount(string selector, DomNode node) => JS_Mount(selector, node.Handle);

    /// <summary>Appends a node to the document body.</summary>
    public static void AppendToBody(DomNode node) => JS_AppendToBody(node.Handle);

    public static void ScrollTo(string id) => JS_ScrollToId(id);

    public static void ScrollToTop() => JS_ScrollTop();

    public static void SetTheme(string theme) => JS_SetTheme(theme);

    public static void SetAccent(string accent) => JS_SetAccent(accent);

    public static void SetTitle(string title) => JS_SetTitle(title);
}
