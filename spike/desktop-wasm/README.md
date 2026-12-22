# MaterialWasm .wasm in a desktop process, without a browser

Question: can the `MaterialAotRazorSite` .wasm (built from MaterialAOTWasm) load in
Wasmtime with stub `dom_*` functions and start without a browser?

Short answer: **yes, with two changes to the build and host.** The stock module
does not load in Wasmtime 51, because it uses the legacy wasm exception
instructions that Wasmtime no longer accepts. Built with NativeAOT-LLVM's
emulated exception model, it loads, runs `Main`, runs `Start`, builds and mounts
the whole page, and returns. No DOM exists: every `dom_*` call is a stub that
records the call and answers with a fixed value.

## Files

| File | What it is |
| --- | --- |
| `dotnet/Host.csproj`, `dotnet/Program.cs` | The host: .NET 11 console app with the `Wasmtime` 51.0.2 NuGet package. Defines all 66 imports and prints a report. |
| `build-emulated.sh` | Builds `MaterialAotRazorSite` with `IlcLlvmExceptionHandlingModel=emulated` and copies the .wasm here. |
| `imports.mjs` | Prints the type of every import of a .wasm file (the host must match them). |
| `node-host.mjs` | The same stubs in Node (V8, no browser). V8 accepts the legacy exceptions, so this runs the stock build as a control. |
| `stock.wasm` | The stock build (`bash MaterialAotRazorSite/build.sh`), 3,772,152 bytes. |
| `emulated.wasm` | The emulated-exception build, 4,286,649 bytes. |

## Run it

```bash
# 1. Build the emulated .wasm (the stock build is rejected by Wasmtime 51).
bash spike/desktop-wasm/build-emulated.sh

# 2. Host it in Wasmtime (.NET 11).
cd spike/desktop-wasm/dotnet
dotnet run -c Release -- ../emulated.wasm

# Control: the stock .wasm in Node, with the same stubs.
node spike/desktop-wasm/node-host.mjs spike/desktop-wasm/stock.wasm

# What Wasmtime says about the stock build.
dotnet run -c Release -- ../stock.wasm
```

## What the module imports

66 functions, read with `imports.mjs`:

- **38 `dom_*`** (for this build): `init`, `create`, `setText`, `setAttr`,
  `prepend`, `insertAfter`, `mount`, `on`, `onKey`, `onOpen`, `onValue`,
  `onSubmit`, `after`, `childHeights`, `clientHeightOf`, `scrollHeightOf`,
  `scrollTopOf`, `scrollToEnd`, `scrollTop`, `setTheme`, `setAccent`,
  `setThemeOption`, `setControlSize`, `setValue`, `setStorage`, `getStorage`,
  `focus`, `remove`, `removeAttr`, `release`, `off`, `copyText`, `fetch`,
  `envValue`, `log`, `error`, `needed`, `set_start`.
  The set depends on what the linker keeps; the stock build had 28 different
  `dom_*` names.
- **7 WASI preview 1**: `environ_sizes_get`, `environ_get`, `fd_close`,
  `fd_write`, `fd_read`, `fd_seek`, `fd_pread`.
- **21 Emscripten/runtime**: `abort`, `emscripten_get_heap_max`,
  `emscripten_date_now`, `emscripten_get_now`, `_emscripten_get_now_is_monotonic`,
  `emscripten_async_call`, `emscripten_resize_heap`, `SystemJS_RandomBytes`,
  three `Rhp*` stack-trace helpers, and eleven `__syscall_*` functions.

## Result with Wasmtime 51.0.2 (`emulated.wasm`)

```
[host  980 ms] instantiated, memory 19267584 bytes
  [host 1010 ms] dom_set_start(6417)
[host 1011 ms] __main_argc_argv returned 0
[site] mounted the .razor control site
[host 1179 ms] start returned
elements created: 11132
texts set: 4183
mounts: '#app' <- element #1
theme: light, accent: violet
call counts: dom_setAttr 18989, dom_insertAfter 5609, dom_prepend 5522,
  dom_setText 4183, dom_on 2029, dom_clientHeightOf 35, dom_childHeights 30, ...
RESULT: STARTED
```

So in about 0.2 s after instantiation, the C# `Start()` ran the theme setup, read
local storage, created 11,132 elements (span, div, button, svg, path, a, p,
input), set 4,183 texts starting with `MaterialWasm | Overview | Install | ...`,
mounted the root under `#app`, and returned.

The stock build in Node (V8) gives the same shape: `start returned`,
10,901 elements, 4,045 texts, `#app`, light/violet.

## What the host had to get right

1. **Exceptions.** `Config.WithExceptions(true)` is on (wasm EH), but the stock
   module needs the *legacy* try instruction:
   `legacy_exceptions feature required for try instruction`. Wasmtime 51 has no
   switch for it. NativeAOT-LLVM's other model,
   `-p:IlcLlvmExceptionHandlingModel=emulated`, removes those instructions. That
   needs `WasmEnableExceptionHandling=false`; in turn the SDK then asks for the
   `wasm-tools-net10` workload (NETSDK1147), which `UsingBrowserRuntimeWorkload=false`
   stops. See   `build-emulated.sh`.
   The emulated model catches C# exceptions by saving stack state; it is meant
   for WASI, so a host that relies on C# exceptions should retest that path.
2. **WASI `fd_write`.** Wasmtime's own WASI (via `linker.DefineWasi()`) did not
   work for `Console.WriteLine` from this module: the call ran into a call-stack
   trap. Seven small stubs of our own, with `fd_write` copying the iovec bytes to
   stdout, fixed it, and the page's `[site] mounted ...` line now prints.
3. **Views with zero size.** With `dom_clientHeightOf` returning 0 and
   `dom_childHeights` returning `""`, the render still completes (the last pass
   ends with `again=false`), but the virtual list and table render no rows. The
   host answers 800 px and 24 px per tracked child instead, so those rows
   appear in the element count.
4. **Stub children.** `dom_prepend` and `dom_insertAfter` record a child list, so
   `dom_childHeights` can return heights for real children.

## What this does not show

- Nothing is drawn. There is no DOM, no CSS, no layout engine, no text measure.
- Only the first render is exercised. No event handler, `Dom.After` timer,
  `dom_fetch` answer, focus or scroll is driven.
- The trap with Wasmtime's WASI happened inside `Console.WriteLine`. Other
  modules built with the emulated model may hit other paths.
- The stock module (the one the browser uses) still needs a runtime with legacy
  wasm exceptions, such as V8. WAMR was not tried.
