# The demo, compiled ahead of time

This folder is a copy of `MaterialSite` and `MaterialWasm`, built with
NativeAOT-LLVM instead of NetWasm. The C# components are the same. Only the
DOM layer changed.

## Result

| Check | Result |
| --- | --- |
| Build | Works. The publish ends with the known `WasmAssembliesToBundle` error, but writes all files. |
| Page | Renders. 2,025 elements under `#app`. |
| Events | Work. The theme button switches to dark and back. A text field fires its value handler. |
| wasm | 1,706,744 raw, **389,686 brotli** |
| JS glue | 195,579 raw, 40,592 brotli |
| CSS | 91,692 raw, 12,439 brotli |
| Total over the wire | **442,717 brotli** in 3 files |

The NetWasm build of the same page is 560,680 brotli. This copy is 21% smaller.

## What changed

The NetWasm build calls JavaScript through `JSImport` and passes `JSObject`
handles. NativeAOT-LLVM has no such bridge. So `Dom/Dom.cs` is new:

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

## What does not work

- **No exported entry point.** `[UnmanagedCallersOnly(EntryPoint = "start")]`
  compiles, but the export thunk calls the method from managed code and the
  runtime aborts with `Invalid Program: attempted to call a
  UnmanagedCallersOnly method from managed code`. The demo starts from `Main`
  instead, which the runtime calls on load. The `ping` export in
  `spike/wasm-open-aot` still works, so the difference is not yet clear.
- **No `Console` output.** `Console.WriteLine` writes nothing here. The demo
  logs through `dom_log`, which calls `console.log`.
- **No async.** Everything runs on one thread, as before.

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

- `Dom/Dom.cs`: the handle-based DOM layer and the P/Invoke declarations.
- `dom.js`: the JavaScript library. It holds the element table, the listener
  table and the string buffer.
- `Components/`, `Theme/`, `Reactive/`, `Site/`: copies of the library and the
  site, unchanged.
- `Program.cs`: `Main`, which builds the page.
- `DemoAot.csproj`: `net10.0`, `browser-wasm`, `PublishTrimmed`,
  `InvariantGlobalization`, `DirectPInvoke` and `LinkerArg`.
- `serve.py`: a static server that sends `application/wasm`.
