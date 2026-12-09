# NativeAOT-LLVM spike

This spike runs the same three checks as `spike/wasm-open`, but compiles them
ahead of time with NativeAOT-LLVM (`Microsoft.DotNet.ILCompiler.LLVM`
`10.0.0-rc.1.26357.1`, target `net10.0`, `browser-wasm`).

## Result in short

| Check | Result |
| --- | --- |
| Build | Works. The publish ends with one SDK error (see below), but writes all files. |
| wasm size | 2,652,784 bytes raw, **905,144 bytes gzip** |
| JS glue | 180,668 bytes |
| Start | first line at **54 ms**, all checks done at **56 ms** (localhost, warm cache) |
| LINQ | Works |
| Environment values | Read works (`PATH=/`), but the page cannot add its own values |
| HttpClient | **Fails** |

Verdict: **not good enough yet**. LINQ and the runtime work. HttpClient does not
work, and JavaScript cannot call into managed code.

## Size and speed against the other stacks

| Stack | Size |
| --- | --- |
| NativeAOT-LLVM (this spike) | 905,144 gzip wasm + 180,668 JS |
| Mono `spike/wasm-open` | 1,956,289 gzip (all wasm and js) |
| NetWasm demo | 560,680 (one file) |

The AOT module is about half the Mono download, but it is still 1.6 times the
whole NetWasm demo, for a much smaller app.

## What fails

1. **HttpClient.** `Http.GetAsync` throws
   `Lazy PInvoke resolution is not supported when targeting WebAssembly`.
   NativeAOT-LLVM has no browser HTTP handler. The socket P/Invokes are not
   linked into the module, so the call cannot resolve.
2. **JavaScript to C#.** `[UnmanagedCallersOnly(EntryPoint = "start")]` shows up
   in the wasm export list, but a call from JavaScript aborts with
   `Fatal error. Invalid Program: attempted to call a UnmanagedCallersOnly
   method from managed code`. `[JSExport]` is not exported at all. After `Main`
   returns, the runtime is shut down, so the page cannot call back in.
   The page therefore only reads the `Console.WriteLine` output through
   `Module.print`.
3. **Custom environment values.** `Module.ENV` is not wired into the generated
   glue, so `APP_NAME` and `BUILD` arrive as `null`. `PATH` and the other
   emscripten defaults do arrive, so `Environment.GetEnvironmentVariable`
   itself works.
4. **Publish error.** The publish ends with
   `error : WasmAssembliesToBundle item is empty. No assemblies to process`
   from `WasmApp.Common.targets`. The Mono wasm SDK targets run after the AOT
   link. The output files are correct. A `NativeAOT=Static` publish does not
   show this error.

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

- `Program.cs`: the three checks, run inside `Main`.
- `wwwroot/index.html`: sets `Module.print` and shows the lines with the time.
- `WasmOpenAot.csproj`: `net10.0`, `browser-wasm`, `PublishTrimmed`,
  `InvariantGlobalization`, `DebugType=none`, `OptimizationPreference=Size`.
- `nuget.config`: the `dotnet-experimental` feed.
