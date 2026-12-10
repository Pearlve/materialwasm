# The demo, compiled ahead of time

This folder builds the demo with NativeAOT-LLVM instead of NetWasm. It compiles
the **same** `MaterialWasm/` sources as the NetWasm build. It keeps only the
site code and one small back end. So the two builds cannot drift.

## Result

| Check | Result |
| --- | --- |
| Build | Works. The publish exits 0. `DisableAutoWasmPublishApp` stops the wasm SDK's own bundle step, which has no managed assemblies to process. |
| Page | Renders. 2,035 elements under `#app`. |
| Events | Work. The theme button switches to dark and back. A text field fires its value handler. |
| HTTP | Works, and does not block: `HTTP 200 · 1025 bytes` arrives after the click returns. |
| Long input | Works: a 200,000 byte value grows the buffer to 256 KB and arrives whole. |
| Console | Works: `Console.WriteLine` reaches the browser console. |
| Controls | Work: menus, dialogs, snackbars, sheets and side sheets, tabs, accordion, pagination, carousel, slider, rating, switch, checkbox, radio group, chips, tables, lists, split button, speed dial, date and time pickers, autocomplete, search bar, banner, breadcrumbs, navigation rail, bottom navigation, bottom app bar, context menu, empty state and timeline. A backdrop click closes a dialog, a bottom sheet and a side sheet. |
| wasm | 1,727,984 raw, **396,190 brotli** |
| JS glue | 197,676 raw, 41,040 brotli |
| CSS | 91,692 raw, 12,439 brotli |
| Total over the wire | **449,669 brotli** in 3 files |

The NetWasm build of the same page is 560,680 brotli. This copy is 20% smaller.

## How the two builds share one tree

The DOM layer is split in two:

- `MaterialWasm/Dom/DomNode.cs` holds the shared API: `DomNode`, `Subscription`
  and the `Dom` helpers. It has no interop. An element is an `object`.
- `MaterialWasm/Dom/DomNetWasm.cs` is the NetWasm back end: `JSImport` calls
  with `JSObject` handles.
- `spike/demo-aot/DomBackendAot.cs` is the ahead-of-time back end: `DllImport`
  calls with `int` handles.

Both back ends implement the same static class, `DomBackend`. The AOT project
compiles `../../MaterialWasm/**/*.cs` and `../../MaterialSite/Site/**/*.cs`,
and leaves out `DomNetWasm.cs`. The files it owns are small: `Program.cs`, the
entry point, `ConsoleShim.cs`, and `HttpSample.cs`, the sample HTTP card. The
NetWasm page exports `start`; this build starts from `Main`.

The NetWasm back end calls JavaScript through `JSImport` and passes `JSObject`
handles. NativeAOT-LLVM has no such bridge, so its back end works like this:

1. A DOM element is an `int` handle: an index into an array in `dom.js`.
2. Every call is a `[DllImport("__Internal")]` into `dom.js`, with UTF-8
   pointers for strings.
3. Event handlers are `[UnmanagedCallersOnly]` methods. C# passes their address
   to `dom.js`, and `dom.js` calls it back with `wasmTable.get(ptr)(id)`.
4. Strings that come back from the page (input values, file names) are written
   into a 64 KB buffer that C# gives to `dom.js` at startup. Nothing leaks.

`dom.js` is `material.dom.mjs` with pointer signatures and a handle table.

The components, the theme and the site code are unchanged. `DomNode` keeps the
same public API, so `Components/`, `Theme/` and `Site/` compile as they are.

## Sample HTTP call

The page has a card, "Live HTTP call". The button runs C#, which fetches
`https://pearlve.github.io/materialwasm/` through the browser and shows the
result:

```
HTTP 200 · 1025 bytes · MaterialWasm — Material Design 3 components for NetWasm
```

How it works:

1. `fetchlib.js` adds one C function, `net_fetch`, that starts a GET with the
   browser `fetch` API. It returns at once, so the page keeps working: the card
   says "Waiting for the answer…" and the button is disabled.
2. When the answer arrives, `fetchlib.js` copies the body into a buffer that C#
   owns and calls the C# callback with the id, the status, the size and a flag
   that says if the body was cut.
3. `HttpSample.cs` finds the card by the id, frees the buffer and shows the
   status, the size and the page title. The snackbar shows the status and the
   size.

So C# starts a request across a turn of the event loop. Nothing blocks, and
there is no timer. The call goes through the browser, so the server must allow
CORS. GitHub Pages does.

## Strings that come back from the page

`dom.js` copies each string from the page into one buffer that C# owns. It
starts at 64 KB.

- When a string does not fit, `dom.js` copies the part that fits and records how
  many bytes the whole string needs. `dom_needed` returns that number.
- `DomBackend` then gives `dom.js` a bigger buffer, up to 4 MB, and reads the
  value again. A long value is never lost.
- A string above 4 MB keeps the first 4 MB and ends with ` …[cut short]`. The
  page console also gets a warning line.

So a value that does not fit is not cut without a word.

## Console output

`System.Console` writes nothing in this runtime. `ConsoleShim.cs` defines
`MaterialSite.Console`, which sends each line to the browser console through
`dom_log`. A type in the enclosing namespace wins over a type that a using
directive imports, so the demo files write `Console.WriteLine` and reach the
shim. `Program.Main` prints one line to show that it ran. The shared library
stays in `MaterialWasm` and logs with `DomBackend.Log`.

`Console.Error` sends a line through `dom_error`, which calls `console.error`.

## What does not work

- **No threads.** Everything runs on one thread, as before. A callback runs on
  the event loop, when the page is free.
- **`Marshal.PtrToStringUTF8` returns nothing.** The back end walks the bytes
  itself. This is why `Read` in `DomBackendAot.cs` is a loop.
- **A field initializer may never run.** `dom.js` needs a buffer, so
  `DomBackend` has an explicit static constructor. With only
  `static readonly byte* Scratch = Init();` the runtime never ran it, and every
  string from the page arrived empty.

## How the page calls into C#

`[UnmanagedCallersOnly(EntryPoint = "start")]` does not work: the export thunk
calls the method from managed code and the runtime aborts with `Invalid Program:
attempted to call a UnmanagedCallersOnly method from managed code`.

So `Main` hands the page a pointer instead:

1. The page sets `Module.onMaterialStart` before the glue loads.
2. `Main` calls `DomBackend.SetStart(&Start)`.
3. `dom.js` publishes `Module.md_start` and calls `Module.onMaterialStart`
   with it, once.
4. The page's handler runs `Start`.

There is no timer and no polling: the page runs start when C# hands it over.
`Main` runs after `onRuntimeInitialized` here, so a handler in
`onRuntimeInitialized` would be too early. If the page forgets
`onMaterialStart`, `dom.js` writes an error to the console.

## How to build

One command, from Git Bash, finds emscripten and publishes:

```bash
bash spike/demo-aot/build.sh
```

The script looks for the emscripten packs that the `wasm-tools` workload puts in
the .NET SDK, so it holds no path that fits only one machine. An exported
`DOTNET_EMSCRIPTEN_*` or `EM_CACHE` value still wins. It copies `index.html` and
`material.css` into `out/` and prints the file sizes. It clears `obj/` first,
because the linker skips the JavaScript glue when only a `.js` file changed.
Then run `python spike/demo-aot/serve.py`.

When the publish fails, the script prints the last lines of `build.log` and
exits with the same error code, so a caller can trust the result.

To do it by hand, run `bash -x spike/demo-aot/build.sh` to see the four
export lines it prints, run those four lines, then:

```bash
dotnet publish -c Release -o out
cp wwwroot/index.html out/index.html
cp wwwroot/material.css out/material.css
python serve.py        # http://127.0.0.1:8123
```

Without those four values, `emcc` stops with `LLVM_ROOT is set to empty value`.

## How the site is deployed

`.github/workflows/deploy.yml` runs on every push to `open-runtime`, and can be
started by hand. It builds the NetWasm page into `stage/`, runs `build.sh` for
the ahead-of-time page, copies that copy into `stage/aot/`, then commits only
the changed files to `gh-pages`. So the root page and `/aot/` come from the same
commit and cannot drift. The job runs on Windows, because the project uses the
`runtime.win-x64` compiler package.

## Files

- `DomBackendAot.cs`: the handle-based DOM back end, the string buffer and the
  P/Invoke declarations.
- `dom.js`: the JavaScript library. It holds the element table, the listener
  table and the string buffer.
- `fetchlib.js`: the `fetch` call and the callback for its answer.
- `ConsoleShim.cs`: `Console`, which writes to the browser console.
- `HttpSample.cs`: the HTTP card.
- `Program.cs`: `Main`, which builds the page.
- `../../MaterialSite/Site`: the same page sections as the NetWasm build.
- `../../MaterialWasm`: the same component library and theme as the NetWasm
  build.
- `DemoAot.csproj`: `net10.0`, `browser-wasm`, `PublishTrimmed`,
  `InvariantGlobalization`, `DirectPInvoke` and `LinkerArg`.
- `build.sh`: the publish, with the emscripten variables.
- `serve.py`: a static server that sends `application/wasm`.
