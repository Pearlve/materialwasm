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
| wasm | <!-- size-report:aot.wasm.raw -->3,774,049<!-- /size-report --> raw, **<!-- size-report:aot.wasm.brotli -->1,032,149<!-- /size-report --> brotli** |
| JS glue | <!-- size-report:aot.js.raw -->127,165<!-- /size-report --> raw, <!-- size-report:aot.js.brotli -->30,564<!-- /size-report --> brotli |
| CSS | <!-- size-report:aot.css.raw -->191,614<!-- /size-report --> raw, <!-- size-report:aot.css.brotli -->25,779<!-- /size-report --> brotli |
| Total over the wire | **<!-- size-report:aot.total.brotli -->1,088,492<!-- /size-report --> brotli** in <!-- size-report:aot.core.count -->3<!-- /size-report --> files |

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
Debug info is the largest part of a wasm module, so a Release build stays stripped.

## How the back end works

NativeAOT-LLVM has no `JSObject` bridge, so its back end works like this:

1. A DOM element is an `int` handle: an index into an array in `dom.js`.
2. Every call is a `DllImport` into `dom.js` (`"material"` on net11.0,
   `"__Internal"` on net10.0), with UTF-8 pointers for strings.
3. Event handlers are `[UnmanagedCallersOnly]` methods. C# passes their address
   to `dom.js`, and `dom.js` calls it back with `wasmTable.get(ptr)(id)`.
4. Strings that come back from the page (input values, file names) are written
   into a 64 KB buffer that C# gives to `dom.js` at startup.

The package passes `dom.js` to the linker, so this project adds no JavaScript
library of its own.

## Sample HTTP call

The sample card, "Live HTTP call", runs C# that fetches
`https://pearlve.github.io/materialwasm/` through `HttpClient` and shows the
result.

`HttpSample.cs` uses the library's `BrowserHttpHandler.CreateClient()`, starts
`GetAsync`, and shows the status, the byte count and the page title when the
answer arrives.
The call goes through the browser, so the server must allow CORS. GitHub Pages
does.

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

The demo page keeps `build.sh`, because it stamps the page with the base path
and mode, and writes the route pages:

```bash
bash MaterialAOTSite/build.sh
```

For local work, `dotnet run` publishes the page and serves it on
`http://127.0.0.1:8123`:

```bash
dotnet run -c Release
```

A plain `dotnet publish -c Release -o out` works without the script. The
NativeAOT-LLVM 11.0.1-llvm.6 SDK restores the compiler, runtime and Emscripten
6.0.2 packages, and the package sets the linker values. The demo route pages
and page stamp still need `build.sh`.

## Files

- `MaterialAOTSite.csproj`: the project. It references `MaterialAOTWasm`, the
  same site sources, `index.html`, and the stylesheet from the package.
- `Program.cs`: `Main` and `Start`.
- `ConsoleShim.cs`: `Console`, which writes to the browser console.
- `HttpSample.cs`: the HTTP card.
- `build.sh`: the demo publish, with the page stamp and routes.
- `serve.py`: an optional static server for `out/`.
- `index.html`: the page shell.
- `nuget.config`: uses nuget.org for the NativeAOT-LLVM SDK and its packages.
- `Site/`: the page sections this site compiles.
- `../MaterialAOTWasm`: the package project.
