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

## Next steps

- Trim harder and check that LINQ survives the trimmer.
- Measure start time on a cold cache.
- Decide if the size is acceptable for the demo site, or if the library should
  stay on NetWasm and this spike stays a reference.
