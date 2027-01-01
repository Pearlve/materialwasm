using System;
using System.Collections.Generic;
using System.Text;

namespace MaterialWasm;

/// <summary>An element that lives in memory instead of the page.</summary>
public sealed class TestElement
{
    public TestElement(string tag) => Tag = tag;

    public string Tag { get; }

    public List<TestElement> Children { get; } = new();

    public Dictionary<string, string> Attributes { get; } = new();

    public Dictionary<string, string> Styles { get; } = new();

    public HashSet<string> Classes { get; } = new();

    public string Text { get; set; } = string.Empty;

    public string Html { get; set; } = string.Empty;

    public string Value { get; set; } = string.Empty;

    public List<PickedFile> Files { get; } = new();

    public string Source { get; set; } = string.Empty;

    public bool Playing { get; set; }

    public double CurrentTime { get; set; }

    public bool Checked { get; set; }

    public bool Disabled { get; set; }

    public bool Removed { get; set; }

    public TestElement? Parent { get; set; }

    /// <summary>How many writes the element received, so a test can prove one did not happen.</summary>
    public int Writes { get; set; }

    /// <summary>How many times the element moved to a new place, so a test can count moves.</summary>
    public int Moves { get; set; }

    /// <summary>How many times the element took the focus, so a test can follow a move.</summary>
    public int FocusCount { get; set; }

    public List<Action> Clicks { get; } = new();

    /// <summary>The handlers of an event that carries its own fields.</summary>
    public List<Action<string>> Events { get; } = new();

    public List<Action<string>> ValueChanges { get; } = new();

    public List<Action<bool>> CheckedChanges { get; } = new();

    public List<Action<bool>> OpenChanges { get; } = new();

    public bool HasClass(string name) => Classes.Contains(name);

    /// <summary>The first descendant with this tag name, or null.</summary>
    public TestElement? Find(string tag)
    {
        foreach (var child in Children)
        {
            if (child.Tag == tag) return child;
            var found = child.Find(tag);
            if (found is not null) return found;
        }

        return null;
    }

    /// <summary>The first descendant that has this class, or null.</summary>
    public TestElement? FindByClass(string className)
    {
        foreach (var child in Children)
        {
            if (child.HasClass(className)) return child;
            var found = child.FindByClass(className);
            if (found is not null) return found;
        }

        return null;
    }

    /// <summary>Every descendant, in document order.</summary>
    public List<TestElement> Descendants()
    {
        var all = new List<TestElement>();
        Collect(this, all);
        return all;
    }

    private static void Collect(TestElement element, List<TestElement> into)
    {
        foreach (var child in element.Children)
        {
            into.Add(child);
            Collect(child, into);
        }
    }

    /// <summary>Calls the click handlers, as a user click would.</summary>
    public void Click()
    {
        foreach (var handler in Clicks.ToArray()) handler();
    }

    /// <summary>
    /// Calls the click handlers at a place on the page, as a click with the mouse
    /// there would. The handler reads the place from the fields of the event.
    /// </summary>
    public void ClickAt(long x, long y)
    {
        var data = "type=click\nclientX=" + x + "\nclientY=" + y;
        foreach (var handler in Events.ToArray()) handler(data);
    }

    /// <summary>Gives a value event a new value, as typing or a pick would.</summary>
    public void Input(string value)
    {
        Value = value;
        foreach (var handler in ValueChanges.ToArray()) handler(value);

        // A listener that takes the fields of the event reads the value from them.
        var data = "type=input\nvalue=" + value;
        foreach (var handler in Events.ToArray()) handler(data);
    }

    /// <summary>Gives a check event a new state, as a click on a box would.</summary>
    public void Change(bool value)
    {
        Checked = value;
        foreach (var handler in CheckedChanges.ToArray()) handler(value);
    }

    /// <summary>
    /// Gives a change event on a check box its new state, with the fields the
    /// page reads: the box says it is a check, and what it holds now.
    /// </summary>
    public void Check(bool value)
    {
        Checked = value;
        var data = "type=change\nvalue=" + (value ? "true" : "false") + "\nfield=checkbox";
        foreach (var handler in Events.ToArray()) handler(data);
    }

    /// <summary>Gives a toggle event a new state, as a click on a summary would.</summary>
    public void Toggle(bool open)
    {
        foreach (var handler in OpenChanges.ToArray()) handler(open);

        // A listener that takes the fields of the event reads the state from them.
        var data = "type=toggle\nopen=" + (open ? 1 : 0);
        foreach (var handler in Events.ToArray()) handler(data);
    }
}

/// <summary>
/// The back end that a build normally supplies. The test project compiles this
/// file in place of the NetWasm and ahead-of-time back ends, so the node and the
/// bindings run with no page.
///
/// A removed element still accepts writes here. The page drops them, and that
/// would hide a binding that never stopped, so the test must see the write.
/// </summary>
internal static class DomBackend
{
    private static TestElement Live(object? handle) => (TestElement)handle!;

    /// <summary>Counts a write and returns the element it went to.</summary>
    private static TestElement Write(object? handle)
    {
        var element = Live(handle);
        element.Writes++;
        return element;
    }

    /// <summary>Keeps a handler, so a test can fire it. Dispose takes it back.</summary>
    private static Subscription Listen<T>(List<T> handlers, T handler)
    {
        handlers.Add(handler);
        return new Subscription(() => handlers.Remove(handler));
    }

    private static Subscription None() => new(() => { });

    /// <summary>
    /// Every element the page made, so a test can look one up by its tag. The
    /// list belongs to the thread of the test: two test classes run side by side,
    /// and one shared list made a count of one test wrong at random.
    /// </summary>
    [ThreadStatic]
    private static List<TestElement>? _created;

    internal static List<TestElement> Created => _created ??= new List<TestElement>();

    /// <summary>
    /// The row makers of the long lists. The list belongs to the thread too, so a
    /// test sees only the row makers it made.
    /// </summary>
    [ThreadStatic]
    private static RowTable? _rows;

    internal static RowTable Rows => _rows ??= new RowTable();

    internal static object Create(string tag, string className)
    {
        var element = new TestElement(tag);
        if (!string.IsNullOrEmpty(className))
        {
            foreach (var part in className.Split(' ', StringSplitOptions.RemoveEmptyEntries))
                element.Classes.Add(part);
        }
        Created.Add(element);
        return element;
    }

    internal static void AddClass(object element, string name) => Write(element).Classes.Add(name);

    internal static void RemoveClass(object element, string name) => Write(element).Classes.Remove(name);

    internal static void ToggleClass(object element, string name, bool on)
    {
        if (on) AddClass(element, name);
        else RemoveClass(element, name);
    }

    internal static bool HasClass(object element, string name) => Live(element).Classes.Contains(name);

    internal static void SetText(object element, string text) => Write(element).Text = text;

    internal static void SetHtml(object element, string html) => Write(element).Html = html;

    internal static void SetAttribute(object element, string name, string value)
    {
        var live = Write(element);

        // A browser drops a select's value when the options are not there yet, so
        // the fake page does the same. The attribute still lands, as setAttribute
        // does on the page, and the renderer sets the value again after the options.
        if (live.Tag == "select" && name == "value" && live.Children.Count > 0) live.Value = value;

        live.Attributes[name] = value;

        if (name == "class")
        {
            live.Classes.Clear();
            foreach (var part in value.Split(' ', StringSplitOptions.RemoveEmptyEntries))
                live.Classes.Add(part);
        }
    }

    internal static void RemoveAttribute(object element, string name)
    {
        var live = Write(element);
        live.Attributes.Remove(name);
        if (name == "class") live.Classes.Clear();
    }

    internal static void SetStyle(object element, string property, string value) =>
        Write(element).Styles[property] = value;

    internal static void Append(object parent, object child) => Attach(parent, child, -1);

    internal static void Prepend(object parent, object child) => Attach(parent, child, 0);

    internal static void InsertAfter(object parent, object child, object reference)
    {
        var live = Live(parent);
        var node = Live(child);
        var moved = ReferenceEquals(node.Parent, live);

        // Take the row out first: the row may sit before the one it follows.
        node.Parent?.Children.Remove(node);
        var at = live.Children.IndexOf(Live(reference));
        live.Children.Insert(at < 0 ? live.Children.Count : at + 1, node);
        node.Parent = live;

        if (moved) node.Moves++;
    }

    internal static void InsertBefore(object parent, object child, object reference)
    {
        var live = Live(parent);
        var node = Live(child);
        var moved = ReferenceEquals(node.Parent, live);

        node.Parent?.Children.Remove(node);
        var at = live.Children.IndexOf(Live(reference));
        live.Children.Insert(at < 0 ? 0 : at, node);
        node.Parent = live;

        if (moved) node.Moves++;
    }

    /// <summary>
    /// Puts a node in a parent, and counts a move only when the node was already
    /// there, so a new row does not look like a moved one.
    /// </summary>
    private static void Attach(object parent, object child, int index)
    {
        var live = Live(parent);
        var node = Live(child);
        var moved = ReferenceEquals(node.Parent, live);

        node.Parent?.Children.Remove(node);
        if (index < 0) live.Children.Add(node);
        else live.Children.Insert(index, node);
        node.Parent = live;

        if (moved) node.Moves++;
    }

    internal static void SortTable(object table, int column, bool ascending) => Write(table);

    internal static void Remove(object element)
    {
        var live = Live(element);

        // The page stops the listener of every element in the subtree, and C#
        // drops each handler, so a parent that leaves takes the handlers of its
        // children with it.
        Free(live);

        live.Parent?.Children.Remove(live);
        live.Parent = null;
        live.Removed = true;

        // A box that leaves the page gives up the row maker of its list.
        Rows.ForgetItems(live);
    }

    /// <summary>Drops every handler of one element and of the elements under it.</summary>
    private static void Free(TestElement element)
    {
        element.Clicks.Clear();
        element.Events.Clear();
        element.ValueChanges.Clear();
        element.CheckedChanges.Clear();
        element.OpenChanges.Clear();

        foreach (var child in element.Children) Free(child);
    }

    /// <summary>
    /// Takes an element off the page and keeps its handlers, as the page does.
    /// The element is not removed: a page may put it back where it was.
    /// </summary>
    internal static void Detach(object element)
    {
        var live = Live(element);
        live.Parent?.Children.Remove(live);
        live.Parent = null;
    }

    internal static Subscription After(int milliseconds, Action handler) => None();

    /// <summary>One request that the page made, so a test can read what it sent.</summary>
    internal sealed class FetchCall
    {
        public string Method { get; init; } = string.Empty;

        public string Url { get; init; } = string.Empty;

        public string? Body { get; init; }

        public bool Cookie { get; init; }

        public string? Token { get; init; }
    }

    [ThreadStatic]
    private static List<FetchCall>? _fetches;

    /// <summary>Every request the page made, in the order it made them.</summary>
    internal static List<FetchCall> Fetches => _fetches ??= new List<FetchCall>();

    /// <summary>
    /// The answer the page gives a request. A request with no answer fails, as a
    /// request with no network does.
    /// </summary>
    internal static Func<FetchCall, (int Status, string Body)>? Answer { get; set; }

    private static FetchCall Record(string method, string url, string? body, bool cookie, string? token)
    {
        var call = new FetchCall
        {
            Method = method,
            Url = url,
            Body = body,
            Cookie = cookie,
            Token = token,
        };

        Fetches.Add(call);
        return call;
    }

    internal static void Fetch(string method, string url, string? body, bool cookie, string? token,
                               Action<int, string> done)
    {
        var call = Record(method, url, body, cookie, token);

        if (Answer is null)
        {
            done(0, string.Empty);
            return;
        }

        var answer = Answer(call);
        done(answer.Status, answer.Body);
    }

    internal static void FetchBytes(string method, string url, string? body, bool cookie, string? token,
                                    Action<int, byte[], string> done)
    {
        var call = Record(method, url, body, cookie, token);

        if (Answer is null)
        {
            done(0, Array.Empty<byte>(), string.Empty);
            return;
        }

        var answer = Answer(call);
        done(answer.Status, Encoding.UTF8.GetBytes(answer.Body ?? string.Empty), string.Empty);
    }

    internal static Subscription On(object element, string eventName, Action handler) =>
        Listen(Live(element).Clicks, handler);

    /// <summary>
    /// A listener that gives its handler the fields of the event. A plain click
    /// gives the fields of a click at the corner of the page, so a test that only
    /// presses the button needs no place.
    /// </summary>
    internal static Subscription OnData(object element, string eventName, Action<string> handler)
    {
        var live = Live(element);
        void Press() => handler("type=click\nclientX=0\nclientY=0");

        live.Clicks.Add(Press);
        live.Events.Add(handler);

        return new Subscription(() =>
        {
            live.Clicks.Remove(Press);
            live.Events.Remove(handler);
        });
    }

    internal static Subscription OnValue(object element, string eventName, Action<string> handler) =>
        Listen(Live(element).ValueChanges, handler);

    internal static Subscription OnChecked(object element, string eventName, Action<bool> handler) =>
        Listen(Live(element).CheckedChanges, handler);

    internal static Subscription OnOpen(object element, string eventName, Action<bool> handler) =>
        Listen(Live(element).OpenChanges, handler);

    internal static Subscription OnEnter(object element, Action handler) => None();

    internal static Subscription OnSubmit(object form, Action handler) => None();

    internal static Subscription OnKey(object element, Action<string> handler) => None();

    internal static string GetValue(object element) => Live(element).Value;

    internal static void SetValue(object element, string value) => Write(element).Value = value;

    internal static bool GetChecked(object element) => Live(element).Checked;

    internal static void SetChecked(object element, bool value) => Write(element).Checked = value;

    internal static void SetDisabled(object element, bool value) => Write(element).Disabled = value;

    internal static void Focus(object element) => Live(element).FocusCount++;

    internal static void FocusHeading()
    {
        foreach (var root in Mounted)
        {
            if (root.Removed) continue;
            var heading = Heading(root);
            if (heading is null) continue;
            if (!heading.Attributes.ContainsKey("tabindex")) SetAttribute(heading, "tabindex", "-1");
            heading.FocusCount++;
            return;
        }
    }

    private static TestElement? Heading(TestElement element)
    {
        if (element.Removed) return null;
        if (element.Tag == "h1" || element.Tag == "h2" || element.Tag == "h3"
            || element.Tag == "h4" || element.Tag == "h5" || element.Tag == "h6") return element;
        foreach (var child in element.Children)
        {
            var heading = Heading(child);
            if (heading is not null) return heading;
        }

        return null;
    }

    internal static void ScrollIntoView(object element) { }

    internal static int ScrollTopOf(object element) => 0;

    internal static int ClientHeightOf(object element) => 0;

    internal static int ScrollHeightOf(object element) => 0;

    internal static void ScrollToEnd(object element) { }

    internal static void ScrollBy(object element, int left, int top) { }

    internal static int[] ChildHeights(object element) => Array.Empty<int>();

    internal static void SetDialog(object dialog, bool open) { }

    internal static void ShowSnackbar(object element, int milliseconds) { }

    internal static void HideSnackbar(object element) { }

    internal static void CloseMenu(object menu) { }

    internal static string[] FileNames(object input)
    {
        var files = Live(input).Files;
        var names = new string[files.Count];
        for (var i = 0; i < files.Count; i++) names[i] = files[i].Name;
        return names;
    }

    internal static string[] FileInfo(object input)
    {
        var files = Live(input).Files;
        var lines = new string[files.Count];
        for (var i = 0; i < files.Count; i++)
            lines[i] = files[i].Name + "\t" + files[i].Size + "\t" + files[i].Type;
        return lines;
    }

    internal static void ClearFile(object input)
    {
        var live = Write(input);
        live.Files.Clear();
        live.Value = string.Empty;
    }

    internal static bool AudioLoad(object audio, object input)
    {
        var live = Write(audio);
        live.Playing = false;
        live.CurrentTime = 0;
        live.Source = string.Empty;

        var files = Live(input).Files;
        for (var i = 0; i < files.Count; i++)
        {
            var type = (files[i].Type ?? string.Empty).ToLowerInvariant();
            var name = (files[i].Name ?? string.Empty).ToLowerInvariant();
            if (!type.StartsWith("audio/", StringComparison.Ordinal) &&
                !name.EndsWith(".mp3", StringComparison.Ordinal) && !name.EndsWith(".wav", StringComparison.Ordinal) &&
                !name.EndsWith(".ogg", StringComparison.Ordinal) && !name.EndsWith(".oga", StringComparison.Ordinal) &&
                !name.EndsWith(".m4a", StringComparison.Ordinal) && !name.EndsWith(".aac", StringComparison.Ordinal) &&
                !name.EndsWith(".flac", StringComparison.Ordinal) && !name.EndsWith(".opus", StringComparison.Ordinal) &&
                !name.EndsWith(".weba", StringComparison.Ordinal) && !name.EndsWith(".mid", StringComparison.Ordinal) &&
                !name.EndsWith(".midi", StringComparison.Ordinal)) continue;
            live.Source = files[i].Name;
            return true;
        }
        return false;
    }

    internal static void AudioPlay(object audio)
    {
        var live = Write(audio);
        if (live.Source.Length > 0) live.Playing = true;
    }

    internal static void AudioPause(object audio) => Write(audio).Playing = false;

    internal static void AudioStop(object audio)
    {
        var live = Write(audio);
        live.Playing = false;
        live.CurrentTime = 0;
    }

    internal static bool Validate(object form) => true;

    internal static void Reset(object form) => ResetFiles(Live(form));

    /// <summary>A reset clears each file input and sends its change event.</summary>
    private static void ResetFiles(TestElement element)
    {
        foreach (var child in element.Children.ToArray())
        {
            if (child.Tag == "input" && child.Attributes.TryGetValue("type", out var type) && type == "file")
            {
                if (child.Files.Count == 0 && child.Value.Length == 0) continue;
                child.Files.Clear();
                child.Value = string.Empty;
                child.Click();
                foreach (var handler in child.ValueChanges.ToArray()) handler(string.Empty);
                continue;
            }
            ResetFiles(child);
        }
    }

    internal static Subscription BindMenu(object trigger, object menu) => None();

    internal static Subscription BindContextMenu(object target, object menu) => None();

    internal static Subscription BindOutside(object panel, object except) => None();

    internal static Subscription BindDialogBackdrop(object dialog) => None();

    internal static Subscription BindDialogBackdrop(object dialog, Action onBackdrop) => None();

    [ThreadStatic]
    private static List<TestElement>? _mounted;

    internal static List<TestElement> Mounted => _mounted ??= new List<TestElement>();

    internal static void Mount(string selector, object element)
    {
        var live = Live(element);
        if (!Mounted.Contains(live)) Mounted.Add(live);
    }

    internal static void AppendToBody(object element) { }

    internal static void ScrollTo(string id) { }

    /// <summary>A list with no page makes no row until the page asks for one.</summary>
    internal static Subscription VirtualList(object items, int count, int hint, System.Func<int, object> row)
    {
        var id = Rows.Add(items, row);
        return new Subscription(() => Rows.Forget(id));
    }

    [ThreadStatic]
    private static int _scrollTops;

    internal static int ScrollTops
    {
        get => _scrollTops;
        set => _scrollTops = value;
    }

    internal static void ScrollTop() => _scrollTops++;

    [ThreadStatic]
    private static string? _hash;

    [ThreadStatic]
    private static System.Collections.Generic.List<System.Action>? _hashListeners;

    internal static string Hash() => _hash ?? string.Empty;

    internal static Subscription OnHashChange(System.Action handler)
    {
        var listeners = _hashListeners ??= new System.Collections.Generic.List<System.Action>();
        listeners.Add(handler);
        return new Subscription(() => listeners.Remove(handler));
    }

    internal static void SetHash(string hash)
    {
        _hash = hash;
        if (_hashListeners is null) return;
        foreach (var handler in _hashListeners.ToArray()) handler();
    }

    internal static string Path() => string.Empty;

    internal static string BaseUrl() => "http://localhost/";

    internal static string Theme { get; private set; } = "";

    internal static void SetTheme(string theme) => Theme = theme;

    internal static string Accent { get; private set; } = "";

    internal static void SetAccent(string accent) => Accent = accent;

    internal static Dictionary<string, string> ThemeOptions { get; } = new();

    internal static void SetThemeOption(string name, string value)
    {
        if (string.IsNullOrEmpty(value)) ThemeOptions.Remove(name);
        else ThemeOptions[name] = value;
    }

    internal static string? LastControlSize { get; private set; }

    internal static void SetControlSize(string size) => LastControlSize = size;

    private static readonly Dictionary<string, string> Storage = new();

    internal static string GetStorage(string key) => Storage.TryGetValue(key, out var value) ? value : string.Empty;

    internal static void SetStorage(string key, string value) => Storage[key] = value;

    internal static void SetTitle(string title) { }

    /// <summary>The lines the page wrote to its console, for one test.</summary>
    [ThreadStatic]
    private static List<string>? _messages;

    internal static List<string> Messages => _messages ??= new List<string>();

    internal static void Error(string text) => Messages.Add("error: " + text);

    internal static bool CopyText(string text) => true;

    internal static bool SaveText(string fileName, string text, string mime) => true;

    /// <summary>Clears the page, the requests, the storage and the console for a new test.</summary>
    internal static void Reset()
    {
        _created?.Clear();
        _fetches?.Clear();
        _messages?.Clear();
        _rows = new RowTable();
        Storage.Clear();
        Answer = null;
        LastControlSize = null;
        Theme = "";
        Accent = "";
        ThemeOptions.Clear();
    }
}

/// <summary>One request that a test app made, in a form a test can read.</summary>
public sealed record TestFetch(string Method, string Url, string? Body, bool Cookie, string? Token);

/// <summary>
/// The public in-memory page for user tests: no browser, no WebAssembly module.
/// The test project compiles the library sources with <see cref="TestDom"/> in
/// place of the browser back end, then builds nodes and fires events as a page
/// does.
/// </summary>
public static class TestDom
{
    /// <summary>Clears the page, requests, storage, console and environment.</summary>
    public static void Reset() => DomBackend.Reset();

    /// <summary>Every element made since the last reset, in creation order.</summary>
    public static IReadOnlyList<TestElement> Created => DomBackend.Created;

    /// <summary>The in-memory element behind a <see cref="DomNode"/> or a raw handle.</summary>
    public static TestElement Element(DomNode node) => (TestElement)node.Handle;

    /// <summary>The in-memory element behind a raw handle.</summary>
    public static TestElement Element(object handle) => (TestElement)handle;

    /// <summary>Every request the app sent since the last reset.</summary>
    public static IReadOnlyList<TestFetch> Fetches
    {
        get
        {
            var list = new List<TestFetch>();
            foreach (var call in DomBackend.Fetches)
            {
                list.Add(new TestFetch(call.Method, call.Url, call.Body, call.Cookie, call.Token));
            }

            return list;
        }
    }

    /// <summary>The answer to each request. Set null to make every request fail.</summary>
    public static Func<TestFetch, (int Status, string Body)>? Answer
    {
        set
        {
            if (value is null)
            {
                DomBackend.Answer = null;
                return;
            }

            DomBackend.Answer = call => value(new TestFetch(call.Method, call.Url, call.Body, call.Cookie, call.Token));
        }
    }

    /// <summary>Lines the app wrote to its console since the last reset.</summary>
    public static IReadOnlyList<string> Messages => DomBackend.Messages;

    /// <summary>The last control size written to the page, or null.</summary>
    public static string? LastControlSize => DomBackend.LastControlSize;

    /// <summary>The last scheme written to the page, or an empty string.</summary>
    public static string Theme => DomBackend.Theme;

    /// <summary>The last accent name written to the page, or an empty string.</summary>
    public static string Accent => DomBackend.Accent;

    /// <summary>The theme options set on the page, such as density or direction.</summary>
    public static IReadOnlyDictionary<string, string> ThemeOptions => DomBackend.ThemeOptions;

    /// <summary>A value kept in the in-memory browser storage.</summary>
    public static string Storage(string key) => DomBackend.GetStorage(key);

    /// <summary>Puts a value in the in-memory browser storage.</summary>
    public static void SetStorage(string key, string value) => DomBackend.SetStorage(key, value);
}
