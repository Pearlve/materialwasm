using System;
using JSC = System.Runtime.InteropServices.JavaScript;

namespace MaterialWasm;

/// <summary>The NetWasm back end. JavaScript elements travel as JSObject handles.</summary>
internal static partial class DomBackend
{
    private const string Module = "material.dom";

    private static JSC.JSObject H(object handle) => (JSC.JSObject)handle;

    private static Subscription Wrap(JSC.JSSubscription subscription) => new(subscription.Dispose);

    [JSC.JSImport("envMode", Module)]
    private static extern string JS_EnvMode();

    [JSC.JSImport("envValue", Module)]
    private static extern string JS_EnvValue(string key);

    [JSC.JSImport("create", Module)]
    private static extern JSC.JSObject CreateElement(string tag, string className);

    [JSC.JSImport("setText", Module)]
    private static extern void JS_SetText(JSC.JSObject element, string text);

    [JSC.JSImport("setHtml", Module)]
    private static extern void JS_SetHtml(JSC.JSObject element, string html);

    [JSC.JSImport("setAttr", Module)]
    private static extern void JS_SetAttribute(JSC.JSObject element, string name, string value);

    [JSC.JSImport("removeAttr", Module)]
    private static extern void JS_RemoveAttribute(JSC.JSObject element, string name);

    [JSC.JSImport("addClass", Module)]
    private static extern void JS_AddClass(JSC.JSObject element, string name);

    [JSC.JSImport("removeClass", Module)]
    private static extern void JS_RemoveClass(JSC.JSObject element, string name);

    [JSC.JSImport("toggleClass", Module)]
    private static extern void JS_ToggleClass(JSC.JSObject element, string name, bool on);

    [JSC.JSImport("hasClass", Module)]
    private static extern bool JS_HasClass(JSC.JSObject element, string name);

    [JSC.JSImport("style", Module)]
    private static extern void JS_SetStyle(JSC.JSObject element, string property, string value);

    [JSC.JSImport("append", Module)]
    private static extern void JS_Append(JSC.JSObject parent, JSC.JSObject child);

    [JSC.JSImport("prepend", Module)]
    private static extern void JS_Prepend(JSC.JSObject parent, JSC.JSObject child);

    [JSC.JSImport("insertAfter", Module)]
    private static extern void JS_InsertAfter(JSC.JSObject parent, JSC.JSObject child, JSC.JSObject reference);

    [JSC.JSImport("insertBefore", Module)]
    private static extern void JS_InsertBefore(JSC.JSObject parent, JSC.JSObject child, JSC.JSObject reference);

    [JSC.JSImport("sortTable", Module)]
    private static extern void JS_SortTable(JSC.JSObject table, int column, bool ascending);

    [JSC.JSImport("appendToBody", Module)]
    private static extern void JS_AppendToBody(JSC.JSObject element);

    [JSC.JSImport("mount", Module)]
    private static extern void JS_Mount(string selector, JSC.JSObject element);

    [JSC.JSImport("remove", Module)]
    private static extern void JS_Remove(JSC.JSObject element);

    [JSC.JSImport("detach", Module)]
    private static extern void JS_Detach(JSC.JSObject element);

    [JSC.JSImport("on", Module)]
    private static extern JSC.JSSubscription JS_On(JSC.JSObject element, string eventName, Action handler);

    [JSC.JSImport("after", Module)]
    private static extern JSC.JSSubscription JS_After(int ms, Action handler);

    [JSC.JSImport("onValue", Module)]
    private static extern JSC.JSSubscription JS_OnValue(JSC.JSObject element, string eventName, Action<string> handler);

    [JSC.JSImport("onChecked", Module)]
    private static extern JSC.JSSubscription JS_OnChecked(JSC.JSObject element, string eventName, Action<bool> handler);

    [JSC.JSImport("onEnter", Module)]
    private static extern JSC.JSSubscription JS_OnEnter(JSC.JSObject element, Action handler);

    [JSC.JSImport("onSubmit", Module)]
    private static extern JSC.JSSubscription JS_OnSubmit(JSC.JSObject form, Action handler);

    [JSC.JSImport("onKey", Module)]
    private static extern JSC.JSSubscription JS_OnKey(JSC.JSObject element, Action<string> handler);

    [JSC.JSImport("getValue", Module)]
    private static extern string JS_GetValue(JSC.JSObject element);

    [JSC.JSImport("setValue", Module)]
    private static extern void JS_SetValue(JSC.JSObject element, string value);

    [JSC.JSImport("getChecked", Module)]
    private static extern bool JS_GetChecked(JSC.JSObject element);

    [JSC.JSImport("setChecked", Module)]
    private static extern void JS_SetChecked(JSC.JSObject element, bool value);

    [JSC.JSImport("setDisabled", Module)]
    private static extern void JS_SetDisabled(JSC.JSObject element, bool value);

    [JSC.JSImport("focus", Module)]
    private static extern void JS_Focus(JSC.JSObject element);

    [JSC.JSImport("scrollToId", Module)]
    private static extern void JS_ScrollToId(string id);

    [JSC.JSImport("scrollIntoView", Module)]
    private static extern void JS_ScrollIntoView(JSC.JSObject element);

    [JSC.JSImport("setTheme", Module)]
    private static extern void JS_SetTheme(string theme);

    [JSC.JSImport("setAccent", Module)]
    private static extern void JS_SetAccent(string accent);

    [JSC.JSImport("setDialog", Module)]
    private static extern void JS_SetDialog(JSC.JSObject dialog, bool open);

    [JSC.JSImport("bindDialogBackdrop", Module)]
    private static extern JSC.JSSubscription JS_BindDialogBackdrop(JSC.JSObject dialog, Action callback);

    [JSC.JSImport("showSnackbar", Module)]
    private static extern void JS_ShowSnackbar(JSC.JSObject element, int milliseconds);

    [JSC.JSImport("hideSnackbar", Module)]
    private static extern void JS_HideSnackbar(JSC.JSObject element);

    [JSC.JSImport("bindMenu", Module)]
    private static extern JSC.JSSubscription JS_BindMenu(JSC.JSObject trigger, JSC.JSObject menu);

    [JSC.JSImport("closeMenu", Module)]
    private static extern void JS_CloseMenu(JSC.JSObject menu);

    [JSC.JSImport("bindContextMenu", Module)]
    private static extern JSC.JSSubscription JS_BindContextMenu(JSC.JSObject target, JSC.JSObject menu);

    [JSC.JSImport("bindOutside", Module)]
    private static extern JSC.JSSubscription JS_BindOutside(JSC.JSObject panel, JSC.JSObject except);

    [JSC.JSImport("fileNames", Module)]
    private static extern string[] JS_FileNames(JSC.JSObject input);

    [JSC.JSImport("fileInfo", Module)]
    private static extern string[] JS_FileInfo(JSC.JSObject input);

    [JSC.JSImport("validate", Module)]
    private static extern bool JS_Validate(JSC.JSObject form);

    [JSC.JSImport("reset", Module)]
    private static extern void JS_Reset(JSC.JSObject form);

    [JSC.JSImport("scrollTop", Module)]
    private static extern void JS_ScrollTop();

    [JSC.JSImport("setTitle", Module)]
    private static extern void JS_SetTitle(string title);

    [JSC.JSImport("copyText", Module)]
    private static extern bool JS_CopyText(string text);

    public static object Create(string tag, string className) => CreateElement(tag, className);

    public static void SetText(object element, string text) => JS_SetText(H(element), text);

    public static void SetHtml(object element, string html) => JS_SetHtml(H(element), html);

    public static void SetAttribute(object element, string name, string value) => JS_SetAttribute(H(element), name, value);

    public static void RemoveAttribute(object element, string name) => JS_RemoveAttribute(H(element), name);

    public static void AddClass(object element, string name) => JS_AddClass(H(element), name);

    public static void RemoveClass(object element, string name) => JS_RemoveClass(H(element), name);

    public static void ToggleClass(object element, string name, bool on) => JS_ToggleClass(H(element), name, on);

    public static bool HasClass(object element, string name) => JS_HasClass(H(element), name);

    public static void SetStyle(object element, string property, string value) => JS_SetStyle(H(element), property, value);

    public static void Append(object parent, object child) => JS_Append(H(parent), H(child));

    public static void Prepend(object parent, object child) => JS_Prepend(H(parent), H(child));

    public static void InsertAfter(object parent, object child, object reference) =>
        JS_InsertAfter(H(parent), H(child), H(reference));

    public static void InsertBefore(object parent, object child, object reference) =>
        JS_InsertBefore(H(parent), H(child), H(reference));

    public static void SortTable(object table, int column, bool ascending) => JS_SortTable(H(table), column, ascending);

    public static void AppendToBody(object element) => JS_AppendToBody(H(element));

    public static void Mount(string selector, object element) => JS_Mount(selector, H(element));

    public static void Remove(object element) => JS_Remove(H(element));

    public static void Detach(object element) => JS_Detach(H(element));

    public static Subscription On(object element, string eventName, Action handler) =>
        Wrap(JS_On(H(element), eventName, handler));

    public static Subscription After(int ms, Action handler) => Wrap(JS_After(ms, handler));

    public static Subscription OnValue(object element, string eventName, Action<string> handler) =>
        Wrap(JS_OnValue(H(element), eventName, handler));

    public static Subscription OnChecked(object element, string eventName, Action<bool> handler) =>
        Wrap(JS_OnChecked(H(element), eventName, handler));

    public static Subscription OnEnter(object element, Action handler) =>
        Wrap(JS_OnEnter(H(element), handler));

    public static Subscription OnSubmit(object form, Action handler) =>
        Wrap(JS_OnSubmit(H(form), handler));

    public static Subscription OnKey(object element, Action<string> handler) =>
        Wrap(JS_OnKey(H(element), handler));

    public static string GetValue(object element) => JS_GetValue(H(element));

    public static void SetValue(object element, string value) => JS_SetValue(H(element), value);

    public static bool GetChecked(object element) => JS_GetChecked(H(element));

    public static void SetChecked(object element, bool value) => JS_SetChecked(H(element), value);

    public static void SetDisabled(object element, bool value) => JS_SetDisabled(H(element), value);

    public static void Focus(object element) => JS_Focus(H(element));

    public static void ScrollTo(string id) => JS_ScrollToId(id);

    public static void ScrollIntoView(object element) => JS_ScrollIntoView(H(element));

    public static void SetTheme(string theme) => JS_SetTheme(theme);

    public static void SetAccent(string accent) => JS_SetAccent(accent);

    public static void SetDialog(object dialog, bool open) => JS_SetDialog(H(dialog), open);

    public static void ShowSnackbar(object element, int milliseconds) => JS_ShowSnackbar(H(element), milliseconds);

    public static void HideSnackbar(object element) => JS_HideSnackbar(H(element));

    private static readonly Action NoBackdropClick = static () => { };

    public static Subscription BindDialogBackdrop(object dialog) => Wrap(JS_BindDialogBackdrop(H(dialog), NoBackdropClick));

    public static Subscription BindDialogBackdrop(object dialog, Action onBackdrop) => Wrap(JS_BindDialogBackdrop(H(dialog), onBackdrop));

    public static Subscription BindMenu(object trigger, object menu) => Wrap(JS_BindMenu(H(trigger), H(menu)));

    public static void CloseMenu(object menu) => JS_CloseMenu(H(menu));

    public static Subscription BindContextMenu(object target, object menu) => Wrap(JS_BindContextMenu(H(target), H(menu)));

    public static Subscription BindOutside(object panel, object except) => Wrap(JS_BindOutside(H(panel), H(except)));

    public static string[] FileNames(object input) => JS_FileNames(H(input));

    public static string[] FileInfo(object input) => JS_FileInfo(H(input));

    public static bool Validate(object form) => JS_Validate(H(form));

    public static void Reset(object form) => JS_Reset(H(form));

    public static void ScrollTop() => JS_ScrollTop();

    public static void SetTitle(string title) => JS_SetTitle(title);

    public static bool CopyText(string text) => JS_CopyText(text);

    public static string EnvMode() => JS_EnvMode();

    public static string EnvValue(string key) => JS_EnvValue(key);
}
