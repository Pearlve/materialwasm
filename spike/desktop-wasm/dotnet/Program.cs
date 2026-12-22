using System.Diagnostics;
using System.Security.Cryptography;
using System.Text;
using Wasmtime;

// Loads a MaterialWasm AOT .wasm in Wasmtime with stub dom_* imports.
// No browser, no DOM: each dom_* call is recorded and answered with a safe value.
//
// Usage: DesktopHost <app.wasm>

if (args.Length < 1)
{
    Console.WriteLine("usage: DesktopHost <app.wasm>");
    return 2;
}

var host = new Host();

var config = new Config();
config.WithExceptions(true);
using var engine = new Engine(config);
using var module = Module.FromFile(engine, args[0]);
using var store = new Store(engine);
store.SetWasiConfiguration(new WasiConfiguration()
    .WithArg("materialaotrazorsite.wasm")
    .WithInheritedStandardOutput()
    .WithInheritedStandardError());

using var linker = new Linker(engine);

// WASI preview 1, as far as this module asks for it: arguments, environment
// (empty) and the three standard streams. fd_write goes to this process's stdout.
var wasiOutput = Console.OpenStandardOutput();
linker.DefineFunction("wasi_snapshot_preview1", "environ_sizes_get", (int countPtr, int sizePtr) =>
{
    host.Memory!.WriteInt32(countPtr, 0);
    host.Memory!.WriteInt32(sizePtr, 0);
    return 0;
});
linker.DefineFunction("wasi_snapshot_preview1", "environ_get", (int a, int b) => 0);
linker.DefineFunction("wasi_snapshot_preview1", "fd_close", (int fd) => 0);
linker.DefineFunction("wasi_snapshot_preview1", "fd_seek", (int fd, long offset, int whence, int newOffset) => 0);
linker.DefineFunction("wasi_snapshot_preview1", "fd_pread", (int fd, int iovs, int len, long offset, int nread) => 0);
linker.DefineFunction("wasi_snapshot_preview1", "fd_read", (int fd, int iovs, int len, int nread) =>
{
    host.Memory!.WriteInt32(nread, 0);
    return 0;
});
linker.DefineFunction("wasi_snapshot_preview1", "fd_write", (int fd, int iovs, int len, int nwritten) =>
{
    var total = 0;
    for (var i = 0; i < len; i++)
    {
        var ptr = host.Memory!.ReadInt32(iovs + i * 8);
        var count = host.Memory!.ReadInt32(iovs + i * 8 + 4);
        if (count <= 0) continue;
        wasiOutput.Write(host.Memory!.GetSpan(ptr, count));
        total += count;
    }
    wasiOutput.Flush();
    host.Memory!.WriteInt32(nwritten, total);
    host.Count("fd_write");
    return 0;
});

// The dom_* imports that this build of the module asks for.
linker.DefineFunction("env", "dom_init", (int scratch, int size) => host.Init(scratch, size));
linker.DefineFunction("env", "dom_envValue", (int key) => host.EnvValue(key));
linker.DefineFunction("env", "dom_needed", () => host.Needed);
linker.DefineFunction("env", "dom_log", (int ptr) => host.Log(ptr));
linker.DefineFunction("env", "dom_error", (int ptr) => host.Error(ptr));
linker.DefineFunction("env", "dom_set_start", (int start) => host.SetStart(start));
linker.DefineFunction("env", "dom_create", (int tag, int cls) => host.Create(tag, cls));
linker.DefineFunction("env", "dom_setText", (int el, int text) => host.SetText(el, text));
linker.DefineFunction("env", "dom_setAttr", (int el, int name, int value) => host.Count("dom_setAttr"));
linker.DefineFunction("env", "dom_mount", (int selector, int el) => host.Mount(selector, el));
linker.DefineFunction("env", "dom_after", (int ms, int cb, int id) => host.Timer(cb, id));
linker.DefineFunction("env", "dom_on", (int el, int name, int cb, int id) => host.Sub());
linker.DefineFunction("env", "dom_onKey", (int el, int cb, int id) => host.Sub());
linker.DefineFunction("env", "dom_onOpen", (int el, int name, int cb, int id) => host.Sub());
linker.DefineFunction("env", "dom_onValue", (int el, int name, int cb, int id) => host.Sub());
linker.DefineFunction("env", "dom_onSubmit", (int form, int cb, int id) => host.Sub());
linker.DefineFunction("env", "dom_childHeights", (int el) => host.ChildHeights(el));
linker.DefineFunction("env", "dom_clientHeightOf", (int el) => host.ClientHeight(el));
linker.DefineFunction("env", "dom_scrollHeightOf", (int el) => host.ScrollHeight(el));
linker.DefineFunction("env", "dom_scrollTopOf", (int el) => host.ScrollTop(el));
linker.DefineFunction("env", "dom_getStorage", (int key) => host.Empty("dom_getStorage"));
linker.DefineFunction("env", "dom_copyText", (int text) => 1);
linker.DefineFunction("env", "dom_setTheme", (int ptr) => host.SetTheme(ptr));
linker.DefineFunction("env", "dom_setAccent", (int ptr) => host.SetAccent(ptr));
linker.DefineFunction("env", "dom_setControlSize", (int ptr) => host.Count("dom_setControlSize"));
linker.DefineFunction("env", "dom_setThemeOption", (int a, int b) => host.Count("dom_setThemeOption"));
linker.DefineFunction("env", "dom_setStorage", (int a, int b) => host.Count("dom_setStorage"));
linker.DefineFunction("env", "dom_setValue", (int el, int value) => host.Count("dom_setValue"));
linker.DefineFunction("env", "dom_focus", (int el) => host.Count("dom_focus"));
linker.DefineFunction("env", "dom_prepend", (int parent, int child) => host.Prepend(parent, child));
linker.DefineFunction("env", "dom_insertAfter", (int p, int c, int r) => host.InsertAfter(p, c, r));
linker.DefineFunction("env", "dom_remove", (int el) => host.Count("dom_remove"));
linker.DefineFunction("env", "dom_removeAttr", (int el, int name) => host.Count("dom_removeAttr"));
linker.DefineFunction("env", "dom_release", (int el, int forget) => host.Count("dom_release"));
linker.DefineFunction("env", "dom_off", (int sub) => host.Count("dom_off"));
linker.DefineFunction("env", "dom_scrollTop", () => host.Count("dom_scrollTop"));
linker.DefineFunction("env", "dom_scrollToEnd", (int el) => host.Count("dom_scrollToEnd"));
linker.DefineFunction("env", "dom_fetch",
    (int method, int url, int body, int cookie, int token, int buffer, int capacity, int id, int cb) =>
        host.Fetch(method, url));
linker.DefineFunction("env", "dom_fetchRead", (int id, int buffer, int capacity) => 0);
linker.DefineFunction("env", "dom_fetchHeader", (int id) => 0);
linker.DefineFunction("env", "dom_fetchClose", (int id) => host.Count("dom_fetchClose"));

// The Emscripten and runtime imports.
linker.DefineFunction("env", "abort", () => host.Abort());
linker.DefineFunction("env", "emscripten_get_heap_max", () => 0x7FFFFFFF);
linker.DefineFunction("env", "RhpGetBiasedWasmFunctionIndexForFunctionPointer", (double fptr) => 0);
linker.DefineFunction("env", "RhpGetCurrentBrowserThreadStackTrace", (int shadow, double output, int all) => 0);
linker.DefineFunction("env", "SystemJS_RandomBytes", (int ptr, int len) => host.RandomBytes(ptr, len));
linker.DefineFunction("env", "emscripten_async_call", (int func, int arg, int delay) => host.Timer(func, arg));
linker.DefineFunction("env", "emscripten_date_now", () => (double)DateTimeOffset.UtcNow.ToUnixTimeMilliseconds());
linker.DefineFunction("env", "_emscripten_get_now_is_monotonic", () => 1);
linker.DefineFunction("env", "emscripten_get_now", () => host.NowMs());
linker.DefineFunction("env", "emscripten_resize_heap", (int requested) => host.Resize(requested));
linker.DefineFunction("env", "__syscall_fcntl64", (int a, int b, int c) => -1);
linker.DefineFunction("env", "__syscall_openat", (int a, int b, int c, int d) => -1);
linker.DefineFunction("env", "__syscall_fstat64", (int a, int b) => -1);
linker.DefineFunction("env", "__syscall_stat64", (int a, int b) => -1);
linker.DefineFunction("env", "__syscall_newfstatat", (int a, int b, int c, int d) => -1);
linker.DefineFunction("env", "__syscall_lstat64", (int a, int b) => -1);
linker.DefineFunction("env", "__syscall_getcwd", (int a, int b) => -1);
linker.DefineFunction("env", "__syscall_fadvise64", (int a, long b, long c, int d) => -1);
linker.DefineFunction("env", "__syscall_getdents64", (int a, int b, int c) => -1);
linker.DefineFunction("env", "__syscall_readlinkat", (int a, int b, int c, int d) => -1);
linker.DefineFunction("env", "__syscall_unlinkat", (int a, int b, int c) => -1);

var ok = false;
int? rc = null;
var spent = new Stopwatch();

try
{
    spent.Start();
    var instance = linker.Instantiate(store, module);
    host.Memory = instance.GetMemory("memory")!;
    var table = instance.GetTable("__indirect_function_table")!;
    Console.WriteLine($"[host {host.NowMs(),7:F0} ms] instantiated, memory {host.Memory.GetLength()} bytes");

    instance.GetAction("__wasm_call_ctors")!();
    rc = instance.GetFunction<int, int, int>("__main_argc_argv")!(0, 0);
    Console.WriteLine($"[host {host.NowMs(),7:F0} ms] __main_argc_argv returned {rc}");

    if (host.Start >= 0)
    {
        if (table.GetElement((uint)host.Start) is not Function start)
            throw new InvalidOperationException($"table index {host.Start} is not a function");

        start.Invoke();
        Console.WriteLine($"[host {host.NowMs(),7:F0} ms] start returned");
        ok = true;
    }
    else
    {
        Console.WriteLine("[host] dom_set_start was not called");
    }

    // Run the queued dom_after / emscripten_async_call callbacks, as the page's
    // event loop would.
    var fired = 0;
    while (host.Timers.Count > 0 && fired < 1000)
    {
        var (cb, arg) = host.Timers[0];
        host.Timers.RemoveAt(0);
        if (table.GetElement((uint)cb) is Function fn)
        {
            fn.Invoke(new ValueBox[] { arg });
            fired++;
        }
    }

    Console.WriteLine($"[host {host.NowMs(),7:F0} ms] fired {fired} timer callbacks, {host.Timers.Count} left");
}
catch (Exception ex)
{
    Console.WriteLine($"[host {host.NowMs(),7:F0} ms] TRAP: {ex.GetType().Name}: {ex.Message}");
}

spent.Stop();

Console.WriteLine();
Console.WriteLine("=== report ===");
Console.WriteLine($"module: {args[0]}");
Console.WriteLine($"main return: {rc}");
Console.WriteLine($"start called: {host.Start >= 0}");
Console.WriteLine($"elements created: {host.Elements.Count}");
Console.WriteLine("top tags: " + string.Join(", ", host.Tags.OrderByDescending(k => k.Value).Take(8).Select(k => $"{k.Key} {k.Value}")));
Console.WriteLine($"texts set: {host.Texts.Count}");
Console.WriteLine("mounts: " + string.Join(", ", host.Mounts.Select(m => $"'{m.Selector}' <- element #{m.Element}")));
Console.WriteLine($"theme: {host.Theme}, accent: {host.Accent}");
Console.WriteLine("env reads: " + string.Join(", ", host.EnvReads));
Console.WriteLine("fetch calls: " + string.Join(", ", host.Fetches));
Console.WriteLine($"wasm logs: {host.Logs.Count}, errors: {host.Errors.Count}");
Console.WriteLine("first texts: " + string.Join(" | ", host.Texts.Values.Where(t => t.Length > 0).Take(12)));
Console.WriteLine("call counts: " + string.Join(", ", host.Calls.OrderByDescending(k => k.Value).Take(14).Select(k => $"{k.Key} {k.Value}")));
Console.WriteLine("last dom calls: " + string.Join(" > ", host.Recent));
Console.WriteLine("RESULT: " + (ok ? "STARTED" : "FAILED"));
return ok ? 0 : 1;

sealed class Host
{
    private readonly Stopwatch _clock = Stopwatch.StartNew();

    public Memory? Memory;
    public int Scratch;
    public int Size;
    public int Needed;
    public int Start = -1;
    private int _nextHandle = 1;
    private int _nextSub = 1;

    public readonly Dictionary<int, (string Tag, string Class)> Elements = new();
    public readonly Dictionary<int, string> Texts = new();
    public readonly Dictionary<string, int> Tags = new();
    public readonly Dictionary<string, int> Calls = new();
    public readonly List<(int Cb, int Arg)> Timers = new();
    public readonly List<(string Selector, int Element)> Mounts = new();
    public readonly List<string> Logs = new();
    public readonly List<string> Errors = new();
    public readonly List<string> EnvReads = new();
    public readonly List<string> Fetches = new();
    public string? Theme;
    public string? Accent;

    public readonly Queue<string> Recent = new();

    public double NowMs() => _clock.Elapsed.TotalMilliseconds;

    public void Trace(string text)
    {
        Recent.Enqueue(text);
        if (Recent.Count > 30) Recent.Dequeue();
    }

    public void Count(string name)
    {
        Calls[name] = Calls.GetValueOrDefault(name) + 1;
        Trace(name);
    }

    public string Read(int ptr)
    {
        if (ptr == 0 || Memory is null) return "";
        return Memory.ReadNullTerminatedString(ptr);
    }

    // Copy text into the C# scratch buffer, as dom.js's domWrite does.
    public int Write(string text)
    {
        Needed = 0;
        if (Scratch == 0 || Memory is null) return 0;

        var bytes = Encoding.UTF8.GetBytes(text);
        var room = Size - 1;
        if (bytes.Length > room) Needed = bytes.Length + 1;
        var fit = Math.Min(bytes.Length, room);

        var span = Memory.GetSpan(Scratch, fit + 1);
        bytes.AsSpan(0, fit).CopyTo(span);
        span[fit] = 0;
        return Scratch;
    }

    public void Init(int scratch, int size)
    {
        Scratch = scratch;
        Size = size;
        Count("dom_init");
    }

    // A stub that answers with an empty string.
    public int Empty(string name)
    {
        Count(name);
        return Write("");
    }

    // A stub that answers with zero pixels.
    public int Zero(string name)
    {
        Count(name);
        return 0;
    }

    // The child list of each element, as a browser would keep it.
    public readonly Dictionary<int, List<int>> Children = new();

    public void Prepend(int parent, int child)
    {
        Count("dom_prepend");
        if (!Children.TryGetValue(parent, out var list)) Children[parent] = list = new();
        list.Insert(0, child);
    }

    public void InsertAfter(int parent, int child, int reference)
    {
        Count("dom_insertAfter");
        if (!Children.TryGetValue(parent, out var list)) Children[parent] = list = new();
        var at = list.IndexOf(reference);
        list.Insert(at < 0 ? list.Count : at + 1, child);
    }

    // Each child is 24 px tall; the box shows 800 px.
    public int ChildHeights(int element)
    {
        Count("dom_childHeights");
        var count = Children.TryGetValue(element, out var list) ? list.Count : 0;
        return Write(string.Join("\n", Enumerable.Repeat("24", count)));
    }

    public int ClientHeight(int element)
    {
        Count("dom_clientHeightOf");
        return 800;
    }

    public int ScrollHeight(int element)
    {
        Count("dom_scrollHeightOf");
        return 4000;
    }

    public int ScrollTop(int element)
    {
        Count("dom_scrollTopOf");
        return 0;
    }

    public int EnvValue(int keyPtr)
    {
        var key = Read(keyPtr);
        if (EnvReads.Count < 10) EnvReads.Add(key);
        var value = key is "MODE" or "ENV"
            ? "development"
            : Environment.GetEnvironmentVariable(key) ?? "";
        return Write(value);
    }

    public void Log(int ptr)
    {
        var text = Read(ptr);
        Logs.Add(text);
        Console.WriteLine($"  [wasm log {NowMs(),7:F0} ms] {text}");
    }

    public void Error(int ptr)
    {
        var text = Read(ptr);
        Errors.Add(text);
        Console.WriteLine($"  [wasm ERR {NowMs(),7:F0} ms] {text}");
    }

    public void SetStart(int start)
    {
        Start = start;
        Console.WriteLine($"  [host {NowMs(),7:F0} ms] dom_set_start({start})");
        Trace($"set_start({start})");
    }

    public int Create(int tagPtr, int classPtr)
    {
        var tag = Read(tagPtr);
        var cls = Read(classPtr);
        var handle = _nextHandle++;
        Elements[handle] = (tag, cls);
        Tags[tag] = Tags.GetValueOrDefault(tag) + 1;
        Trace($"create {tag}.{cls} #{handle}");
        return handle;
    }

    public void SetText(int handle, int ptr)
    {
        var text = Read(ptr);
        Texts[handle] = text;
        Count("dom_setText");
        Recent.Enqueue($"  = {text[..Math.Min(text.Length, 40)]}");
        if (Recent.Count > 30) Recent.Dequeue();
    }

    public void Mount(int selectorPtr, int element)
    {
        var selector = Read(selectorPtr);
        Mounts.Add((selector, element));
        Count("dom_mount");
    }

    public void SetTheme(int ptr)
    {
        Theme = Read(ptr);
        Count("dom_setTheme");
    }

    public void SetAccent(int ptr)
    {
        Accent = Read(ptr);
        Count("dom_setAccent");
    }

    public int Sub()
    {
        Count("dom_on");
        return _nextSub++;
    }

    public void Timer(int cb, int arg)
    {
        Count("dom_timer");
        Timers.Add((cb, arg));
    }

    public void Fetch(int methodPtr, int urlPtr)
    {
        var method = Read(methodPtr);
        var url = Read(urlPtr);
        Fetches.Add($"{method} {url}");
        Console.WriteLine($"  [host {NowMs(),7:F0} ms] dom_fetch {method} {url} (no answer)");
    }

    public void Abort()
    {
        Count("abort");
        throw new InvalidOperationException("wasm called env.abort()");
    }

    public int RandomBytes(int ptr, int length)
    {
        if (Memory is not null && length > 0)
            RandomNumberGenerator.Fill(Memory.GetSpan(ptr, length));
        return 0;
    }

    public int Resize(int requested)
    {
        if (Memory is null) return 0;
        var current = Memory.GetLength();
        if (requested <= current) return 1;
        var pages = (requested - current + 65535) / 65536;
        try
        {
            return Memory.Grow(pages) < 0 ? 0 : 1;
        }
        catch
        {
            return 0;
        }
    }
}
