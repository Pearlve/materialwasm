# MaterialAOTWasm app templates

Two templates in this package, one module each:

- `dotnet new mataot` makes a Material 3 page in C#. The page uses the
  [MaterialAOTWasm](https://www.nuget.org/packages/MaterialAOTWasm) package,
  which holds the controls in C# and no `.razor` file.
- `dotnet new mataotrazor` makes a `.razor` page. The page uses the
  [MaterialAOTWasm.Web](https://www.nuget.org/packages/MaterialAOTWasm.Web)
  control library, so the controls are `.razor` files you own.

The DLL path has its own package and its own template: `dotnet new matcontrols`,
from `MaterialAOTWasm.Controls.Template`. Its controls come from
`MaterialAOTWasm.Controls` as one DLL, and the project holds no control file.

Each compiles with NativeAOT-LLVM and publishes to one `.wasm` file.

## Install and make a project

```bash
dotnet new install MaterialAOTWasm.Templates
dotnet new mataot -n MyApp
cd MyApp
```

For the `.razor` page, use `dotnet new mataotrazor -n MyApp` instead. For the
page whose controls come from a DLL:

```bash
dotnet new install MaterialAOTWasm.Controls.Template
dotnet new matcontrols -n MyApp
```

## Build and open it

```bash
dotnet run               # publishes, serves http://127.0.0.1:8123/ and opens it
```

`dotnet run` publishes into `bin/<Configuration>/net10.0/browser-wasm/run` and
serves that folder, so a change shows after a reload. Ctrl+C stops it. Add
`-- --port 9000` for another port, or `-- --no-open` to keep the browser shut.

To publish to a folder:

```bash
dotnet publish -c Release -o out
```

The package finds the Emscripten packs that `wasm-tools` installs and sets the
linker values. Serve `out/` with any static server that sends `application/wasm`.

## Run and debug

Add debug info to the module with one switch. A breakpoint then opens the source
file, and a stack trace keeps method names:

```bash
dotnet run --property:MaterialAOTWasmDebug=true
```

`dotnet watch` can rebuild and restart the server after a change, but the module
has no hot reload. Use `--no-hot-reload` and the debug switch:

```bash
dotnet watch --no-hot-reload run --property:MaterialAOTWasmDebug=true
```

Each change does a full publish and restart, so it takes several seconds. Add
`-- --no-open` to keep the browser shut.

## What is in the project

- `MaterialAotApp.csproj`: the package references, and `index.html` plus
  `material.css` copied into the publish folder. The `.razor` template names
  `MaterialAotRazorApp.csproj`, and it sets `MaterialRazorLibrary`, so the
  control library adds its `.razor` files to the build.
- `App.razor` (`.razor` templates only): the page. It names the controls, and
  `_Imports.razor` gives it their namespace. The `matcontrols` project adds
  `MaterialAOTWasm.Controls` instead of `MaterialAOTWasm.Web`, and leaves out
  `MaterialRazorLibrary`, so no control file enters its build. It also adds
  nothing else: that one package brings the runtime and the build steps.
- `Program.cs`: `Main` hands the page a pointer to `Start`, a
  `[UnmanagedCallersOnly]` method that builds the page.
- `index.html`: the page shell. It sets `Module.onMaterialStart`, so C# starts
  when the module is ready.
- `appsettings.json`, `appsettings.Development.json` and
  `appsettings.Production.json`: the values of the page, one file for each mode.
  `settings.js` loads them before the page starts, and the page reads them with
  `Env.Get("API_URL")`. The page of the `.razor` templates shows the mode, the
  app name and the API address, so a new app starts with them. A local host
  counts as development. To make the page production, set `window.MaterialMode`
  to `"production"` in `index.html`, or set `window.MaterialEnv` before
  `settings.js` runs.
- `nuget.config`: adds the feed that holds the NativeAOT-LLVM release
  candidate.

## What you need

- .NET SDK 10 or 11. The .razor template builds with C# 15, so use SDK 11 for
  it.
- The wasm tools, which bring emscripten: `dotnet workload install wasm-tools`.
- You do not need Git Bash or Python.
