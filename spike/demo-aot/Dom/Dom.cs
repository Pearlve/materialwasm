using System;
using System.Collections.Generic;
using System.Runtime.CompilerServices;
using System.Runtime.InteropServices;
using System.Text;

namespace MaterialWasm;

/// <summary>
/// A handle to a DOM element. Components expose their <see cref="Root"/> so
/// they can be composed the same way as plain elements.
/// </summary>
public sealed class DomNode : IDisposable
{
    private readonly List<JSSubscription> _subscriptions = new();

    internal int Handle { get; }

    internal DomNode(int handle) => Handle = handle;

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

/// <summary>A listener in the page. Disposing it removes the listener.</summary>
public sealed class JSSubscription : IDisposable
{
    private readonly int _id;

    internal JSSubscription(int id) => _id = id;

    public void Dispose() => Native.Off(_id);
}

/// <summary>The JavaScript-backed DOM primitives every component is built on.</summary>
public static unsafe class Dom
{
    private static readonly Dictionary<int, Action> Actions = new();
    private static readonly Dictionary<int, Action<string>> ValueActions = new();
    private static readonly Dictionary<int, Action<bool>> CheckedActions = new();
    private static int _nextId;

    static Dom() => Native.Init();

    internal static void AddClass(int element, string name) => Native.AddClass(element, name);

    internal static void RemoveClass(int element, string name) => Native.RemoveClass(element, name);

    internal static void ToggleClass(int element, string name, bool on) => Native.ToggleClass(element, name, on);

    internal static bool HasClass(int element, string name) => Native.HasClass(element, name) != 0;

    internal static void SetText(int element, string text) => Native.SetText(element, text);

    internal static void SetHtml(int element, string html) => Native.SetHtml(element, html);

    internal static void SetAttribute(int element, string name, string value) => Native.SetAttribute(element, name, value);

    internal static void RemoveAttribute(int element, string name) => Native.RemoveAttribute(element, name);

    internal static void SetStyle(int element, string property, string value) => Native.SetStyle(element, property, value);

    internal static void Append(int parent, int child) => Native.Append(parent, child);

    internal static void Prepend(int parent, int child) => Native.Prepend(parent, child);

    internal static void SortTable(int table, int column, bool ascending) => Native.SortTable(table, column, ascending ? 1 : 0);

    internal static void Remove(int element) => Native.Remove(element);

    internal static JSSubscription OnEvent(int element, string eventName, Action handler)
    {
        var id = ++_nextId;
        Actions[id] = handler;
        return new JSSubscription(Native.On(element, eventName, &InvokeAction, id));
    }

    internal static JSSubscription OnValue(int element, string eventName, Action<string> handler)
    {
        var id = ++_nextId;
        ValueActions[id] = handler;
        return new JSSubscription(Native.OnValue(element, eventName, &InvokeValue, id));
    }

    internal static JSSubscription OnChecked(int element, string eventName, Action<bool> handler)
    {
        var id = ++_nextId;
        CheckedActions[id] = handler;
        return new JSSubscription(Native.OnChecked(element, eventName, &InvokeChecked, id));
    }

    internal static JSSubscription OnEnter(int element, Action handler)
    {
        var id = ++_nextId;
        Actions[id] = handler;
        return new JSSubscription(Native.OnEnter(element, &InvokeAction, id));
    }

    internal static JSSubscription OnSubmit(int form, Action handler)
    {
        var id = ++_nextId;
        Actions[id] = handler;
        return new JSSubscription(Native.OnSubmit(form, &InvokeAction, id));
    }

    internal static JSSubscription OnKey(int element, Action<string> handler)
    {
        var id = ++_nextId;
        ValueActions[id] = handler;
        return new JSSubscription(Native.OnKey(element, &InvokeValue, id));
    }

    internal static string GetValue(int element) => Native.GetValue(element);

    internal static void SetValue(int element, string value) => Native.SetValue(element, value);

    internal static bool GetChecked(int element) => Native.GetChecked(element) != 0;

    internal static void SetChecked(int element, bool value) => Native.SetChecked(element, value ? 1 : 0);

    internal static void SetDisabled(int element, bool value) => Native.SetDisabled(element, value ? 1 : 0);

    internal static void Focus(int element) => Native.Focus(element);

    internal static void ScrollIntoView(int element) => Native.ScrollIntoView(element);

    internal static void SetDialog(int dialog, bool open) => Native.SetDialog(dialog, open ? 1 : 0);

    internal static void ShowSnackbar(int element, int milliseconds) => Native.ShowSnackbar(element, milliseconds);

    internal static void HideSnackbar(int element) => Native.HideSnackbar(element);

    internal static void CloseMenu(int menu) => Native.CloseMenu(menu);

    internal static string[] FileNames(int input) => Native.FileNames(input).Split('\n', StringSplitOptions.RemoveEmptyEntries);

    internal static bool Validate(int form) => Native.Validate(form) != 0;

    internal static void Reset(int form) => Native.Reset(form);

    internal static JSSubscription BindMenu(int trigger, int menu) => new(Native.BindMenu(trigger, menu));

    internal static JSSubscription BindContextMenu(int target, int menu) => new(Native.BindContextMenu(target, menu));

    internal static JSSubscription BindOutside(int panel, int except) => new(Native.BindOutside(panel, except));

    /// <summary>Creates an element with an optional class and text.</summary>
    public static DomNode Create(string tag, string className = "", string? text = null)
    {
        var node = new DomNode(Native.Create(tag, className));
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
    public static void Mount(string selector, DomNode node) => Native.Mount(selector, node.Handle);

    /// <summary>Appends a node to the document body.</summary>
    public static void AppendToBody(DomNode node) => Native.AppendToBody(node.Handle);

    public static void ScrollTo(string id) => Native.ScrollToId(id);

    public static void ScrollToTop() => Native.ScrollTop();

    public static void SetTheme(string theme) => Native.SetTheme(theme);

    public static void SetAccent(string accent) => Native.SetAccent(accent);

    public static void SetTitle(string title) => Native.SetTitle(title);

    [UnmanagedCallersOnly]
    private static void InvokeAction(int id)
    {
        if (Actions.TryGetValue(id, out var handler)) handler();
    }

    [UnmanagedCallersOnly]
    private static unsafe void InvokeValue(int id, byte* text)
    {
        if (ValueActions.TryGetValue(id, out var handler)) handler(Native.Read(text));
    }

    [UnmanagedCallersOnly]
    private static void InvokeChecked(int id, int value)
    {
        if (CheckedActions.TryGetValue(id, out var handler)) handler(value != 0);
    }
}

/// <summary>The calls into dom.js. Strings travel as UTF-8 pointers.</summary>
internal static unsafe class Native
{
    private const string Library = "__Internal";
    private const int ScratchSize = 64 * 1024;
    private static byte* _scratch;

    public static void Init()
    {
        if (_scratch != null) return;
        _scratch = (byte*)NativeMemory.Alloc(ScratchSize);
        DomInit(_scratch, ScratchSize);
    }

    public static string Read(byte* pointer) =>
        pointer == null ? string.Empty : Marshal.PtrToStringUTF8((IntPtr)pointer) ?? string.Empty;

    private static byte* Utf8(string? value)
    {
        var bytes = Encoding.UTF8.GetBytes(value ?? string.Empty);
        var buffer = (byte*)NativeMemory.Alloc((nuint)bytes.Length + 1);
        for (var i = 0; i < bytes.Length; i++) buffer[i] = bytes[i];
        buffer[bytes.Length] = 0;
        return buffer;
    }

    public static int Create(string tag, string className)
    {
        var a = Utf8(tag);
        var b = Utf8(className);
        try { return DomCreate(a, b); }
        finally { NativeMemory.Free(a); NativeMemory.Free(b); }
    }

    public static void SetText(int element, string text)
    {
        var a = Utf8(text);
        try { DomSetText(element, a); }
        finally { NativeMemory.Free(a); }
    }

    public static void SetHtml(int element, string html)
    {
        var a = Utf8(html);
        try { DomSetHtml(element, a); }
        finally { NativeMemory.Free(a); }
    }

    public static void SetAttribute(int element, string name, string value)
    {
        var a = Utf8(name);
        var b = Utf8(value);
        try { DomSetAttr(element, a, b); }
        finally { NativeMemory.Free(a); NativeMemory.Free(b); }
    }

    public static void RemoveAttribute(int element, string name)
    {
        var a = Utf8(name);
        try { DomRemoveAttr(element, a); }
        finally { NativeMemory.Free(a); }
    }

    public static void AddClass(int element, string name)
    {
        var a = Utf8(name);
        try { DomAddClass(element, a); }
        finally { NativeMemory.Free(a); }
    }

    public static void RemoveClass(int element, string name)
    {
        var a = Utf8(name);
        try { DomRemoveClass(element, a); }
        finally { NativeMemory.Free(a); }
    }

    public static void ToggleClass(int element, string name, bool on)
    {
        var a = Utf8(name);
        try { DomToggleClass(element, a, on ? 1 : 0); }
        finally { NativeMemory.Free(a); }
    }

    public static int HasClass(int element, string name)
    {
        var a = Utf8(name);
        try { return DomHasClass(element, a); }
        finally { NativeMemory.Free(a); }
    }

    public static void SetStyle(int element, string property, string value)
    {
        var a = Utf8(property);
        var b = Utf8(value);
        try { DomStyle(element, a, b); }
        finally { NativeMemory.Free(a); NativeMemory.Free(b); }
    }

    public static void Append(int parent, int child) => DomAppend(parent, child);

    public static void Prepend(int parent, int child) => DomPrepend(parent, child);

    public static void SortTable(int table, int column, int ascending) => DomSortTable(table, column, ascending);

    public static void AppendToBody(int element) => DomAppendToBody(element);

    public static void Mount(string selector, int element)
    {
        var a = Utf8(selector);
        try { DomMount(a, element); }
        finally { NativeMemory.Free(a); }
    }

    public static void Remove(int element) => DomRemove(element);

    public static int On(int element, string eventName, delegate* unmanaged<int, void> callback, int id)
    {
        var a = Utf8(eventName);
        try { return DomOn(element, a, callback, id); }
        finally { NativeMemory.Free(a); }
    }

    public static int OnValue(int element, string eventName, delegate* unmanaged<int, byte*, void> callback, int id)
    {
        var a = Utf8(eventName);
        try { return DomOnValue(element, a, callback, id); }
        finally { NativeMemory.Free(a); }
    }

    public static int OnChecked(int element, string eventName, delegate* unmanaged<int, int, void> callback, int id)
    {
        var a = Utf8(eventName);
        try { return DomOnChecked(element, a, callback, id); }
        finally { NativeMemory.Free(a); }
    }

    public static int OnEnter(int element, delegate* unmanaged<int, void> callback, int id) =>
        DomOnEnter(element, callback, id);

    public static int OnSubmit(int form, delegate* unmanaged<int, void> callback, int id) =>
        DomOnSubmit(form, callback, id);

    public static int OnKey(int element, delegate* unmanaged<int, byte*, void> callback, int id) =>
        DomOnKey(element, callback, id);

    public static string GetValue(int element) => Read(DomGetValue(element));

    public static void SetValue(int element, string value)
    {
        var a = Utf8(value);
        try { DomSetValue(element, a); }
        finally { NativeMemory.Free(a); }
    }

    public static int GetChecked(int element) => DomGetChecked(element);

    public static void SetChecked(int element, int value) => DomSetChecked(element, value);

    public static void SetDisabled(int element, int value) => DomSetDisabled(element, value);

    public static void Focus(int element) => DomFocus(element);

    public static void ScrollToId(string id)
    {
        var a = Utf8(id);
        try { DomScrollToId(a); }
        finally { NativeMemory.Free(a); }
    }

    public static void ScrollIntoView(int element) => DomScrollIntoView(element);

    public static void SetTheme(string theme)
    {
        var a = Utf8(theme);
        try { DomSetTheme(a); }
        finally { NativeMemory.Free(a); }
    }

    public static void SetAccent(string accent)
    {
        var a = Utf8(accent);
        try { DomSetAccent(a); }
        finally { NativeMemory.Free(a); }
    }

    public static void SetDialog(int dialog, int open) => DomSetDialog(dialog, open);

    public static void ShowSnackbar(int element, int milliseconds) => DomShowSnackbar(element, milliseconds);

    public static void HideSnackbar(int element) => DomHideSnackbar(element);

    public static int BindMenu(int trigger, int menu) => DomBindMenu(trigger, menu);

    public static void CloseMenu(int menu) => DomCloseMenu(menu);

    public static int BindContextMenu(int target, int menu) => DomBindContextMenu(target, menu);

    public static int BindOutside(int panel, int except) => DomBindOutside(panel, except);

    public static string FileNames(int input) => Read(DomFileNames(input));

    public static int Validate(int form) => DomValidate(form);

    public static void Reset(int form) => DomReset(form);

    public static void ScrollTop() => DomScrollTop();

    public static void SetTitle(string title)
    {
        var a = Utf8(title);
        try { DomSetTitle(a); }
        finally { NativeMemory.Free(a); }
    }

    public static void Off(int id) => DomOff(id);

    public static void Log(string text)
    {
        var a = Utf8(text);
        try { DomLog(a); }
        finally { NativeMemory.Free(a); }
    }

    [DllImport(Library, EntryPoint = "dom_init")] private static extern void DomInit(byte* scratch, int size);
    [DllImport(Library, EntryPoint = "dom_create")] private static extern int DomCreate(byte* tag, byte* className);
    [DllImport(Library, EntryPoint = "dom_setText")] private static extern void DomSetText(int element, byte* text);
    [DllImport(Library, EntryPoint = "dom_setHtml")] private static extern void DomSetHtml(int element, byte* html);
    [DllImport(Library, EntryPoint = "dom_setAttr")] private static extern void DomSetAttr(int element, byte* name, byte* value);
    [DllImport(Library, EntryPoint = "dom_removeAttr")] private static extern void DomRemoveAttr(int element, byte* name);
    [DllImport(Library, EntryPoint = "dom_addClass")] private static extern void DomAddClass(int element, byte* name);
    [DllImport(Library, EntryPoint = "dom_removeClass")] private static extern void DomRemoveClass(int element, byte* name);
    [DllImport(Library, EntryPoint = "dom_toggleClass")] private static extern void DomToggleClass(int element, byte* name, int on);
    [DllImport(Library, EntryPoint = "dom_hasClass")] private static extern int DomHasClass(int element, byte* name);
    [DllImport(Library, EntryPoint = "dom_style")] private static extern void DomStyle(int element, byte* property, byte* value);
    [DllImport(Library, EntryPoint = "dom_append")] private static extern void DomAppend(int parent, int child);
    [DllImport(Library, EntryPoint = "dom_prepend")] private static extern void DomPrepend(int parent, int child);
    [DllImport(Library, EntryPoint = "dom_sortTable")] private static extern void DomSortTable(int table, int column, int ascending);
    [DllImport(Library, EntryPoint = "dom_appendToBody")] private static extern void DomAppendToBody(int element);
    [DllImport(Library, EntryPoint = "dom_mount")] private static extern void DomMount(byte* selector, int element);
    [DllImport(Library, EntryPoint = "dom_remove")] private static extern void DomRemove(int element);
    [DllImport(Library, EntryPoint = "dom_on")] private static extern int DomOn(int element, byte* eventName, delegate* unmanaged<int, void> callback, int id);
    [DllImport(Library, EntryPoint = "dom_onValue")] private static extern int DomOnValue(int element, byte* eventName, delegate* unmanaged<int, byte*, void> callback, int id);
    [DllImport(Library, EntryPoint = "dom_onChecked")] private static extern int DomOnChecked(int element, byte* eventName, delegate* unmanaged<int, int, void> callback, int id);
    [DllImport(Library, EntryPoint = "dom_onEnter")] private static extern int DomOnEnter(int element, delegate* unmanaged<int, void> callback, int id);
    [DllImport(Library, EntryPoint = "dom_onSubmit")] private static extern int DomOnSubmit(int form, delegate* unmanaged<int, void> callback, int id);
    [DllImport(Library, EntryPoint = "dom_onKey")] private static extern int DomOnKey(int element, delegate* unmanaged<int, byte*, void> callback, int id);
    [DllImport(Library, EntryPoint = "dom_getValue")] private static extern byte* DomGetValue(int element);
    [DllImport(Library, EntryPoint = "dom_setValue")] private static extern void DomSetValue(int element, byte* value);
    [DllImport(Library, EntryPoint = "dom_getChecked")] private static extern int DomGetChecked(int element);
    [DllImport(Library, EntryPoint = "dom_setChecked")] private static extern void DomSetChecked(int element, int value);
    [DllImport(Library, EntryPoint = "dom_setDisabled")] private static extern void DomSetDisabled(int element, int value);
    [DllImport(Library, EntryPoint = "dom_focus")] private static extern void DomFocus(int element);
    [DllImport(Library, EntryPoint = "dom_scrollToId")] private static extern void DomScrollToId(byte* id);
    [DllImport(Library, EntryPoint = "dom_scrollIntoView")] private static extern void DomScrollIntoView(int element);
    [DllImport(Library, EntryPoint = "dom_setTheme")] private static extern void DomSetTheme(byte* theme);
    [DllImport(Library, EntryPoint = "dom_setAccent")] private static extern void DomSetAccent(byte* accent);
    [DllImport(Library, EntryPoint = "dom_setDialog")] private static extern void DomSetDialog(int dialog, int open);
    [DllImport(Library, EntryPoint = "dom_showSnackbar")] private static extern void DomShowSnackbar(int element, int milliseconds);
    [DllImport(Library, EntryPoint = "dom_hideSnackbar")] private static extern void DomHideSnackbar(int element);
    [DllImport(Library, EntryPoint = "dom_bindMenu")] private static extern int DomBindMenu(int trigger, int menu);
    [DllImport(Library, EntryPoint = "dom_closeMenu")] private static extern void DomCloseMenu(int menu);
    [DllImport(Library, EntryPoint = "dom_bindContextMenu")] private static extern int DomBindContextMenu(int target, int menu);
    [DllImport(Library, EntryPoint = "dom_bindOutside")] private static extern int DomBindOutside(int panel, int except);
    [DllImport(Library, EntryPoint = "dom_fileNames")] private static extern byte* DomFileNames(int input);
    [DllImport(Library, EntryPoint = "dom_validate")] private static extern int DomValidate(int form);
    [DllImport(Library, EntryPoint = "dom_reset")] private static extern void DomReset(int form);
    [DllImport(Library, EntryPoint = "dom_scrollTop")] private static extern void DomScrollTop();
    [DllImport(Library, EntryPoint = "dom_setTitle")] private static extern void DomSetTitle(byte* title);
    [DllImport(Library, EntryPoint = "dom_off")] private static extern void DomOff(int id);
    [DllImport(Library, EntryPoint = "dom_log")] private static extern void DomLog(byte* text);
}
