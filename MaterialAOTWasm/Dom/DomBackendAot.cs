using System;
using System.Collections.Generic;
using System.Runtime.InteropServices;
using System.Text;

namespace MaterialWasm;

/// <summary>
/// The ahead-of-time back end. A DOM element is an int: an index into the
/// element table in dom.js. Strings travel as UTF-8 pointers.
/// </summary>
internal static unsafe class DomBackend
{
#if NET11_0_OR_GREATER
    // .NET 11 browser-wasm uses the Mono runtime. A custom module name is
    // resolved by the wasm import table; "__Internal" is the AOT/native path.
    private const string Library = "material";
#else
    private const string Library = "__Internal";
#endif

    // The buffer that a string from the page lands in. It starts small and grows
    // when a value does not fit, so a long input is not cut without a word.
    private const int InitialScratchSize = 64 * 1024;
    private const int MaxScratchSize = 4 * 1024 * 1024;
    private const string CutShort = " …[cut short]";

    private static byte* _scratch;
    private static int _scratchSize;

    // The size of the last string that was cut, so one value warns only once.
    private static int _cutSize;

    // An explicit static constructor, so it runs before the first call. A field
    // initializer alone is not enough here: nothing reads the field, so the
    // runtime never ran it and dom.js had no buffer to write into.
    static DomBackend()
    {
        _scratchSize = InitialScratchSize;
        _scratch = (byte*)NativeMemory.AllocZeroed((nuint)_scratchSize);
        DomInit(_scratch, _scratchSize);
    }

    private static int H(object handle) => (int)handle;

    // Reads a UTF-8 string that dom.js wrote into the scratch buffer. It walks
    // the bytes itself, because Marshal.PtrToStringUTF8 returns nothing here.
    private static string Read(byte* pointer)
    {
        if (pointer == null) return string.Empty;
        var length = 0;
        while (pointer[length] != 0) length++;
        if (length == 0) return string.Empty;
        var bytes = new byte[length];
        for (var i = 0; i < length; i++) bytes[i] = pointer[i];
        return Encoding.UTF8.GetString(bytes);
    }

    // Gives dom.js a bigger buffer. It copies nothing, so the caller reads the
    // value again after this.
    private static void Grow(int needed)
    {
        var before = _scratchSize;
        var size = before;
        while (size < needed && size < MaxScratchSize) size *= 2;
        if (size > MaxScratchSize) size = MaxScratchSize;
        if (size == before) return;

        var buffer = (byte*)NativeMemory.AllocZeroed((nuint)size);
        DomInit(buffer, size);
        NativeMemory.Free(_scratch);
        _scratch = buffer;
        _scratchSize = size;

        Log($"[dom] The string buffer grew from {before} to {size} bytes: a string from the page needed {needed}.");
    }

    // Returns the text, and grows the buffer once when the page said the text did
    // not fit. A value above the limit keeps as much as fits and says so.
    private static string Resolve(string text, int needed, Func<string> again)
    {
        if (needed <= 0) return text;

        if (needed <= MaxScratchSize)
        {
            Grow(needed);
            return again();
        }

        // Fill the buffer to the limit, then warn once for this value, not once
        // for each read of it.
        Grow(MaxScratchSize);
        if (_cutSize != needed)
        {
            _cutSize = needed;
            Log($"[dom] A string from the page needs {needed} bytes, more than the {MaxScratchSize} byte limit. It is cut short.");
        }

        return again() + CutShort;
    }

    private static byte* Utf8(string? value) => AotUtf8.Encode(value);

    /// <summary>Gives the page a C# function it can call after the module loads.</summary>
    public static void SetStart(delegate* unmanaged<void> start) => DomSetStart(start);

    public static void Log(string text)
    {
        var a = Utf8(text);
        try { DomLog(a); }
        finally { NativeMemory.Free(a); }
    }

    public static void Error(string text)
    {
        var a = Utf8(text);
        try { DomError(a); }
        finally { NativeMemory.Free(a); }
    }

    public static object Create(string tag, string className)
    {
        var a = Utf8(tag);
        var b = Utf8(className);
        try { return DomCreate(a, b); }
        finally { NativeMemory.Free(a); NativeMemory.Free(b); }
    }

    public static void SetText(object element, string text)
    {
        var a = Utf8(text);
        try { DomSetText(H(element), a); }
        finally { NativeMemory.Free(a); }
    }

    public static void SetHtml(object element, string html)
    {
        var a = Utf8(html);
        try { DomSetHtml(H(element), a); }
        finally { NativeMemory.Free(a); }
    }

    public static void SetAttribute(object element, string name, string value)
    {
        var a = Utf8(name);
        var b = Utf8(value);
        try { DomSetAttr(H(element), a, b); }
        finally { NativeMemory.Free(a); NativeMemory.Free(b); }
    }

    public static void RemoveAttribute(object element, string name)
    {
        var a = Utf8(name);
        try { DomRemoveAttr(H(element), a); }
        finally { NativeMemory.Free(a); }
    }

    public static void AddClass(object element, string name)
    {
        var a = Utf8(name);
        try { DomAddClass(H(element), a); }
        finally { NativeMemory.Free(a); }
    }

    public static void RemoveClass(object element, string name)
    {
        var a = Utf8(name);
        try { DomRemoveClass(H(element), a); }
        finally { NativeMemory.Free(a); }
    }

    public static void ToggleClass(object element, string name, bool on)
    {
        var a = Utf8(name);
        try { DomToggleClass(H(element), a, on ? 1 : 0); }
        finally { NativeMemory.Free(a); }
    }

    public static bool HasClass(object element, string name)
    {
        var a = Utf8(name);
        try { return DomHasClass(H(element), a) != 0; }
        finally { NativeMemory.Free(a); }
    }

    public static void SetStyle(object element, string property, string value)
    {
        var a = Utf8(property);
        var b = Utf8(value);
        try { DomStyle(H(element), a, b); }
        finally { NativeMemory.Free(a); NativeMemory.Free(b); }
    }

    public static void Append(object parent, object child) => DomAppend(H(parent), H(child));

    public static void Prepend(object parent, object child) => DomPrepend(H(parent), H(child));

    public static void InsertAfter(object parent, object child, object reference) =>
        DomInsertAfter(H(parent), H(child), H(reference));

    public static void InsertBefore(object parent, object child, object reference) =>
        DomInsertBefore(H(parent), H(child), H(reference));

    public static void SortTable(object table, int column, bool ascending) =>
        DomSortTable(H(table), column, ascending ? 1 : 0);

    public static void AppendToBody(object element) => DomAppendToBody(H(element));

    public static void Mount(string selector, object element)
    {
        var a = Utf8(selector);
        try { DomMount(a, H(element)); }
        finally { NativeMemory.Free(a); }
    }

    public static void Detach(object element) => DomDetach(H(element));

    public static void Remove(object element)
    {
        var handle = H(element);
        DomRemove(handle);

        // A box that leaves the page gives up the row maker of its list, so the
        // control of a removed long list can go.
        Rows.ForgetItems(handle);

        // The page keeps a slot for every element it makes. Give the slots of
        // this subtree back, so a removed node does not stay in memory. The
        // listeners of the subtree stop too, and each one reports its handler,
        // so a child that leaves with its parent does not keep its control.
        DomRelease(handle, &ForgetCallback);
    }

    /// <summary>Drops the C# handler of one listener that the page stopped.</summary>
    [UnmanagedCallersOnly]
    private static void ForgetCallback(int id) => Callbacks.Remove(id);

    public static Subscription On(object element, string eventName, Action handler)
    {
        var id = Callbacks.Add(handler);
        var a = Utf8(eventName);
        try
        {
            var listener = DomOn(H(element), a, &InvokeAction, id);
            return new Subscription(() =>
            {
                DomOff(listener);
                Callbacks.Remove(id);
            });
        }
        finally { NativeMemory.Free(a); }
    }

    /// <summary>
    /// A listener that gives its handler the fields of the event, as lines of
    /// "name=value". The page writes them; C# reads them once per event.
    /// </summary>
    public static Subscription OnData(object element, string eventName, Action<string> handler)
    {
        var id = Callbacks.Add(handler);
        var a = Utf8(eventName);
        try
        {
            var listener = DomOnData(H(element), a, &InvokeValue, id);
            return new Subscription(() =>
            {
                DomOff(listener);
                Callbacks.Remove(id);
            });
        }
        finally { NativeMemory.Free(a); }
    }

    public static Subscription OnValue(object element, string eventName, Action<string> handler)
    {
        var id = Callbacks.Add(handler);
        var a = Utf8(eventName);
        try
        {
            var listener = DomOnValue(H(element), a, &InvokeValue, id);
            return new Subscription(() =>
            {
                DomOff(listener);
                Callbacks.Remove(id);
            });
        }
        finally { NativeMemory.Free(a); }
    }

    public static Subscription OnChecked(object element, string eventName, Action<bool> handler)
    {
        var id = Callbacks.Add(handler);
        var a = Utf8(eventName);
        try
        {
            var listener = DomOnChecked(H(element), a, &InvokeChecked, id);
            return new Subscription(() =>
            {
                DomOff(listener);
                Callbacks.Remove(id);
            });
        }
        finally { NativeMemory.Free(a); }
    }

    /// <summary>A details element reports its own open state, so the handler takes it.</summary>
    public static Subscription OnOpen(object element, string eventName, Action<bool> handler)
    {
        var id = Callbacks.Add(handler);
        var a = Utf8(eventName);
        try
        {
            var listener = DomOnOpen(H(element), a, &InvokeChecked, id);
            return new Subscription(() =>
            {
                DomOff(listener);
                Callbacks.Remove(id);
            });
        }
        finally { NativeMemory.Free(a); }
    }

    public static Subscription OnEnter(object element, Action handler)
    {
        var id = Callbacks.Add(handler);
        var listener = DomOnEnter(H(element), &InvokeAction, id);
        return new Subscription(() =>
        {
            DomOff(listener);
            Callbacks.Remove(id);
        });
    }

    public static Subscription OnSubmit(object form, Action handler)
    {
        var id = Callbacks.Add(handler);
        var listener = DomOnSubmit(H(form), &InvokeAction, id);
        return new Subscription(() =>
        {
            DomOff(listener);
            Callbacks.Remove(id);
        });
    }

    public static Subscription OnKey(object element, Action<string> handler)
    {
        var id = Callbacks.Add(handler);
        var listener = DomOnKey(H(element), &InvokeValue, id);
        return new Subscription(() =>
        {
            DomOff(listener);
            Callbacks.Remove(id);
        });
    }

    public static Subscription After(int ms, Action handler)
    {
        // A timer runs once, so the handler leaves the table when it runs.
        var id = 0;
        id = Callbacks.Add(() =>
        {
            Callbacks.Remove(id);
            handler();
        });
        DomAfter(ms, &InvokeAction, id);
        return new Subscription(() => Callbacks.Remove(id));
    }

    // The streamed requests, by the id the page calls back with. The entry
    // holds the chunk buffer, so the memory stays alive while the page waits.
    private sealed class FetchEntry
    {
        public Action<int, int>? OnEvent;
        public nint Buffer;
    }

    private static readonly Dictionary<int, FetchEntry> Fetches = new();
    private static int _nextFetch;

    // One chunk of a body at a time. The body can be larger: C# pulls the rest
    // from dom.js with dom_fetchRead.
    private const int FetchCapacity = 64 * 1024;

    /// <summary>
    /// Starts a request through dom.js, and gives the status and the body text
    /// to a handler when the answer arrives. The call does not block the page.
    /// </summary>
    public static void Fetch(string method, string url, string? body, bool cookie, string? token, Action<int, string> done) =>
        FetchBytes(method, url, body, cookie, token, (status, bytes, _) =>
            done(status, status == 0 ? string.Empty : Encoding.UTF8.GetString(bytes)));

    /// <summary>
    /// Starts a request through dom.js, and gives the status, the body bytes and
    /// the Content-Type header to a handler when the answer arrives. The body
    /// can be binary and of any size. The call does not block the page.
    /// </summary>
    public static void FetchBytes(string method, string url, string? body, bool cookie, string? token, Action<int, byte[], string> done)
    {
        var headers = new StringBuilder();
        if (body is not null) headers.Append("Content-Type: application/json\n");
        if (!string.IsNullOrEmpty(token)) headers.Append("Authorization: ").Append(token).Append('\n');

        var bodyBytes = body is null ? null : Encoding.UTF8.GetBytes(body);
        DomFetchSession.FetchAll(method, url, bodyBytes, headers.ToString(), cookie, done);
    }

    /// <summary>
    /// Starts one streamed request for <see cref="DomFetchSession"/>, and
    /// returns the id that the page calls back with, or 0 when no buffer was
    /// free.
    /// </summary>
    public static int FetchStart(string method, string url, byte[]? body, string headers, bool cookie, Action<int, int> onEvent)
    {
        var buffer = (byte*)NativeMemory.AllocZeroed((nuint)FetchCapacity);
        if (buffer == null) return 0;

        var id = ++_nextFetch;
        Fetches[id] = new FetchEntry { OnEvent = onEvent, Buffer = (nint)buffer };

        var m = Utf8(method);
        var u = Utf8(url);
        var h = Utf8(headers);
        byte* b = null;
        if (body is { Length: > 0 })
        {
            b = (byte*)NativeMemory.Alloc((nuint)body.Length);
            for (var i = 0; i < body.Length; i++) b[i] = body[i];
        }

        // The callback travels as a plain pointer: the Mono interpreter cannot
        // build an interop trampoline for a four-argument function pointer.
        try { DomFetch(m, u, h, b, body is null ? -1 : body.Length, cookie ? 1 : 0, id, (void*)(delegate* unmanaged<int, int, int, int, void>)&FetchEvent); }
        finally
        {
            NativeMemory.Free(m);
            NativeMemory.Free(u);
            NativeMemory.Free(h);
            if (b != null) NativeMemory.Free(b);

            // The buffer stays: the answer arrives later, and FetchClose frees it.
        }

        return id;
    }

    /// <summary>The headers of one streamed answer, as lines of "Name: value".</summary>
    public static string FetchHeaders(int id)
    {
        if (!Fetches.ContainsKey(id)) return string.Empty;
        var text = Read(DomFetchHeaders(id));
        return Resolve(text, DomNeeded(), () => Read(DomFetchHeaders(id)));
    }

    /// <summary>
    /// Copies the next bytes of one streamed answer into a managed buffer, and
    /// returns how many it copied. 0 means no bytes are ready yet.
    /// </summary>
    public static int FetchRead(int id, byte[] buffer, int offset, int count)
    {
        if (!Fetches.TryGetValue(id, out var fetch)) return 0;
        if (offset < 0 || count <= 0 || offset + count > buffer.Length) return 0;

        var native = (byte*)fetch.Buffer;
        var total = 0;
        while (total < count)
        {
            var want = Math.Min(FetchCapacity, count - total);
            var got = DomFetchRead(id, native, want);
            if (got <= 0) break;
            for (var i = 0; i < got; i++) buffer[offset + total + i] = native[i];
            total += got;
        }

        return total;
    }

    /// <summary>Stops one streamed request in the page.</summary>
    public static void FetchCancel(int id)
    {
        if (Fetches.ContainsKey(id)) DomFetchCancel(id);
    }

    /// <summary>Lets the page and the native chunk buffer of one request go.</summary>
    public static void FetchClose(int id)
    {
        if (!Fetches.Remove(id, out var fetch)) return;
        DomFetchClose(id);
        NativeMemory.Free((void*)fetch.Buffer);
    }

    /// <summary>Runs when the page reports a change of one streamed request.</summary>
    [UnmanagedCallersOnly]
    private static void FetchEvent(int id, int kind, int value, int unused)
    {
        if (!Fetches.TryGetValue(id, out var entry)) return;
        entry.OnEvent?.Invoke(kind, value);
    }

    // The row makers of the long lists, by the id the page calls back with. A row
    // maker goes when its list leaves the page, so the control goes with it.
    internal static readonly RowTable Rows = new();

    /// <summary>
    /// Gives the page a way to make one row of a long list when that row comes
    /// into view. The page asks with the row number, and the row lands in the box.
    /// Dispose the subscription, or keep it on a node, to let the row maker go
    /// when the list leaves the page.
    /// </summary>
    public static Subscription VirtualList(object items, int count, int hint, Func<int, object> build)
    {
        var handle = H(items);
        var id = Rows.Add(handle, build);
        DomVirtualList(handle, count, hint, &InvokeRow, id);

        // The page holds the row maker until the list leaves the page.
        return new Subscription(() => Rows.Forget(id));
    }

    [UnmanagedCallersOnly]
    private static void InvokeRow(int id, int index)
    {
        if (!Rows.TryFind(id, out var items, out var build) || build is null) return;
        var element = build(index);
        if (element is null) return;
        DomAppend((int)items, H(element));
    }

    public static string GetValue(object element)
    {
        var handle = H(element);
        return Resolve(Read(DomGetValue(handle)), DomNeeded(), () => Read(DomGetValue(handle)));
    }

    public static void SetValue(object element, string value)
    {
        var a = Utf8(value);
        try { DomSetValue(H(element), a); }
        finally { NativeMemory.Free(a); }
    }

    public static bool GetChecked(object element) => DomGetChecked(H(element)) != 0;

    public static void SetChecked(object element, bool value) => DomSetChecked(H(element), value ? 1 : 0);

    public static void SetDisabled(object element, bool value) => DomSetDisabled(H(element), value ? 1 : 0);

    public static void Focus(object element) => DomFocus(H(element));

    public static void FocusHeading() => DomFocusHeading();

    public static void ScrollTo(string id)
    {
        var a = Utf8(id);
        try { DomScrollToId(a); }
        finally { NativeMemory.Free(a); }
    }

    public static void ScrollIntoView(object element) => DomScrollIntoView(H(element));

    public static int ScrollTopOf(object element) => DomScrollTopOf(H(element));

    public static int ClientHeightOf(object element) => DomClientHeightOf(H(element));

    public static int ScrollHeightOf(object element) => DomScrollHeightOf(H(element));

    public static void ScrollToEnd(object element) => DomScrollToEnd(H(element));

    public static void ScrollBy(object element, int left, int top) => DomScrollBy(H(element), left, top);

    public static int[] ChildHeights(object element)
    {
        var handle = H(element);
        var text = Resolve(Read(DomChildHeights(handle)), DomNeeded(), () => Read(DomChildHeights(handle)));
        if (text.Length == 0) return Array.Empty<int>();

        var lines = text.Split('\n', StringSplitOptions.RemoveEmptyEntries);
        var heights = new int[lines.Length];
        for (var i = 0; i < lines.Length; i++) int.TryParse(lines[i], out heights[i]);
        return heights;
    }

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

    public static void SetControlSize(string size)
    {
        var a = Utf8(size);
        try { DomSetControlSize(a); }
        finally { NativeMemory.Free(a); }
    }

    public static void SetThemeOption(string name, string value)
    {
        var a = Utf8(name);
        var b = Utf8(value);
        try { DomSetThemeOption(a, b); }
        finally
        {
            NativeMemory.Free(a);
            NativeMemory.Free(b);
        }
    }

    public static string GetStorage(string key)
    {
        var a = Utf8(key);
        try
        {
            var text = Read(DomGetStorage(a));
            return Resolve(text, DomNeeded(), () => Read(DomGetStorage(a)));
        }
        finally
        {
            NativeMemory.Free(a);
        }
    }

    public static void SetStorage(string key, string value)
    {
        var a = Utf8(key);
        var b = Utf8(value);
        try { DomSetStorage(a, b); }
        finally
        {
            NativeMemory.Free(a);
            NativeMemory.Free(b);
        }
    }

    public static void SetDialog(object dialog, bool open) => DomSetDialog(H(dialog), open ? 1 : 0);

    public static void ShowSnackbar(object element, int milliseconds) => DomShowSnackbar(H(element), milliseconds);

    public static void HideSnackbar(object element) => DomHideSnackbar(H(element));

    public static Subscription BindMenu(object trigger, object menu)
    {
        var listener = DomBindMenu(H(trigger), H(menu));
        return new Subscription(() => DomOff(listener));
    }

    public static void CloseMenu(object menu) => DomCloseMenu(H(menu));

    public static Subscription BindContextMenu(object target, object menu)
    {
        var listener = DomBindContextMenu(H(target), H(menu));
        return new Subscription(() => DomOff(listener));
    }

    public static Subscription BindDialogBackdrop(object dialog)
    {
        var listener = DomBindDialogBackdrop(H(dialog), null, 0);
        return new Subscription(() => DomOff(listener));
    }

    public static Subscription BindDialogBackdrop(object dialog, Action onBackdrop)
    {
        var id = Callbacks.Add(onBackdrop);
        var listener = DomBindDialogBackdrop(H(dialog), &InvokeAction, id);
        return new Subscription(() =>
        {
            DomOff(listener);
            Callbacks.Remove(id);
        });
    }

    public static Subscription BindOutside(object panel, object except)
    {
        var listener = DomBindOutside(H(panel), H(except));
        return new Subscription(() => DomOff(listener));
    }

    public static string[] FileNames(object input)
    {
        var handle = H(input);
        var text = Resolve(Read(DomFileNames(handle)), DomNeeded(), () => Read(DomFileNames(handle)));
        return text.Split('\n', StringSplitOptions.RemoveEmptyEntries);
    }

    public static string[] FileInfo(object input)
    {
        var handle = H(input);
        var text = Resolve(Read(DomFileInfo(handle)), DomNeeded(), () => Read(DomFileInfo(handle)));
        return text.Split('\n', StringSplitOptions.RemoveEmptyEntries);
    }

    public static void ClearFile(object input) => DomClearFile(H(input));

    public static bool AudioLoad(object audio, object input) => DomAudioLoad(H(audio), H(input)) != 0;

    public static void AudioPlay(object audio) => DomAudioPlay(H(audio));

    public static void AudioPause(object audio) => DomAudioPause(H(audio));

    public static void AudioStop(object audio) => DomAudioStop(H(audio));

    public static bool Validate(object form) => DomValidate(H(form)) != 0;

    public static void Reset(object form) => DomReset(H(form));

    public static void ScrollTop() => DomScrollTop();

    public static string Hash()
    {
        var text = Read(DomHash());
        return Resolve(text, DomNeeded(), () => Read(DomHash()));
    }

    public static Subscription OnHashChange(Action handler)
    {
        var id = Callbacks.Add(handler);
        var listener = DomOnHashChange(&InvokeAction, id);
        return new Subscription(() =>
        {
            DomOff(listener);
            Callbacks.Remove(id);
        });
    }

    public static void SetHash(string hash)
    {
        var a = Utf8(hash);
        try { DomSetHash(a); }
        finally { NativeMemory.Free(a); }
    }

    public static string Path()
    {
        var text = Read(DomPath());
        return Resolve(text, DomNeeded(), () => Read(DomPath()));
    }

    public static string BaseUrl()
    {
        var text = Read(DomBaseUrl());
        return Resolve(text, DomNeeded(), () => Read(DomBaseUrl()));
    }

    public static void SetTitle(string title)
    {
        var a = Utf8(title);
        try { DomSetTitle(a); }
        finally { NativeMemory.Free(a); }
    }

    [UnmanagedCallersOnly]
    private static void InvokeAction(int id)
    {
        if (Callbacks.Actions.TryGetValue(id, out var handler)) handler();
    }

    [UnmanagedCallersOnly]
    private static void InvokeValue(int id, byte* text)
    {
        if (Callbacks.Values.TryGetValue(id, out var handler)) handler(Read(text));
    }

    [UnmanagedCallersOnly]
    private static void InvokeChecked(int id, int value)
    {
        if (Callbacks.Checked.TryGetValue(id, out var handler)) handler(value != 0);
    }

    [DllImport(Library, EntryPoint = "dom_init")] private static extern void DomInit(byte* scratch, int size);
    [DllImport(Library, EntryPoint = "dom_log")] private static extern void DomLog(byte* text);
    [DllImport(Library, EntryPoint = "dom_error")] private static extern void DomError(byte* text);
    [DllImport(Library, EntryPoint = "dom_needed")] private static extern int DomNeeded();
    [DllImport(Library, EntryPoint = "dom_set_start")] private static extern void DomSetStart(delegate* unmanaged<void> start);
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
    [DllImport(Library, EntryPoint = "dom_insertAfter")] private static extern void DomInsertAfter(int parent, int child, int reference);
    [DllImport(Library, EntryPoint = "dom_insertBefore")] private static extern void DomInsertBefore(int parent, int child, int reference);
    [DllImport(Library, EntryPoint = "dom_sortTable")] private static extern void DomSortTable(int table, int column, int ascending);
    [DllImport(Library, EntryPoint = "dom_appendToBody")] private static extern void DomAppendToBody(int element);
    [DllImport(Library, EntryPoint = "dom_release")] private static extern void DomRelease(int element, delegate* unmanaged<int, void> forget);
    [DllImport(Library, EntryPoint = "dom_detach")] private static extern void DomDetach(int element);
    [DllImport(Library, EntryPoint = "dom_mount")] private static extern void DomMount(byte* selector, int element);
    [DllImport(Library, EntryPoint = "dom_remove")] private static extern void DomRemove(int element);
    [DllImport(Library, EntryPoint = "dom_on")] private static extern int DomOn(int element, byte* eventName, delegate* unmanaged<int, void> callback, int id);
    [DllImport(Library, EntryPoint = "dom_onValue")] private static extern int DomOnValue(int element, byte* eventName, delegate* unmanaged<int, byte*, void> callback, int id);
    [DllImport(Library, EntryPoint = "dom_onData")] private static extern int DomOnData(int element, byte* eventName, delegate* unmanaged<int, byte*, void> callback, int id);
    [DllImport(Library, EntryPoint = "dom_onChecked")] private static extern int DomOnChecked(int element, byte* eventName, delegate* unmanaged<int, int, void> callback, int id);
    [DllImport(Library, EntryPoint = "dom_onOpen")] private static extern int DomOnOpen(int element, byte* eventName, delegate* unmanaged<int, int, void> callback, int id);
    [DllImport(Library, EntryPoint = "dom_onEnter")] private static extern int DomOnEnter(int element, delegate* unmanaged<int, void> callback, int id);
    [DllImport(Library, EntryPoint = "dom_onSubmit")] private static extern int DomOnSubmit(int form, delegate* unmanaged<int, void> callback, int id);
    [DllImport(Library, EntryPoint = "dom_onKey")] private static extern int DomOnKey(int element, delegate* unmanaged<int, byte*, void> callback, int id);
    [DllImport(Library, EntryPoint = "dom_after")] private static extern void DomAfter(int ms, delegate* unmanaged<int, void> callback, int id);
    [DllImport(Library, EntryPoint = "dom_post")] private static extern void DomPost(delegate* unmanaged<int, void> callback, int id);
    public static void PostToMainThread(delegate* unmanaged<int, void> callback) => DomPost(callback, 0);
    [DllImport(Library, EntryPoint = "dom_fetch")] private static extern void DomFetch(byte* method, byte* url, byte* headers, byte* body, int bodyLength, int cookie, int id, void* callback);
    [DllImport(Library, EntryPoint = "dom_fetchRead")] private static extern int DomFetchRead(int id, byte* buffer, int capacity);
    [DllImport(Library, EntryPoint = "dom_fetchHeaders")] private static extern byte* DomFetchHeaders(int id);
    [DllImport(Library, EntryPoint = "dom_fetchCancel")] private static extern void DomFetchCancel(int id);
    [DllImport(Library, EntryPoint = "dom_fetchClose")] private static extern void DomFetchClose(int id);
    [DllImport(Library, EntryPoint = "dom_virtualList")] private static extern void DomVirtualList(int items, int count, int hint, delegate* unmanaged<int, int, void> callback, int id);
    [DllImport(Library, EntryPoint = "dom_getValue")] private static extern byte* DomGetValue(int element);
    [DllImport(Library, EntryPoint = "dom_setValue")] private static extern void DomSetValue(int element, byte* value);
    [DllImport(Library, EntryPoint = "dom_getChecked")] private static extern int DomGetChecked(int element);
    [DllImport(Library, EntryPoint = "dom_setChecked")] private static extern void DomSetChecked(int element, int value);
    [DllImport(Library, EntryPoint = "dom_setDisabled")] private static extern void DomSetDisabled(int element, int value);
    [DllImport(Library, EntryPoint = "dom_focus")] private static extern void DomFocus(int element);
    [DllImport(Library, EntryPoint = "dom_focusHeading")] private static extern void DomFocusHeading();
    [DllImport(Library, EntryPoint = "dom_scrollToId")] private static extern void DomScrollToId(byte* id);
    [DllImport(Library, EntryPoint = "dom_scrollIntoView")] private static extern void DomScrollIntoView(int element);
    [DllImport(Library, EntryPoint = "dom_scrollTopOf")] private static extern int DomScrollTopOf(int element);
    [DllImport(Library, EntryPoint = "dom_clientHeightOf")] private static extern int DomClientHeightOf(int element);
    [DllImport(Library, EntryPoint = "dom_scrollHeightOf")] private static extern int DomScrollHeightOf(int element);
    [DllImport(Library, EntryPoint = "dom_scrollToEnd")] private static extern void DomScrollToEnd(int element);
    [DllImport(Library, EntryPoint = "dom_scrollBy")] private static extern void DomScrollBy(int element, int left, int top);
    [DllImport(Library, EntryPoint = "dom_childHeights")] private static extern byte* DomChildHeights(int element);
    [DllImport(Library, EntryPoint = "dom_setTheme")] private static extern void DomSetTheme(byte* theme);
    [DllImport(Library, EntryPoint = "dom_setAccent")] private static extern void DomSetAccent(byte* accent);
    [DllImport(Library, EntryPoint = "dom_setControlSize")] private static extern void DomSetControlSize(byte* size);
    [DllImport(Library, EntryPoint = "dom_setThemeOption")] private static extern void DomSetThemeOption(byte* name, byte* value);
    [DllImport(Library, EntryPoint = "dom_getStorage")] private static extern byte* DomGetStorage(byte* key);
    [DllImport(Library, EntryPoint = "dom_setStorage")] private static extern void DomSetStorage(byte* key, byte* value);
    [DllImport(Library, EntryPoint = "dom_setDialog")] private static extern void DomSetDialog(int dialog, int open);
    [DllImport(Library, EntryPoint = "dom_showSnackbar")] private static extern void DomShowSnackbar(int element, int milliseconds);
    [DllImport(Library, EntryPoint = "dom_hideSnackbar")] private static extern void DomHideSnackbar(int element);
    [DllImport(Library, EntryPoint = "dom_bindMenu")] private static extern int DomBindMenu(int trigger, int menu);
    [DllImport(Library, EntryPoint = "dom_closeMenu")] private static extern void DomCloseMenu(int menu);
    [DllImport(Library, EntryPoint = "dom_bindContextMenu")] private static extern int DomBindContextMenu(int target, int menu);
    [DllImport(Library, EntryPoint = "dom_bindOutside")] private static extern int DomBindOutside(int panel, int except);
    [DllImport(Library, EntryPoint = "dom_bindDialogBackdrop")] private static extern int DomBindDialogBackdrop(int dialog, delegate* unmanaged<int, void> callback, int id);
    [DllImport(Library, EntryPoint = "dom_fileNames")] private static extern byte* DomFileNames(int input);
    [DllImport(Library, EntryPoint = "dom_fileInfo")] private static extern byte* DomFileInfo(int input);
    [DllImport(Library, EntryPoint = "dom_clearFile")] private static extern void DomClearFile(int input);
    [DllImport(Library, EntryPoint = "dom_audioLoad")] private static extern int DomAudioLoad(int audio, int input);
    [DllImport(Library, EntryPoint = "dom_audioPlay")] private static extern void DomAudioPlay(int audio);
    [DllImport(Library, EntryPoint = "dom_audioPause")] private static extern void DomAudioPause(int audio);
    [DllImport(Library, EntryPoint = "dom_audioStop")] private static extern void DomAudioStop(int audio);
    [DllImport(Library, EntryPoint = "dom_validate")] private static extern int DomValidate(int form);
    [DllImport(Library, EntryPoint = "dom_reset")] private static extern void DomReset(int form);
    [DllImport(Library, EntryPoint = "dom_scrollTop")] private static extern void DomScrollTop();
    [DllImport(Library, EntryPoint = "dom_hash")] private static extern byte* DomHash();
    [DllImport(Library, EntryPoint = "dom_onHashChange")] private static extern int DomOnHashChange(delegate* unmanaged<int, void> callback, int id);
    [DllImport(Library, EntryPoint = "dom_setHash")] private static extern void DomSetHash(byte* hash);
    [DllImport(Library, EntryPoint = "dom_path")] private static extern byte* DomPath();
    [DllImport(Library, EntryPoint = "dom_baseUrl")] private static extern byte* DomBaseUrl();
    [DllImport(Library, EntryPoint = "dom_setTitle")] private static extern void DomSetTitle(byte* title);
    [DllImport(Library, EntryPoint = "dom_copyText")] private static extern int DomCopyText(byte* text);

    internal static bool CopyText(string text)
    {
        var a = Utf8(text);
        return DomCopyText(a) != 0;
    }

    [DllImport(Library, EntryPoint = "dom_saveText")]
    private static extern int DomSaveText(byte* fileName, byte* text, byte* mime);

    internal static bool SaveText(string fileName, string text, string mime)
    {
        var a = Utf8(fileName);
        var b = Utf8(text);
        var c = Utf8(mime);
        try { return DomSaveText(a, b, c) != 0; }
        finally
        {
            NativeMemory.Free(a);
            NativeMemory.Free(b);
            NativeMemory.Free(c);
        }
    }

    [DllImport(Library, EntryPoint = "dom_off")] private static extern void DomOff(int id);
}

/// <summary>The C# handlers the page can call. A listener keeps its id here.</summary>
internal static class Callbacks
{
    public static readonly System.Collections.Generic.Dictionary<int, Action> Actions = new();
    public static readonly System.Collections.Generic.Dictionary<int, Action<string>> Values = new();
    public static readonly System.Collections.Generic.Dictionary<int, Action<bool>> Checked = new();
    private static int _next;

    public static int Add(Action handler)
    {
        var id = ++_next;
        Actions[id] = handler;
        return id;
    }

    public static int Add(Action<string> handler)
    {
        var id = ++_next;
        Values[id] = handler;
        return id;
    }

    public static int Add(Action<bool> handler)
    {
        var id = ++_next;
        Checked[id] = handler;
        return id;
    }

    // A disposed listener drops its handler here. Without this the table kept
    // every dialog button and toast handler for the life of the page.
    public static void Remove(int id)
    {
        Actions.Remove(id);
        Values.Remove(id);
        Checked.Remove(id);
    }
}
