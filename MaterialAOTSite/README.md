# The site, compiled ahead of time

This project builds the C# page with NativeAOT-LLVM. It uses the
**MaterialAOTWasm** package, which compiles the `MaterialWasm/` sources. The page
code is in `Site/`.

## Result

| Check | Result |
| --- | --- |
| Build | Works. `build.sh` exits 0. |
| Page | Renders. 2,046 elements under `#app`. |
| Events | Work. The theme button switches to dark and back. A text field fires its value handler. |
| HTTP | Works, and does not block: `HTTP 200 · 1025 bytes` arrives after the click returns. |
| Long input | Works: a 200,000 byte value grows the buffer to 256 KB and arrives whole. |
| Console | Works: `Console.WriteLine` reaches the browser console. |
| Controls | Work: menus, dialogs, snackbars, sheets and side sheets, tabs, accordion, pagination, carousel, slider, rating, switch, checkbox, radio group, chips, tables, lists, split button, speed dial, date and time pickers, autocomplete, search bar, banner, breadcrumbs, navigation rail, bottom navigation, bottom app bar, context menu, empty state and timeline. A backdrop click closes a dialog, a bottom sheet and a side sheet. |
| wasm | 2,099,296 raw, **469,204 brotli** |
| JS glue | 231,083 raw, 47,461 brotli |
| CSS | 130,306 raw, 19,090 brotli |
| Total over the wire | **535,755 brotli** in 3 files |

## How the package and the page share one tree

The DOM layer has two parts:

- `MaterialWasm/Dom/DomNode.cs` holds the shared API: `DomNode`, `Subscription`
  and the `Dom` helpers. It has no interop. An element is an `object`.
- `MaterialAOTWasm/Dom/DomBackendAot.cs` is the ahead-of-time back end:
  `DllImport` calls with `int` handles.

The `MaterialAOTWasm` package project compiles the components, the theme, the
reactive helpers and `DomNode.cs` from `MaterialWasm/`. This project references
that project and compiles `Site/**/*.cs`. It owns three files:
`Program.cs`, the entry point, `ConsoleShim.cs`, and `HttpSample.cs`, the sample
HTTP card. This build starts from `Main`.

A package reference cannot carry `buildTransitive` files, so this project
imports `MaterialAOTWasm.props` and `MaterialAOTWasm.targets` itself and points
`MaterialAOTWasmDomJs` at the source tree. A real app gets both lines from the
package and needs nothing.

The package adds the build settings: trimmed, no globalization, no debug info
and one exported function. That is why this project file is short.

`browser-wasm` is set in the project file itself. A package cannot set it:
NuGet reads no props of a package before that package is restored, so the first
restore would make no build for the runtime.
Debug info is the largest part of a wasm module: 7.4 MB with it, 2.1 MB here.

## How the back end works

NativeAOT-LLVM has no `JSObject` bridge, so its back end works like this:

1. A DOM element is an `int` handle: an index into an array in `dom.js`.
2. Every call is a `[DllImport("__Internal")]` into `dom.js`, with UTF-8
   pointers for strings.
3. Event handlers are `[UnmanagedCallersOnly]` methods. C# passes their address
   to `dom.js`, and `dom.js` calls it back with `wasmTable.get(ptr)(id)`.
4. Strings that come back from the page (input values, file names) are written
   into a 64 KB buffer that C# gives to `dom.js` at startup.

`dom.js` is `material.dom.mjs` with pointer signatures and a handle table. The
package passes it to the linker, so this project adds only `fetchlib.js`.

## Sample HTTP call

The page has a card, "Live HTTP call". The button runs C#, which fetches
`https://pearlve.github.io/materialwasm/` through the browser and shows the
result.

1. `fetchlib.js` adds one C function, `net_fetch`, that starts a GET with the
   browser `fetch` API. It returns at once, so the page keeps working: the card
   says "Waiting for the answer…" and the button is disabled.
2. When the answer arrives, `fetchlib.js` copies the body into a buffer that C#
   owns and calls the C# callback with the id, the status, the size and a flag
   that says if the body was cut.
3. `HttpSample.cs` shows the status, the size and the page title.

So C# starts a request across a turn of the event loop. Nothing blocks, and
there is no timer. The call goes through the browser, so the server must allow
CORS. GitHub Pages does.

## Strings that come back from the page

`dom.js` copies each string from the page into one buffer that C# owns. It
starts at 64 KB.

- When a string does not fit, `dom.js` copies the part that fits and records how
  many bytes the whole string needs. `dom_needed` returns that number.
- `DomBackend` then gives `dom.js` a bigger buffer, up to 4 MB, and reads the
  value again.
- A string above 4 MB keeps the first 4 MB and ends with ` …[cut short]`.

## Console output

`System.Console` writes nothing in this runtime. `ConsoleShim.cs` defines
`MaterialSite.Console`, which sends each line to the browser console through
`Aot.Log`. A type in the enclosing namespace wins over a type that a using
directive imports, so the page files reach the shim.

## What does not work

- **No threads.** Everything runs on one thread.
- **`Marshal.PtrToStringUTF8` returns nothing.** The back end walks the bytes
  itself.
- **A field initializer may never run.** `DomBackend` has an explicit static
  constructor, so the string buffer exists before the first call. Do not call
  `Dom` from a field initializer.

## How the page calls into C#

`[UnmanagedCallersOnly(EntryPoint = "start")]` does not work: the export thunk
calls the method from managed code, and the runtime aborts. So `Main` hands the
page a pointer instead:

1. The page sets `Module.onMaterialStart` before the glue loads.
2. `Main` calls `Aot.SetStart(&Start)`.
3. `dom.js` publishes `Module.md_start` and calls `Module.onMaterialStart` with
   it, once.

## How to build

One command, from Git Bash, finds emscripten and publishes:

```bash
bash MaterialAOTSite/build.sh
```

`dotnet run` in this folder does the same and then serves the page on
`http://127.0.0.1:8123`, so it is the shorter loop while working on the page:

```bash
dotnet run -c Release
```

The script holds no path that fits only one machine. It copies `index.html` and
`material.css` into `out/` through the project file, and prints the file sizes.
Then run `python MaterialAOTSite/serve.py`.

To do it by hand, run `bash -x MaterialAOTSite/build.sh` to see the four export
lines it prints, run those four lines, then:

```bash
dotnet publish -c Release -o out -p:EmscriptenSdkToolsPath="$sdk_tools/"
```

Without those values, `emcc` stops with `LLVM_ROOT is set to empty value`.

## Files

- `MaterialAOTSite.csproj`: the project. It references `MaterialAOTWasm`, the
  same site sources, `index.html`, and the stylesheet from the package.
- `Program.cs`: `Main` and `Start`.
- `ConsoleShim.cs`: `Console`, which writes to the browser console.
- `HttpSample.cs`: the HTTP card.
- `fetchlib.js`: the `fetch` call and the callback for its answer.
- `build.sh`: the publish, with the emscripten values.
- `serve.py`: a static server that sends `application/wasm`.
- `index.html`: the page shell.
- `nuget.config`: adds the feed that holds the NativeAOT-LLVM release candidate.
- `Site/`: the page sections this site compiles.
- `../MaterialAOTWasm`: the package project.
