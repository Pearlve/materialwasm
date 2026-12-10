# Open .NET WebAssembly spike

A check of what the MIT-licensed .NET WebAssembly stack gives us, with no
closed toolchain. It answers one question: can we build MaterialWasm on an open
runtime and still have LINQ, HttpClient and environment variables?

## Run it

```bash
dotnet workload install wasm-experimental wasm-tools
cd spike/wasm-open
dotnet publish -c Release -o out
# serve out/wwwroot over HTTP with the application/wasm MIME type
```

## What it proves

The page starts `Program.Main`, which runs three checks and writes the result to
the page:

| Check | Result |
| --- | --- |
| Environment variables | `APP_NAME=WasmOpen`, `BUILD=spike`, a missing name returns `(none)` |
| LINQ | `GroupBy`, `OrderBy`, `Average` and `First` all work |
| HttpClient | `GET https://api.github.com/repos/Pearlve/materialwasm` returns `200 OK` |

The browser has no environment, so the page supplies one on `globalThis.__env`
and `Env` reads it through `JSImport`. HttpClient is mapped onto the browser
`fetch` API, so CORS rules apply and sockets are not available.

## Size, measured on .NET 11.0.101

| File | Raw | gzip |
| --- | --- | --- |
| `dotnet.native.wasm` (runtime) | 3,029,382 | 1,163,270 |
| `System.Private.CoreLib.wasm` | 1,435,929 | 541,152 |
| `System.Net.Http.wasm` | 131,353 | 57,729 |
| `System.Linq.wasm` | 24,857 | 12,254 |
| `WasmOpen.wasm` (app) | 13,081 | 6,633 |
| All wasm and js in `_framework` | 13,334,748 | 1,956,289 |

For comparison, the NetWasm demo ships one 560,680 byte `.wasm` file.

So the open stack costs about 1.9 MB over the wire against about 0.55 MB, and it
wins on licence and on how much of .NET works without extra work.

## wasm-opt -Oz on the runtime module

`wasm-opt` version 129 (from the Emscripten 6.0.2 pack) with `--all-features`:

| File | Raw | gzip -9 | brotli 11 |
| --- | --- | --- | --- |
| `dotnet.native.wasm` before | 3,029,382 | 1,163,270 | 949,336 |
| `dotnet.native.wasm` after | 2,873,044 | 1,134,617 | 926,725 |
| Change | -156,338 (-5.2%) | -28,653 (-2.5%) | -22,611 (-2.4%) |

All wasm and js: 5,198,074 to 5,041,736 raw (-3.0%), 1,956,863 to 1,928,210
gzip (-1.5%).

The optimized module still runs. The page shows the same three checks, with
`[http] 200 OK, 5921 chars`.

Notes:

- `wasm-opt` 117 (Emscripten 3.1.56 pack) crashes with
  `unimplemented DCE control flow structure`. Use version 129 or newer.
- The module needs `--all-features`, because it uses bulk memory.
- One import is dropped (`env.__syscall_poll_nonblocking`). The export list does
  not change (194 exports).
- The page checks the file hash (SRI). After you replace the file, update the
  hash in `_framework/dotnet.*.js` and in `index.html`.

## Start time on a cold cache and a slow network

Measured in a fresh private tab (empty cache) against a local server that sends
the brotli files, adds a fixed latency to each request and limits the whole
server to one shared bandwidth. The page is done when it prints
`[done] all checks finished`.

| Network | Latency | Bandwidth | Done at |
| --- | --- | --- | --- |
| Local, no limit | 0 ms | none | 2.2 s |
| Fast 3G | 150 ms | 1.6 Mbit/s | 9.7 s |
| Slow 3G | 400 ms | 400 kbit/s | **36.5 s** |

The browser downloads 1,770,497 bytes (brotli) for the whole page. The runtime
module is 949,336 bytes of that, or 54%.

On Slow 3G the time goes like this:

| Step | Time |
| --- | --- |
| Page and boot script | 0.8 s |
| Runtime module arrives | 36.1 s |
| CoreLib arrives | 27.0 s |
| ICU data arrives | 15.5 s |
| HttpClient answer | 36.5 s |
| All checks done | 36.5 s |

So a user on a slow phone link waits about 36 seconds. Almost all of that is
download, not start-up: with a fast link the same cold page is ready in 2.2 s,
and the runtime needs only about 0.45 s after its module arrives.

## InvariantGlobalization

`<InvariantGlobalization>true</InvariantGlobalization>` removes the ICU data and
the globalization code from the runtime.

| File | With ICU (brotli) | Invariant (brotli) |
| --- | --- | --- |
| `dotnet.native.wasm` | 949,336 | 468,897 |
| `System.Private.CoreLib.wasm` | 448,204 | 419,377 |
| `icudt_EFIGS.dat` | 154,180 | 0 |
| Whole page, over the wire | 1,770,497 | 1,106,936 |

That is 37.5% fewer bytes. The runtime module alone is 50.6% smaller.

| Cold cache | With ICU | Invariant |
| --- | --- | --- |
| Local, no limit | 2.2 s | 1.55 s |
| Slow 3G | 36.5 s | 23.4 s |

The three checks still pass, with `[http] 200 OK, 5921 chars`.

Trade-off: with invariant globalization, dates, numbers and string comparison do
not follow the user's culture. For a component library that shows fixed English
text, this is fine. A site that formats dates or money for many countries needs
the ICU data back, or a smaller ICU set.

## Can we cut it to NetWasm's size?

NetWasm ships one 560,680-byte file. This is what each lever does to the Mono
page, measured with brotli.

Note: the sizes are not like for like. NetWasm has no .NET runtime in the
browser. It reads the CIL that Roslyn emits and compiles it to wasm directly,
with its own core library and garbage collector. Mono and NativeAOT-LLVM both
carry a runtime, so a fair open match is `spike/il2wasm` with
`spike/mini-runtime`.

| Change | Bytes over the wire |
| --- | --- |
| Baseline, with ICU | 1,770,497 |
| Add `InvariantGlobalization` | 1,106,936 |
| Add `wasm-opt -Oz` on the runtime module | 1,092,838 |
| Add `WasmEnableWebcil=false` and `WasmDedup=true` | 1,092,838 (no change) |
| Add `WasmEnableExceptionHandling=false` | about 1,088,000, and exceptions stop working |

The floor is the runtime module (454,799) plus CoreLib (419,377): 874,176 bytes
before any app code. NetWasm's whole demo is 560,680. So Mono cannot reach that
size, because its runtime and CoreLib alone are 1.6 times the whole NetWasm app.

### One file, like NetWasm

`WasmSingleFileBundle=true` is the documented one-file mode. On Windows it fails:

```
error MSB4018: The "EmitBundleObjectFiles" task failed unexpectedly.
An error occurred trying to start process '...\emscripten\emcc'
The specified executable is not a valid application for this OS platform.
```

The SDK runs `emcc`, which is a shell script on Windows, instead of `emcc.bat`.
Setting `WasmClang` to `emcc.bat` does not help, because the task builds the path
itself. On Linux or macOS the same publish should work. It also does not make the
download smaller; it only makes one file.

### What does reach NetWasm's size

NativeAOT-LLVM: 678,667 bytes brotli in 3 files, with HTTP and JavaScript calls
working. See `spike/wasm-open-aot`.

## Can we get one .wasm file, like NetWasm?

Not with the SDK alone. Three open paths, checked on this machine:

1. **Mono, what this spike uses.** Works today. Many files: the runtime, CoreLib,
   the libraries and the app, loaded by `dotnet.js`. About 1.9 MB gzip.
2. **NativeAOT-LLVM** (`dotnet/runtimelab`, MIT). Compiles C# to wasm with ILC and
   LLVM, so the output is one module with a small JavaScript glue file. A hello
   world is about 770 KB to 900 KB of wasm. It is experimental, runs only on
   Windows x64 and Linux x64, needs Emscripten and the `dotnet-experimental`
   NuGet feed. This is the closest open path to NetWasm.
3. **WASI single file.** `RuntimeIdentifier=wasi-wasm` with
   `WasmSingleFileBundle=true` and the WASI SDK. On .NET 11.0.101 the publish
   produced only `WasiOpen.dll` and no `.wasm` file, so this path does not work
   today. Microsoft marks WASI as experimental and has no plan for .NET 11.

The SDK's own AOT does not help: `dotnet publish -p:PublishAot=true -r
browser-wasm` fails with `NETSDK1203: Ahead-of-time compilation is not supported
for the target runtime identifier 'browser-wasm'`.

NetWasm gets one file because it ships its own compiler, CoreLib and garbage
collector. That compiler is the closed part, so no open build reproduces its
size today.

## Next steps

- Trim harder and check that LINQ survives the trimmer.
- Measure start time on a cold cache.
- Decide if the size is acceptable for the demo site, or if the library should
  stay on NetWasm and this spike stays a reference.
