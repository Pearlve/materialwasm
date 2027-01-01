# MaterialAOTWasm app templates

Four templates in this package, one module each:

- `dotnet new mataot` makes a Material 3 page in C#. The page uses the
  [MaterialAOTWasm](https://www.nuget.org/packages/MaterialAOTWasm) package,
  which holds the controls in C# and no `.razor` file.
- `dotnet new mataotrazor` makes a `.razor` page. The page uses the
  [MaterialAOTWasm.Web](https://www.nuget.org/packages/MaterialAOTWasm.Web)
  control library, so the controls are `.razor` files you own.
- `dotnet new mataotstarter` makes a `.razor` starter app. It has hash routing
  between Home, Dashboard and Sign in, an API call helper through `HttpClient`,
  and a `SignInCard` wired to `AuthApi`.
- `dotnet new mataotpwa` makes an installable `.razor` app. It adds
  `manifest.webmanifest`, `icon.svg` and `service-worker.js`, registers the
  service worker for offline caching, and shows an Install app button when the
  browser offers one.

The DLL path has its own package and its own template: `dotnet new matcontrols`,
from `MaterialAOTWasm.Controls.Template`. Its controls come from
`MaterialAOTWasm.Controls` as one DLL, and the project holds no control file.

Debug runs as standard .NET 11 browser-wasm (Mono) for C# debugging. Release publishes one NativeAOT-LLVM `.wasm` file (net11.0), with no `_framework` folder.

## Install and make a project

```bash
dotnet new install MaterialAOTWasm.Templates
dotnet new mataot -n MyApp
cd MyApp
```

For the `.razor` page, use `dotnet new mataotrazor -n MyApp` instead. For a
starter with routing, an API call and sign-in, use
`dotnet new mataotstarter -n MyApp`. For an installable app with offline
caching, use `dotnet new mataotpwa -n MyApp`. For the page whose controls come
from a DLL:

```bash
dotnet new install MaterialAOTWasm.Controls.Template
dotnet new matcontrols -n MyApp
```

## Build and open it

```bash
dotnet run                        # Debug: .NET 11 Mono, C# debugging
dotnet publish -c Release -o out  # Release: NativeAOT-LLVM, one .wasm, no _framework
```

`dotnet run` (Debug) starts WasmAppHost and serves the page on the address in
`Properties/launchSettings.json` (`http://localhost:5201` for `mataot`, `5202`
for `mataotrazor`, `5203` for `matcontrols`, `5204` for `mataotstarter` and
`5205` for `mataotpwa`). The browser debug proxy lets VS / VS Code debug C#,
including `.razor` through `#line` mapping. `dotnet publish -c Release`
produces the trimmed `net11.0` NativeAOT-LLVM single-`.wasm` output.

## Run and debug

**Debug** uses the .NET 11 browser-wasm (Mono) runtime for normal managed C#
debugging. **Release** keeps the NativeAOT-LLVM single-`.wasm` publish
(net11.0). Each template includes `.vscode` launch and task files for Chrome
and Edge, and `Properties/launchSettings.json`; the task runs
`dotnet run -c Debug --launch-profile http`.

```bash
dotnet run                        # Debug: Mono, C# debugging
dotnet publish -c Release -o out  # Release: one .wasm, no _framework
```

For Release AOT browser DWARF debugging, opt in explicitly:

```bash
dotnet publish -c Release -p:MaterialAOTWasmDebug=true -o debug-out
```

`<MaterialAOTWasmDebugInfo>true</MaterialAOTWasmDebugInfo>` keeps the line table
without stack-trace names. Release AOT debug info increases size; the normal
Release publish stays stripped. The `.vscode` files start the Debug Mono launch;
they do not add a Release DWARF configuration.

The Razor pass writes `#line` directives that point back to the original
`.razor` files, so a breakpoint opens your page or control, not the generated
C# under `obj/material-razor/gen`. To debug the Release AOT module, serve
`debug-out` with any static web server. In Chrome or Edge, install the **C/C++
DevTools Support (DWARF)** extension, allow access to file URLs, open DevTools →
**Sources**, and set a breakpoint in your `.razor` file. For VS Code, install
the **WebAssembly DWARF Debugging** extension
(`ms-vscode.wasm-dwarf-debugging`).

Controls from the `MaterialAOTWasm.Web` package are compiled from the NuGet
cache, so the debugger opens them there. Run `material add <name> --razor` in
the project to copy a control into your own folder and edit it. If a module was
built on another machine, map the build machine's absolute source paths to your
local checkout in the DWARF extension settings or launch configuration.

`dotnet watch` can rebuild and restart the server after a change, but the module
has no hot reload. Use `--no-hot-reload`; each change does a full build and
restart:

```bash
dotnet watch --no-hot-reload run
```

Add `-c Release` for the Release AOT configuration. In a Release run,
`-- --no-open` keeps the `serve.js` browser shut.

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
  when the module is ready. In `mataotpwa` it also links the manifest and icon,
  registers `service-worker.js`, and wires the Install app button.
- `manifest.webmanifest`, `icon.svg` and `service-worker.js` (`mataotpwa`
  only): the install metadata, the app icon, and the offline cache of the shell.
- `appsettings.json`, `appsettings.Development.json` and
  `appsettings.Production.json`: the values of the page, one file for each mode.
  The `.razor` templates add an app-owned `AppSettings.cs` that loads them with
  the runtime library's `BrowserHttpHandler` and the JSON configuration provider
  of the .NET hosting extensions before the page starts, and sets
  `AuthApi.BaseUrl` and `AuthApi.Send`. The page receives the mode, the app name and the API address
  as parameters. A local host (`localhost`, `127.0.0.1` or `::1`) counts as
  development; any other host counts as production.
- `.vscode` and `Properties/launchSettings.json`: the editor launch and task
  files for the Debug Mono run.
- `nuget.config`: uses nuget.org, which supplies the NativeAOT-LLVM SDK and its
  packages.

## What you need

- .NET SDK 11. Release and Debug builds target `net11.0`. Release uses the
  `GerardSmit.NativeAOT.LLVM` 11.0.1-llvm.6 SDK, which restores the compiler,
  runtime and Emscripten 6.0.2 packages from nuget.org. The `.razor` templates
  build with C# 15.
- The wasm tools for Debug Mono builds: `dotnet workload install wasm-tools`.
- You do not need Git Bash or Python.

