# Debugging guide

This guide covers the two ways to debug a MaterialWasm app:

| Goal | Build | Debugger |
| --- | --- | --- |
| Debug C# and `.razor` quickly | Debug (`net11.0`, Mono browser-wasm) | VS Code or VS with the .NET WebAssembly debugger and the browser debug proxy |
| Inspect a Release ahead-of-time module | Release (`net11.0`, NativeAOT-LLVM) with `MaterialAOTWasmDebug=true` | Chrome/Edge DevTools with the DWARF extension, or VS Code with WebAssembly DWARF Debugging |

Use Debug first. It starts faster, keeps normal C# symbols, and works with
breakpoints in `.razor` files. Use Release AOT DWARF when you need the exact
optimized module or a bug that only shows in the Release build.

## Prerequisites

- **.NET SDK 11** (the libraries target `net10.0` and `net11.0`; apps target
  `net11.0` for both Debug and Release).
- Release builds use the `GerardSmit.NativeAOT.LLVM` 11.0.1-llvm.6 SDK, which
  restores the compiler, runtime and Emscripten 6.0.2 packages from NuGet.
  Debug builds use the Mono browser-wasm runtime and the `wasm-tools` workload:
  `dotnet workload install wasm-tools`.
- **VS Code** with the C# extension (`ms-dotnetools.csharp` / C# Dev Kit for
  debugging) and Chrome or Edge.
- For Release AOT DWARF in **Chrome or Edge**: the **C/C++ DevTools Support
  (DWARF)** extension from the Chrome Web Store. Allow the extension access to
  file URLs when the page asks.
- For Release AOT DWARF in **VS Code**: the **WebAssembly DWARF Debugging**
  extension (`ms-vscode.wasm-dwarf-debugging`).

The templates include `.vscode/launch.json`, `.vscode/tasks.json` and
`Properties/launchSettings.json` for the Debug Mono flow. The launch
configurations are `Debug (Mono, Chrome)` and `Debug (Mono, Edge)`.

## 1. Debug both paths with the Mono runtime

Debug builds use the standard .NET 11 browser-wasm runtime. `dotnet run` starts
WasmAppHost, serves the page at the printed address and starts the browser
debug proxy.

```bash
dotnet run -c Debug --launch-profile http
```

Each template has its own address:

| Template | Address |
| --- | --- |
| `mataot` | `http://localhost:5201/` |
| `mataotrazor` | `http://localhost:5202/` |
| `matcontrols` | `http://localhost:5203/` |

### VS Code, step by step

1. Open the app folder in VS Code.
2. Open **Run and Debug** (`Ctrl+Shift+D`).
3. Pick **Debug (Mono, Chrome)** or **Debug (Mono, Edge)**.
4. Press `F5`. VS Code runs the `run` task:
   `dotnet run -c Debug --launch-profile http`, waits for the `App url:`
   line, then opens the browser at the launch URL.
5. Set a breakpoint in `Program.cs`, in a C# control, or in a `.razor` file.
6. Use the browser as normal. The debugger stops at the breakpoint. The
   Variables, Call Stack and Watch views work as in a normal .NET debug session.

If the app has no `.vscode` files, add this launch configuration:

```json
{
  "version": "0.2.0",
  "configurations": [
    {
      "name": "Debug (Mono, Chrome)",
      "type": "chrome",
      "request": "launch",
      "url": "http://localhost:5202",
      "webRoot": "${workspaceFolder}",
      "preLaunchTask": "run"
    }
  ]
}
```

The matching task starts the app in the background:

```json
{
  "version": "2.0.0",
  "tasks": [
    {
      "label": "run",
      "type": "process",
      "command": "dotnet",
      "args": ["run", "-c", "Debug", "--launch-profile", "http"],
      "isBackground": true,
      "problemMatcher": {
        "owner": "dotnet-run",
        "pattern": [{ "regexp": "^$" }],
        "background": {
          "activeOnStart": true,
          "beginsPattern": "^.*$",
          "endsPattern": "^App url: http://localhost:5202"
        }
      }
    }
  ]
}
```

Change the port to `5201` for `mataot` or `5203` for `matcontrols`.

### How `.razor` breakpoints map to C#

The Razor pass compiles each `.razor` file to C# under
`obj/material-razor/gen`. The generated C# contains `#line` directives that
point back to the real `.razor` file, and the Debug build's portable PDB keeps
the `.razor` source paths. A breakpoint on a line in `App.razor` or a control
opens that `.razor` file, not the generated C#.

MaterialWasm does not emit a JavaScript source map for `dom.js` or the
Emscripten glue. Source mapping for your C# and `.razor` code comes from the
`#line` directives and the portable PDB or DWARF line table.

### Rebuild while you edit

An ahead-of-time module cannot use hot reload, and Debug disables the hot reload
client so the browser console stays clean. Use watch with hot reload off to
rebuild and restart after a change:

```bash
dotnet watch --no-hot-reload run
```

Add `-c Release` for a Release AOT run. In a Release run, `-- --no-open` keeps
the browser closed.

### Library controls and the NuGet cache

With `MaterialRazorLibrary=true`, the `.razor` controls are compiled from the
`MaterialAOTWasm.Web` package in the NuGet cache, usually
`~/.nuget/packages/materialaotwasm.web/<version>/Razor`. The debugger opens
those files from the cache. To step through and edit a control, copy it into
the app:

```bash
material add <name> --razor
```

The copied control then lives in your project and builds with your page.

## 2. Debug a Release AOT module with DWARF

A normal Release publish removes debug information to keep the module small. To
debug the Release AOT module, publish again with debug info switched on:

```bash
dotnet publish -c Release -p:MaterialAOTWasmDebug=true -o debug-out
```

You can also keep the switch in the project file:

```xml
<MaterialAOTWasmDebug>true</MaterialAOTWasmDebug>
```

`MaterialAOTWasmDebug=true` keeps the line table and the stack-trace method
names. Related switches:

- `MaterialAOTWasmDebug=false` removes the debug info and stack-trace names
  (the normal Release default).
- `MaterialAOTWasmDebugInfo=true` keeps the line table alone without the
  stack-trace method names.

The debug module is much larger than a stripped Release module. Do not ship a
`debug-out` folder to production. Run `node scripts/size-report.mjs` or compare
the `.wasm` files to see the difference.

### Serve the debug build

Serve the output with any static server that sends `application/wasm` for
`.wasm`:

```bash
python -m http.server 8080 --directory debug-out
```

Open `http://localhost:8080/` in Chrome or Edge.

### Chrome or Edge, step by step

1. Install the **C/C++ DevTools Support (DWARF)** extension.
2. Open the extension details page and enable access to file URLs.
3. Open `http://localhost:8080/` and open DevTools (`F12`).
4. Go to **Sources**. Open the page's file tree and find the `.wasm` module or
   the `.razor` source file in the tree.
5. Set a breakpoint in your C# or `.razor` source file.
6. Reload the page and use the app. The debugger stops at the breakpoint.
7. If a stack trace is shown, enable the debug switch so method names stay in
   the module (`MaterialAOTWasmDebug=true`).

### VS Code, step by step

1. Install **WebAssembly DWARF Debugging** (`ms-vscode.wasm-dwarf-debugging`).
2. Serve `debug-out` as shown above.
3. Add a launch configuration that opens the served page. Keep the browser
   profile so the DWARF support stays in the browser:

```json
{
  "version": "0.2.0",
  "configurations": [
    {
      "name": "Release AOT DWARF (Chrome)",
      "type": "chrome",
      "request": "launch",
      "url": "http://localhost:8080/",
      "webRoot": "${workspaceFolder}/debug-out",
      "userDataDir": false
    }
  ]
}
```

4. Start the configuration, set a breakpoint in the `.razor` or `.cs` file, and
   reload the page.
5. Use the Debug Console for the page console. In the AOT runtime,
   `System.Console` writes nothing; use `Aot.Log` and `Aot.Error`, or a small
   console shim, to get messages on the page console.

VS Code WebAssembly DWARF debugging is still limited in some views, especially
variable inspection. Use Chrome/Edge DevTools when you need the full view, and
use the Debug Mono flow for day-to-day source debugging.

### Debug a module built on another machine

DWARF line tables store the source paths from the build machine. If you debug a
module built in CI, in a container or in another folder, the debugger may not
find the file. Options:

- Build the debug module on your local machine with the same commit.
- Put the checkout at the same absolute path as the build machine, or use a
  symlink with that path.
- In VS Code, map the old path to your checkout in the launch configuration
  when the DWARF support offers a path override. If the override does not apply
  to your version, use a local build.

The library controls from the NuGet cache also carry build paths. Copy a control
with `material add <name> --razor` when you want to step through it locally.

## Troubleshooting

**The page is blank or the console says the module failed to load.**
Check that `.wasm` is served as `application/wasm`, and serve the folder over
HTTP, not `file://`. A page opened from disk cannot fetch the module in most
browsers.

**Debug breakpoints are not hit in Release.**
A normal Release build is stripped. Publish with
`-p:MaterialAOTWasmDebug=true`, or use a Debug build (`dotnet run`) first. Make
sure the browser loaded the new module: hard reload or serve with cache disabled.

**The `.razor` breakpoint opens generated C# or moves to the wrong line.**
Check that the Debug build used the Razor pass and that `obj/material-razor/gen`
holds the generated C#. Do not edit the generated C#; edit the `.razor` file.
If you debug a Release AOT module, make sure `MaterialAOTWasmDebug=true` was set
on the publish command, not only in a Debug configuration.

**The browser opens an old page or module.**
WasmAppHost and static servers can cache files. Stop the server, rebuild, and
hard reload. Use a fresh server port if a browser proxy still holds the old
address. For Release debug builds, check the timestamp of `debug-out` files.

**The browser shows `App url` never appears or `dotnet run` hangs.**
Stop the old process that holds the port, then run again. On Windows, check for
a leftover `dotnet` or browser process. If a watchdog restarts a failed build,
check the terminal for restore or Emscripten errors.

**The debugger shows no symbols or no variables in Release AOT.**
Check that `MaterialAOTWasmDebug=true` reached the publish, and that the module
is not stripped by another switch. `MaterialAOTWasmDebugInfo=true` keeps only
the line table, so use `MaterialAOTWasmDebug=true` for stack-trace method names
and the fuller DWARF data.

**The debug module is too large.**
That is expected with debug info. Use a normal Release publish for production,
and use Debug (`dotnet run`) for local debugging. Measure with
`node scripts/size-report.mjs`; see [SIZE.md](SIZE.md).

**`Console.WriteLine` shows nothing in a Release AOT app.**
`System.Console` is silent in the NativeAOT-LLVM runtime. Use `Aot.Log` and
`Aot.Error`, or keep a small console shim that writes to the page console.

**A build fails while linking or at random in the linker.**
The NativeAOT-LLVM SDK restores the Emscripten 6.0.2 packages from NuGet. Retry
once after a failure; a tool process can fail while it releases a file. In this
repository, `dotnet build-server shutdown` clears a stuck compiler server before
a rebuild.
