# MaterialFileApp

A file-based .NET app with `.razor` controls. It has no `.csproj`. The main
file `MaterialFileApp.cs` holds the directives, the entry point and the
renderer. `App.razor` is the page, and the controls come from the
`MaterialAOTWasm.Controls` NuGet package.

## Build and run

Install the WebAssembly workload and .NET SDK 11 first. The `nuget.config` file
adds the experimental feed that holds the NativeAOT-LLVM compiler packages.

```sh
cd MaterialFileApp
dotnet publish MaterialFileApp.cs -c Release -o out
node ../MaterialAOTWasm/buildTransitive/serve.js --root out
```

Open the address that `serve.js` prints.

## Browser check

The Deploy workflow runs `check-fileapp.mjs` against packages packed from the
same tree. To run it by hand, pack the packages first:

```sh
dotnet build MaterialAOTWasm.Base -c Release
dotnet pack MaterialAOTWasm.Web -c Release -o nupkg
dotnet pack MaterialAOTWasm.Controls -c Release -o nupkg
node check-fileapp.mjs --packages nupkg
```

## How it fits together

- **Directives:** `#:package` and `#:property` in `MaterialFileApp.cs` replace
  the project file. The empty `PublishAot=` cancels the file-based default of
  `true`, because the SDK rejects NativeAOT for `browser-wasm`. The empty value
  keeps the NativeAOT-LLVM path that the templates use.
- **Razor pass:** the controls package carries the Razor pass. It finds
  `App.razor` and `_Imports.razor` in this folder and writes C# that the app
  compiles.
- **Names:** the file-based app uses its file name as the root namespace. The
  page class is `MaterialFileApp.App`, and `_Imports.razor` adds
  `MaterialRazorControls.Components.Material`.
- **Content files:** `Directory.Build.targets` adds `index.html` and the
  package `material.css` to the publish output. A file-based app copies no
  content files by default.
