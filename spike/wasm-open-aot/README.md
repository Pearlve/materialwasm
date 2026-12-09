# NativeAOT-LLVM spike

This spike runs the same three checks as `spike/wasm-open`, but compiles them
ahead of time with NativeAOT-LLVM (`Microsoft.DotNet.ILCompiler.LLVM`
`10.0.0-rc.1.26357.1`, target `net10.0`, `browser-wasm`).

## Result in short

| Check | Result |
| --- | --- |
| Build | Works. The publish ends with one SDK error (see below), but writes all files. |
| wasm size | 2,659,384 raw, **906,682 gzip**, **639,737 brotli** |
| JS glue | 181,367 raw, 38,240 brotli |
| Start | first line at **66 ms**, all checks done at **84 ms** (localhost) |
| LINQ | Works |
| Environment values | Read works (`PATH=/`), but the page cannot add its own values |
| HttpClient | **Works** through a fetch handler: `200 OK, 5921 chars` |
| JavaScript calls C# | **Works**: `Module._ping()` returned `42` |

Verdict: **good enough to continue**. Both gaps have a recipe now.

## Size against the other stacks

| Stack | Bytes over the wire (brotli) | Files |
| --- | --- | --- |
| NativeAOT-LLVM (this spike) | 678,667 | 3 |
| Mono with InvariantGlobalization | 1,106,936 | 15 |
| Mono with ICU | 1,770,497 | 16 |
| NetWasm demo | 560,680 | 1 |

The AOT page is 39% smaller than the improved Mono page, and it is three files
instead of fifteen.

## How to call JavaScript from C#

1. Write a JavaScript library file, `fetchlib.js`, with
   `mergeInto(LibraryManager.library, { ... })`.
2. Add `<LinkerArg Include="--js-library=fetchlib.js" />`. Use a relative path:
   an absolute Windows path loses its backslashes in the response file.
3. Add `<DirectPInvoke Include="__Internal" />`. Without it the call throws
   `Lazy PInvoke resolution is not supported when targeting WebAssembly`.
4. Declare the method as `[DllImport("__Internal", EntryPoint = "net_fetch")]`.
5. Do not call `_malloc` in the JavaScript library. It is not in scope. Pass a
   buffer from C# and copy into it.

## How to call C# from JavaScript

1. Mark the method `[UnmanagedCallersOnly(EntryPoint = "ping")]`.
2. Add `<EmccExtraArgs>-sEXPORTED_FUNCTIONS=["_main","_ping"]</EmccExtraArgs>`.
   Keep `_main` in the list, or the app never starts.
3. Call `Module._ping()` from the page.

## What still does not work

- `HttpClient` with its default handler throws `PlatformNotSupportedException`.
  You must supply a handler that calls `fetch`.
- `Module.ENV` is not wired into the generated glue, so the page cannot add
  environment values. `PATH` and the other emscripten defaults do arrive.
- The publish ends with
  `error : WasmAssembliesToBundle item is empty. No assemblies to process`
  from `WasmApp.Common.targets`. The Mono wasm SDK targets run after the AOT
  link. The output files are correct.
- The fetch handler uses synchronous XHR, which blocks the page. A real app
  should use async `fetch` with Asyncify or a callback.

## How to build

Set these variables first (Git Bash):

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
```

Serve `out/` with the `application/wasm` MIME type and open `index.html`.

## Files

- `Program.cs`: the three checks, run inside `Main`, plus the `ping` export.
- `FetchHandler.cs`: an `HttpMessageHandler` that calls the JavaScript function.
- `fetchlib.js`: the JavaScript library with `net_fetch`.
- `wwwroot/index.html`: sets `Module.print`, shows the lines, calls `_ping`.
- `WasmOpenAot.csproj`: `net10.0`, `browser-wasm`, `PublishTrimmed`,
  `InvariantGlobalization`, `DebugType=none`, `OptimizationPreference=Size`,
  `DirectPInvoke`, `LinkerArg` and `EmccExtraArgs`.
- `nuget.config`: the `dotnet-experimental` feed.
