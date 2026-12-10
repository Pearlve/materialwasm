# MaterialAOTWasm app template

`dotnet new mataot` makes a Material 3 page in C# that publishes to
WebAssembly. The page uses the
[MaterialAOTWasm](https://www.nuget.org/packages/MaterialAOTWasm) package, so it
compiles with NativeAOT-LLVM.

## Install and make a project

```bash
dotnet new install MaterialAOTWasm.Templates
dotnet new mataot -n MyApp
cd MyApp
```

## Build and open it

```bash
dotnet run               # publishes, serves http://127.0.0.1:8123/ and opens it
```

`dotnet run` publishes into `bin/Release/net10.0/browser-wasm/run` and serves
that folder, so a change shows after a reload. Ctrl+C stops it. Add
`-- --port 9000` for another port, or `-- --no-open` to keep the browser shut.

To publish to a folder instead, use the script:

```bash
bash publish.sh          # Git Bash on Windows, or bash on Linux
python serve.py          # http://127.0.0.1:8123/
```

`publish.sh` finds emscripten in the .NET SDK packs, sets the four values emcc
reads, and runs `dotnet publish -o out`. A failed publish exits non-zero.

## What is in the project

- `MaterialAotApp.csproj`: the package references, and `index.html` plus
  `material.css` copied into the publish folder.
- `Program.cs`: `Main` hands the page a pointer to `Start`, a
  `[UnmanagedCallersOnly]` method that builds the page.
- `index.html`: the page shell. It sets `Module.onMaterialStart`, so C# starts
  when the module is ready.
- `publish.sh`: the publish, with the emscripten values.
- `serve.py`: a static server that sends `application/wasm`.
- `nuget.config`: adds the feed that holds the NativeAOT-LLVM release
  candidate.

## What you need

- .NET SDK 10 or 11.
- The wasm tools, which bring emscripten: `dotnet workload install wasm-tools`.
- On Windows, Git Bash, because `publish.sh` is a shell script.
