# The demo, compiled ahead of time

This folder builds the demo with NativeAOT-LLVM instead of NetWasm. It compiles
the **same** `MaterialWasm/` sources as the NetWasm build. It keeps only the
site code and one small back end. So the two builds cannot drift.

## Result

| Check | Result |
| --- | --- |
| Build | Works. The publish ends with the known `WasmAssembliesToBundle` error, but writes all files. |
| Page | Renders. 2,025 elements under `#app`. |
| Events | Work. The theme button switches to dark and back. A text field fires its value handler. |
| wasm | 1,721,418 raw, **394,806 brotli** |
| JS glue | 196,443 raw, 40,770 brotli |
| CSS | 91,692 raw, 12,439 brotli |
| Total over the wire | **448,015 brotli** in 3 files |

The NetWasm build of the same page is 560,680 brotli. This copy is 21% smaller.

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
and leaves out `DomNetWasm.cs`. The only file it owns is `Program.cs`, because
the NetWasm page exports `start` and this one starts from `Main`.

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
HTTP 200 · 1023 bytes · MaterialWasm — Material Design 3 components for NetWasm
```

How it works:

1. `fetchlib.js` adds one C function, `net_fetch`, that does a synchronous GET
   and copies the body into a buffer that C# owns.
2. `HttpSample.cs` calls it with `[DllImport("__internal")]` and reads the
   status and the bytes.
3. The card shows the status, the size and the page title. The snackbar shows
   the status and the size.

This is the same recipe as `spike/wasm-open-aot`. The call goes through the
browser, so the server must allow CORS. GitHub Pages does.

## What does not work

- **No `Console` output.** `Console.WriteLine` writes nothing here. The demo
  logs through `dom_log`, which calls `console.log`.
- **No async.** Everything runs on one thread, as before.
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

Set the emscripten variables (Git Bash):

```bash
export DOTNET_EMSCRIPTEN_LLVM_ROOT="C:\Program Files\dotnet\packs\Microsoft.NET.Runtime.Emscripten.3.1.56.Sdk.win-x64\10.0.16\tools\bin"
export DOTNET_EMSCRIPTEN_NODE_JS="C:\Program Files\dotnet\packs\Microsoft.NET.Runtime.Emscripten.3.1.56.Node.win-x64\10.0.16\tools\bin\node.exe"
export DOTNET_EMSCRIPTEN_BINARYEN_ROOT="C:\Program Files\dotnet\packs\Microsoft.NET.Runtime.Emscripten.3.1.56.Sdk.win-x64\10.0.16\tools"
export EM_CACHE="C:\Program Files\dotnet\packs\Microsoft.NET.Runtime.Emscripten.3.1.56.Cache.win-x64\10.0.16\tools\emscripten\cache"
```

Then:

```bash
dotnet publish -c Release -o out
cp wwwroot/index.html out/index.html
cp wwwroot/material.css out/material.css
python serve.py        # http://127.0.0.1:8123
```

## Files

- `DomBackendAot.cs`: the handle-based DOM back end and the P/Invoke
  declarations.
- `dom.js`: the JavaScript library. It holds the element table, the listener
  table and the string buffer.
- `Program.cs`: the demo page, built from `Main`.
- `../../MaterialSite/Site`: the same page sections as the NetWasm build.
- `../../MaterialWasm`: the same component library and theme as the NetWasm
  build.
- `Program.cs`: `Main`, which builds the page.
- `DemoAot.csproj`: `net10.0`, `browser-wasm`, `PublishTrimmed`,
  `InvariantGlobalization`, `DirectPInvoke` and `LinkerArg`.
- `serve.py`: a static server that sends `application/wasm`.
