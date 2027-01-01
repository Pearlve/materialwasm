using System;
using System.Collections.Generic;

namespace MaterialWasm;

/// <summary>
/// A handle to a DOM element. Components expose their <see cref="Root"/> so
/// they can be composed the same way as plain elements.
/// </summary>
public sealed class DomNode : IDisposable
{
    // Made on the first handler, because most nodes have none. A page of a few
    // thousand nodes then holds a few hundred lists and not a few thousand.
    private List<IDisposable>? _subscriptions;

    // Ids for the hidden description a tooltip keeps for a reader.
    private static int _descriptions;

    private List<IDisposable> Subscriptions => _subscriptions ??= new List<IDisposable>();

    /// <summary>The element in the page. Its type belongs to the build's back end.</summary>
    public object Handle { get; }

    internal DomNode(object handle) => Handle = handle;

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

    /// <summary>
    /// Removes the element from the document and frees the handlers on this node
    /// and on every node under it, so a control that closes for good leaves
    /// nothing behind. A node that you remove cannot go back on the page with its
    /// handlers, so make a new one.
    /// </summary>
    public DomNode Remove()
    {
        Dispose();
        Dom.Remove(Handle);
        return this;
    }

    /// <summary>
    /// Takes the element off the page but keeps its handlers and its handle, for
    /// a node that goes back on the page later. Use <see cref="Remove"/> for a
    /// node that is done.
    /// </summary>
    public DomNode Detach()
    {
        Dom.Detach(Handle);
        return this;
    }

    /// <summary>
    /// Ties a binding to this node, so Remove and Dispose stop it too. Binding
    /// calls this itself. Returns the binding, for the caller to keep or dispose.
    /// </summary>
    internal IDisposable Keep(IDisposable binding)
    {
        Subscriptions.Add(binding);
        return binding;
    }

    public DomNode On(string eventName, Action handler)
    {
        Subscriptions.Add(Dom.OnEvent(Handle, eventName, handler));
        return this;
    }

    /// <summary>
    /// Listens for one event, and gives the handler the fields of the event as
    /// lines of "name=value". Dispose stops it.
    /// </summary>
    public DomNode OnEventData(string eventName, Action<string> handler)
    {
        Subscriptions.Add(Dom.OnEventData(Handle, eventName, handler));
        return this;
    }

    public DomNode OnValue(string eventName, Action<string> handler)
    {
        Subscriptions.Add(Dom.OnValue(Handle, eventName, handler));
        return this;
    }

    public DomNode OnChecked(string eventName, Action<bool> handler)
    {
        Subscriptions.Add(Dom.OnChecked(Handle, eventName, handler));
        return this;
    }

    public DomNode OnSubmit(Action handler)
    {
        Subscriptions.Add(Dom.OnSubmit(Handle, handler));
        return this;
    }

    public DomNode OnEnter(Action handler)
    {
        Subscriptions.Add(Dom.OnEnter(Handle, handler));
        return this;
    }

    /// <summary>Runs a handler with the key name for every keydown event.</summary>
    public DomNode OnKey(Action<string> handler)
    {
        Subscriptions.Add(Dom.OnKey(Handle, handler));
        return this;
    }

    /// <summary>Runs a handler when the key with this name is pressed.</summary>
    public DomNode OnKeyDown(string key, Action handler)
    {
        Subscriptions.Add(Dom.OnKey(Handle, pressed =>
        {
            if (pressed == key) handler();
        }));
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
        SetAttr("data-tooltip", text);

        // The text of the tip, kept for a reader through aria-describedby. It
        // stays out of sight, and each tip gets its own id. The span carries no
        // class, as the .razor control's description span does.
        if (!string.IsNullOrEmpty(text))
        {
            var id = "md-tooltip-desc-" + Digits(++_descriptions);
            var description = Dom.Span(string.Empty);
            description.Id(id);
            description.SetAttr("hidden", "hidden");
            description.SetText(text);
            Add(description);
            SetAttr("aria-describedby", id);
        }

        return this;
    }

    // The digits of a small counter. The Dom layer compiles into projects that
    // hold no number code, so it writes the digits itself, as Numbers.Digits
    // does, without pulling in the formatting of the runtime.
    private static string Digits(long value)
    {
        if (value == 0) return "0";

        Span<char> buffer = stackalloc char[20];
        var index = buffer.Length;
        while (value > 0 && index > 0)
        {
            buffer[--index] = (char)('0' + (int)(value % 10));
            value /= 10;
        }
        return new string(buffer[index..]);
    }

    public void Dispose()
    {
        // The field goes first, so a handler that disposes this node again finds
        // nothing to run.
        var subscriptions = _subscriptions;
        if (subscriptions is null) return;
        _subscriptions = null;

        foreach (var subscription in subscriptions) subscription.Dispose();
        subscriptions.Clear();
    }
}

/// <summary>
/// The DOM operations every component uses. This file holds no interop. The
/// build supplies it: <c>DomBackendAot.cs</c> calls <c>dom.js</c>.
/// </summary>
public static class Dom
{
    public static void AddClass(object element, string name) => DomBackend.AddClass(element, name);

    public static void RemoveClass(object element, string name) => DomBackend.RemoveClass(element, name);
    public static void ToggleClass(object element, string name, bool on) => DomBackend.ToggleClass(element, name, on);

    public static bool HasClass(object element, string name) => DomBackend.HasClass(element, name);

    public static void SetText(object element, string text) => DomBackend.SetText(element, text);

    public static void SetHtml(object element, string html) => DomBackend.SetHtml(element, html);

    public static void SetAttribute(object element, string name, string value) => DomBackend.SetAttribute(element, name, value);

    public static void RemoveAttribute(object element, string name) => DomBackend.RemoveAttribute(element, name);

    public static void SetStyle(object element, string property, string value) => DomBackend.SetStyle(element, property, value);

    public static void Append(object parent, object child) => DomBackend.Append(parent, child);

    public static void Prepend(object parent, object child) => DomBackend.Prepend(parent, child);

    /// <summary>Puts a child straight after a reference child, inside the parent.</summary>
    public static void InsertAfter(object parent, object child, object reference) =>
        DomBackend.InsertAfter(parent, child, reference);

    /// <summary>Puts a child straight before a reference child, inside the parent.</summary>
    public static void InsertBefore(object parent, object child, object reference) =>
        DomBackend.InsertBefore(parent, child, reference);

    public static void SortTable(object table, int column, bool ascending) => DomBackend.SortTable(table, column, ascending);

    public static void Remove(object element) => DomBackend.Remove(element);

    /// <summary>
    /// Runs a handler once, after the current work, so the page paints first.
    /// Both back ends have this call: NetWasm uses setTimeout, and the
    /// ahead-of-time build reaches the same timer through dom.js.
    /// </summary>
    public static Subscription After(Action handler) => DomBackend.After(0, handler);

    /// <summary>Runs a handler once, after a delay in milliseconds.</summary>
    public static Subscription After(int ms, Action handler) => DomBackend.After(ms, handler);

    /// <summary>
    /// Lets the page make one row of a long list when the row comes into view.
    /// <paramref name="items"/> is the box the rows go in, and the handler gives
    /// one row for a row number. Dispose the subscription, or keep it on a node,
    /// so the handler and its control go when the list leaves the page.
    /// </summary>
    public static Subscription VirtualList(object items, int count, int hint, Func<int, object> row) =>
        DomBackend.VirtualList(items, count, hint, row);

    public static void Detach(object element) => DomBackend.Detach(element);

    public static Subscription OnEvent(object element, string eventName, Action handler) =>
        DomBackend.On(element, eventName, handler);

    /// <summary>
    /// Listens for one event, and gives the handler the fields of the event as
    /// lines of "name=value": where a click happened, which key went down, and
    /// the value of the box that changed.
    /// </summary>
    public static Subscription OnEventData(object element, string eventName, Action<string> handler) =>
        DomBackend.OnData(element, eventName, handler);

    public static Subscription OnValue(object element, string eventName, Action<string> handler) =>
        DomBackend.OnValue(element, eventName, handler);

    public static Subscription OnChecked(object element, string eventName, Action<bool> handler) =>
        DomBackend.OnChecked(element, eventName, handler);

    public static Subscription OnOpen(object element, string eventName, Action<bool> handler) =>
        DomBackend.OnOpen(element, eventName, handler);

    public static Subscription OnEnter(object element, Action handler) =>
        DomBackend.OnEnter(element, handler);

    public static Subscription OnSubmit(object form, Action handler) =>
        DomBackend.OnSubmit(form, handler);

    public static Subscription OnKey(object element, Action<string> handler) =>
        DomBackend.OnKey(element, handler);

    public static string GetValue(object element) => DomBackend.GetValue(element);

    public static void SetValue(object element, string value) => DomBackend.SetValue(element, value);

    public static bool GetChecked(object element) => DomBackend.GetChecked(element);

    public static void SetChecked(object element, bool value) => DomBackend.SetChecked(element, value);

    public static void SetDisabled(object element, bool value) => DomBackend.SetDisabled(element, value);

    public static void Focus(object element) => DomBackend.Focus(element);

    /// <summary>Moves focus to the first heading on the page that the reader can see.</summary>
    public static void FocusHeading() => DomBackend.FocusHeading();

    public static void ScrollIntoView(object element) => DomBackend.ScrollIntoView(element);

    public static void SetDialog(object dialog, bool open) => DomBackend.SetDialog(dialog, open);

    public static void ShowSnackbar(object element, int milliseconds) => DomBackend.ShowSnackbar(element, milliseconds);

    public static void HideSnackbar(object element) => DomBackend.HideSnackbar(element);

    public static void CloseMenu(object menu) => DomBackend.CloseMenu(menu);

    public static string[] FileNames(object input) => DomBackend.FileNames(input);

    public static string[] FileInfo(object input) => DomBackend.FileInfo(input);

    /// <summary>Empties the input, so the user can pick the same file again.</summary>
    public static void ClearFile(object input) => DomBackend.ClearFile(input);

    /// <summary>
    /// Loads the first audio file of the input into the audio element, or clears
    /// the audio when the input holds no audio file. True when it loaded one.
    /// </summary>
    public static bool AudioLoad(object audio, object input) => DomBackend.AudioLoad(audio, input);

    public static void AudioPlay(object audio) => DomBackend.AudioPlay(audio);

    public static void AudioPause(object audio) => DomBackend.AudioPause(audio);

    /// <summary>Stops the audio and moves it back to the start.</summary>
    public static void AudioStop(object audio) => DomBackend.AudioStop(audio);

    public static bool Validate(object form) => DomBackend.Validate(form);

    public static void Reset(object form) => DomBackend.Reset(form);

    public static Subscription BindMenu(object trigger, object menu) => DomBackend.BindMenu(trigger, menu);

    public static Subscription BindContextMenu(object target, object menu) => DomBackend.BindContextMenu(target, menu);

    public static Subscription BindOutside(object panel, object except) => DomBackend.BindOutside(panel, except);

    public static Subscription BindDialogBackdrop(object dialog) => DomBackend.BindDialogBackdrop(dialog);

    public static Subscription BindDialogBackdrop(object dialog, Action onBackdrop) => DomBackend.BindDialogBackdrop(dialog, onBackdrop);

    /// <summary>Creates an element with an optional class and text.</summary>
    public static DomNode Create(string tag, string className = "", string? text = null)
    {
        var node = new DomNode(DomBackend.Create(tag, className));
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

    /// <summary>
    /// Starts a request through the browser, and gives the status and the body
    /// to a handler when the answer arrives. The call does not block the page.
    /// <c>cookie</c> sends the cookie of the page, and <c>token</c> is the value
    /// of the <c>Authorization</c> header, or null.
    /// </summary>
    public static void Fetch(string method, string url, string? body, bool cookie, string? token,
                             Action<int, string> done) =>
        DomBackend.Fetch(method, url, body, cookie, token, done);

    /// <summary>
    /// Starts a request through the browser, and gives the status, the body bytes
    /// and the Content-Type header to a handler when the answer arrives. The body
    /// can be binary and of any size. The call does not block the page.
    /// </summary>
    public static void FetchBytes(string method, string url, string? body, bool cookie, string? token,
                                  Action<int, byte[], string> done) =>
        DomBackend.FetchBytes(method, url, body, cookie, token, done);

    /// <summary>Appends a node to a parent matched by selector.</summary>
    public static void Mount(string selector, DomNode node) => DomBackend.Mount(selector, node.Handle);

    /// <summary>Appends a node to the document body.</summary>
    public static void AppendToBody(DomNode node) => DomBackend.AppendToBody(node.Handle);

    public static void ScrollTo(string id) => DomBackend.ScrollTo(id);

    public static void ScrollToTop() => DomBackend.ScrollTop();

    /// <summary>The scroll offset of an element, in pixels.</summary>
    public static int ScrollTopOf(object element) => DomBackend.ScrollTopOf(element);

    /// <summary>Scrolls an element by the given number of pixels, such as a tab bar one page of tabs at a time.</summary>
    public static void ScrollBy(object element, int left, int top) => DomBackend.ScrollBy(element, left, top);

    /// <summary>The visible height of an element, in pixels.</summary>
    public static int ClientHeightOf(object element) => DomBackend.ClientHeightOf(element);

    /// <summary>The scrollable height of an element, in pixels.</summary>
    public static int ScrollHeightOf(object element) => DomBackend.ScrollHeightOf(element);

    /// <summary>Scrolls an element to its end.</summary>
    public static void ScrollToEnd(object element) => DomBackend.ScrollToEnd(element);

    /// <summary>The height of each child element, in pixels, rounded up.</summary>
    public static int[] ChildHeights(object element) => DomBackend.ChildHeights(element);

    /// <summary>The hash part of the page URL, such as "#control-table", or empty.</summary>
    public static string CurrentHash() => DomBackend.Hash();

    /// <summary>Runs the handler when the hash part of the page URL changes.</summary>
    public static Subscription OnHashChange(Action handler) => DomBackend.OnHashChange(handler);

    /// <summary>Sets the hash part of the page URL, such as "#/orders/42".</summary>
    public static void SetHash(string hash) => DomBackend.SetHash(hash);

    /// <summary>The path part of the page URL, such as "/components/button", or empty.</summary>
    public static string CurrentPath() => DomBackend.Path();

    /// <summary>The base address of the page, for a relative request.</summary>
    public static string BaseUrl() => DomBackend.BaseUrl();

    /// <summary>Reads a value from the browser's local storage, or an empty string.</summary>
    public static string GetStorage(string key) => DomBackend.GetStorage(key);

    /// <summary>Writes a value to the browser's local storage.</summary>
    public static void SetStorage(string key, string value) => DomBackend.SetStorage(key, value);

    public static void SetTheme(string theme) => DomBackend.SetTheme(theme);

    /// <summary>Updates the size class of every control that follows the global size.</summary>
    public static void SetControlSize(string size) => DomBackend.SetControlSize(size);

    public static void SetAccent(string accent) => DomBackend.SetAccent(accent);

    /// <summary>Sets one theme option on the page: density, shape, direction, lang or seed.</summary>
    public static void SetThemeOption(string name, string value) => DomBackend.SetThemeOption(name, value);

    public static void SetTitle(string title) => DomBackend.SetTitle(title);

    /// <summary>Writes one error in the page's console.</summary>
    public static void Error(string text) => DomBackend.Error(text);

    /// <summary>Copies text to the clipboard. False means the copy did not happen now.</summary>
    public static bool CopyText(string text) => DomBackend.CopyText(text);

    /// <summary>Saves text as a downloaded file. False means the page could not start the download.</summary>
    public static bool SaveText(string fileName, string text, string mime = "text/plain") =>
        DomBackend.SaveText(fileName, text, mime);
}
