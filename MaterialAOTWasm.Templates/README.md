# MaterialAOTWasm app templates

Four templates, one module each:

- `dotnet new mataot` makes a Material 3 page in C#. The page uses the
  [MaterialAOTWasm](https://www.nuget.org/packages/MaterialAOTWasm) package,
  which holds the controls in C# and no `.razor` file.
- `dotnet new mataotrazor` makes a `.razor` page. The page uses the
  [MaterialAOTWasm.Web](https://www.nuget.org/packages/MaterialAOTWasm.Web)
  control library, so the controls are `.razor` files you own.
- `dotnet new mataotdll` makes a `.razor` page too, but the controls come from
  the `MaterialAOTWasm.Controls` package as one DLL. The project holds no
  control file.
- `dotnet new matcontrols` makes the same app as `mataotdll`. It comes in its own
  package, `MaterialAOTWasm.Controls.Template`, so an app that wants only the DLL
  installs only the DLL and this template.

Each compiles with NativeAOT-LLVM and publishes to one `.wasm` file.

## Install and make a project

```bash
dotnet new install MaterialAOTWasm.Templates
dotnet new mataot -n MyApp
cd MyApp
```

For the `.razor` page, use `dotnet new mataotrazor -n MyApp` instead. For the
page whose controls come from a DLL, use `dotnet new mataotdll -n MyApp`. For the
same page from its own package:

```bash
dotnet new install MaterialAOTWasm.Controls.Template
dotnet new matcontrols -n MyApp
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
  `material.css` copied into the publish folder. The `.razor` template names
  `MaterialAotRazorApp.csproj`, and it sets `MaterialRazorLibrary`, so the
  control library adds its `.razor` files to the build.
- `App.razor` (`.razor` templates only): the page. It names the controls, and
  `_Imports.razor` gives it their namespace. The `mataotdll` and `matcontrols`
  projects add `MaterialAOTWasm.Controls` instead of `MaterialAOTWasm.Web`, and
  leave out `MaterialRazorLibrary`, so no control file enters their build. They
  also add nothing else: that one package brings the runtime and the build steps.
- `Program.cs`: `Main` hands the page a pointer to `Start`, a
  `[UnmanagedCallersOnly]` method that builds the page.
- `index.html`: the page shell. It sets `Module.onMaterialStart`, so C# starts
  when the module is ready.
- `publish.sh`: the publish, with the emscripten values.
- `serve.py`: a static server that sends `application/wasm`.
- `nuget.config`: adds the feed that holds the NativeAOT-LLVM release
  candidate.

## What you need

- .NET SDK 10 or 11. The .razor template builds with C# 15, so use SDK 11 for
  it.
- The wasm tools, which bring emscripten: `dotnet workload install wasm-tools`.
- On Windows, Git Bash, because `publish.sh` is a shell script.
