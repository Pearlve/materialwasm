# MaterialAOTWasm

**Material Design 3 components in C#, compiled ahead of time to WebAssembly.**

This package holds the Material Design 3 components in C#, compiled ahead of
time to WebAssembly with NativeAOT-LLVM.

**Version:** 0.2.1 · **License:** MIT

## What is inside

- All components, the theme and the reactive helpers, as `MaterialAOTWasm.dll`.
- The ahead-of-time DOM back end. A DOM element is an `int` handle into a table
  in `dom.js`, and every call is a `DllImport` into the module.
- `dom.js`, the JavaScript that owns the element table and the string buffer.
  The package passes it to the linker for you.
- `material.css`, the stylesheet with light and dark schemes and five accent
  palettes.
- `Aot.SetStart`, `Aot.Log` and `Aot.Error`, the three calls an app needs.
- The build settings this app type needs: trimmed, no globalization, one
  exported function. Each value keeps a value the app sets. The app sets
  `<RuntimeIdentifier>browser-wasm</RuntimeIdentifier>` itself, because a
  package cannot set it before the first restore.

Every control is written up in **[CONTROLS.md](CONTROLS.md)**: the call that
makes it, its members and a short example.

## Start a new app

The template makes a complete project:

```bash
dotnet new install MaterialAOTWasm.Templates
dotnet new mataot -n MyApp
cd MyApp
bash publish.sh
python serve.py
```

That project publishes to WebAssembly with one command. Look at its files to
see every part.

## Development and production

The page tells the app which mode it runs in, so one build serves both. Three
files hold the values, and the app reads the base file, then the file of the
mode, then the values of the page:

```text
appsettings.json
appsettings.Development.json
appsettings.Production.json
```

```json
{
  "MODE": "development",
  "API_URL": "http://localhost:5000/api"
}
```

A server page can override one value without a new build:

```html
<script>
  window.MaterialEnv = { MODE: "production", API_URL: "https://api.example.com" };
</script>
```

In C#, `Env.Mode`, `Env.IsDevelopment` and `Env.IsProduction` read the mode, and
`Env.Get("API_URL")` reads a value. A local host counts as development. The
sample page also takes the mode from the build: run `MATERIAL_ENV=production
bash build.sh` and the page says production. `CONTROLS.md` has the full list of
members.

## Add the package to an app you have

```bash
dotnet add package MaterialAOTWasm
dotnet add package Microsoft.DotNet.ILCompiler.LLVM --version "10.0.0-*"
```

`10.0.0-*` asks NuGet for the newest build of the compiler, so the app takes a
later one as soon as it is published. Write an exact version instead when two
builds of the same commit must use the same compiler.

NuGet does not let one package add a package reference to an app, so add the
compiler yourself. It also needs its native tools for the machine that builds:
`runtime.win-x64.Microsoft.DotNet.ILCompiler.LLVM` or
`runtime.linux-x64.Microsoft.DotNet.ILCompiler.LLVM`, with the same range.

The project file then needs only this:

```xml
<Project Sdk="Microsoft.NET.Sdk">
  <PropertyGroup>
    <TargetFramework>net10.0</TargetFramework>
    <OutputType>Exe</OutputType>
    <Nullable>enable</Nullable>
  </PropertyGroup>

  <ItemGroup>
    <PackageReference Include="MaterialAOTWasm" Version="0.1.2" />
    <PackageReference Include="Microsoft.DotNet.ILCompiler.LLVM" Version="10.0.0-*" />
    <PackageReference Include="runtime.win-x64.Microsoft.DotNet.ILCompiler.LLVM" Version="10.0.0-*" />
  </ItemGroup>

  <ItemGroup>
    <Content Include="index.html" CopyToPublishDirectory="PreserveNewest" />
    <Content Include="$(MaterialAOTWasmCss)" Link="material.css"
             CopyToPublishDirectory="PreserveNewest" />
  </ItemGroup>
</Project>
```

## Publish

emcc, the linker step, reads four values from its config file, and the .NET SDK
does not set them. So a script sets them and runs the publish:

```bash
#!/usr/bin/env bash
packs="$(cd "$(dirname "$(command -v dotnet)")" && pwd)/packs"
sdk="$(ls -d "$packs"/Microsoft.NET.Runtime.Emscripten.3.1.56.Sdk.* | head -1)"
version="$(ls "$sdk" | sort -V | tail -1)"
tools="$sdk/$version/tools"
export DOTNET_EMSCRIPTEN_LLVM_ROOT="$tools/bin"
export DOTNET_EMSCRIPTEN_BINARYEN_ROOT="$tools"
export DOTNET_EMSCRIPTEN_NODE_JS="$(echo "$sdk" | sed 's/.Sdk./.Node./')/$version/tools/bin/node"
export EM_CACHE="$(echo "$sdk" | sed 's/.Sdk./.Cache./')/$version/tools/emscripten/cache"
dotnet publish -c Release -o out -p:EmscriptenSdkToolsPath="$tools/"
```

The template project has `publish.sh`, which finds the newest pack for you.
`EMSDK` also works: a full emscripten install carries its own paths, and the
compiler reads it before the packs.

## Controls

[CONTROLS.md](CONTROLS.md) has a section for each control: the constructor,
the members it adds, and a code example you can paste into `Start`. It starts
with the shape of a page, so you can read it top to bottom.

```csharp
page.Add(new Card(CardVariant.Outlined).Title("Release").Body("One module.").Root);
```

## Run and debug

`dotnet run` publishes the app into
`bin/<Configuration>/net10.0/browser-wasm/run` and serves that folder. It opens
the browser and prints the address. Press Ctrl+C to stop it.

```bash
dotnet run
dotnet run -- --port 9000   # another port
dotnet run -- --no-open     # do not open a browser
```

The server is `serve.js`, which the package puts next to its targets. It sends
`application/wasm` and `no-store`, so a change shows after a reload of the page.
The Node binary it needs comes from the emscripten pack, so a machine that can
publish the app can run it too.

`dotnet run` links the module on each start, so the first start takes about as
long as a publish. To step through the C# code in the browser developer tools,
keep debug info:

```bash
dotnet run -p:MaterialAOTWasmDebugInfo=true
```

`MaterialAOTWasmDotnetRun=false` turns the support off and keeps the SDK's own
Run step.

## Start the app

The page reads the start method from `Module.onMaterialStart`, once:

```html
<script>
  var Module = {
    onMaterialStart: function (start) { start(); },
    print: function (text) { console.log("[out] " + text); },
    printErr: function (error) { console.error(error); }
  };
</script>
<script src="./MyApp.js"></script>
```

`Main` hands the page the start method:

```csharp
using MaterialWasm;

public static unsafe class Program
{
    public static void Main() => Aot.SetStart(&Start);

    [UnmanagedCallersOnly]
    private static void Start()
    {
        MaterialTheme.Apply(ThemeMode.Light, Accent.Violet);

        var page = Dom.Div();
        page.Add(new Button("Hello", ButtonVariant.Filled).Root);
        Dom.Mount("#app", page);
    }
}
```

`[UnmanagedCallersOnly(EntryPoint = "start")]` does not work: the export thunk
would call the method from managed code, and the runtime aborts. A pointer
passed through `Aot.SetStart` does work.

## Notes

- Debug info is the largest part of a wasm module. For a `browser-wasm` build,
  the package turns debug info off and sets `StackTraceSupport=false`, so a
  small page is 0.8 MB instead of 4.9 MB. A library that uses the package keeps
  its own debug info. To keep debug info in the module, set
  `<MaterialAOTWasmDebugInfo>true</MaterialAOTWasmDebugInfo>` in your project.
  Set `StackTraceSupport` yourself to keep method names in a stack trace.
- `System.Console` writes nothing in this runtime. Use `Aot.Log` and
  `Aot.Error`, or keep a small shim.
- Everything runs on one thread, on the event loop.
- A static constructor in the back end allocates the string buffer before the
  first call. Do not call `Dom` from a field initializer: the buffer may not
  exist yet. Call it from the start method.
- Strings from the page arrive through a 64 KB buffer that grows to 4 MB. A
  longer string is cut and marked.

## License

This package is MIT.
