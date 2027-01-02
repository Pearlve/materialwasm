# Migration guide

This guide helps you move an app to a new MaterialWasm release. Each section
lists the changes that can affect an existing project. The full release history
is in [CHANGELOG.md](CHANGELOG.md).

## 0.7.16

No app code change is needed for a project that targets `net11.0`. This release
targets `net11.0` only: the libraries, sample apps, tests, templates and tools
no longer build for `net10.0`. Update a project that targets `net10.0` to
`net11.0` before you upgrade.

## 0.5.0

No app code change is needed to upgrade. This release adds the theme controls,
locales, data views, chart variants, two templates, the test harness and the
quality checks. The template packages reference version `0.5.0`.

Some behavior is different:

- `MaterialTheme.SetMode` and `MaterialTheme.SetAccent` keep the current density,
  shape and direction. `Apply` also keeps them, and clears a custom seed color.
  `SetAccent` clears the seed color too.
- Every C# field with an `Error` method now sets `aria-describedby` on its input
  and puts a unique id and `aria-live="polite"` on the error message. Screen
  readers announce the error when it appears. A control that removes its error
  also removes the link and the live attributes.
- The `mataotstarter` and `mataotpwa` templates are new. `mataot`, `mataotrazor`
  and `matcontrols` keep their project layout.
- The Deploy workflow now runs `check-a11y.mjs` and `check-visual.mjs` before it
  publishes the demo site. A fork that deploys its own site needs these scripts
  only if it keeps the workflow.

## 0.4.19

No app code change is needed. This release updates the Publish workflow so the
NuGet push runs after a browser check of all templates. The template packages
reference version `0.4.19`.

If you build from source, run `dotnet restore` after you update the checkout so
the project files pick up the current package version.

## 0.4.18

The theming work changes the colours of the default surface tokens.

- In the light scheme, the root tokens apply at the top level, so a
  `ThemeProvider` with the light scheme keeps its own accent.
- `surface-dim`, the positive stat trend colour and the five
  `surface-container` tokens now use the accent. They no longer keep a fixed
  violet tint.
- The theming section on the demo site reads the scheme and accent from
  `MaterialTheme`.
- New browser checks in `check-theme.mjs` cover the scheme and accent controls
  and both `ThemeProvider` examples.

If your app overrides a `--md-surface-container*` token and expects the old
fixed value, remove the override or write your own value with the accent you
want. If you copied the old token block from the demo site, replace it with the
current block in `MaterialWasm/wwwroot/material.css`.

## 0.4.17

This release changes where Debug and Release builds run and how you start them.

- Debug and Release builds target `net11.0`; Debug uses the .NET 11
  browser-wasm (Mono) runtime and Release uses the NativeAOT-LLVM
  single-`.wasm` output.
- Install .NET SDK 11 and run `dotnet workload install wasm-tools` on a new
  machine. The libraries target `net11.0`.
- `dotnet run` in Debug starts WasmAppHost and serves the page files, route
  pages and router. The page calls `dotnet.runMain()`, and Debug turns hot
  reload off so a missing browser-tools settings file gives no console error.
- The templates include `.vscode` launch and task files for Chrome and Edge,
  and `Properties/launchSettings.json` for the Debug run. Update a copied
  template from the current template if you want those files.
- The Razor and Controls templates use `ButtonVariant.Outlined` in their sample
  button. If your copied page used a different variant with a string value,
  change it to the shared enum value.
- The publish and deploy workflows use the .NET 11 SDK.

For Debug breakpoints in a copied template, keep `dotnet run -c Debug
--launch-profile http`. For Release AOT browser debugging, publish with
`-p:MaterialAOTWasmDebug=true` as described in [DEBUGGING.md](DEBUGGING.md).

## Next release

These changes are in the current work on `open-runtime` and are not in a
published package yet. No existing call is removed.

- Release builds now target `net11.0` and use the `GerardSmit.NativeAOT.LLVM`
  11.0.1-llvm.6 SDK from nuget.org. Remove the
  `Microsoft.DotNet.ILCompiler.LLVM` and runtime package references and the
  `dotnet-experimental` package source; the templates show the new SDK imports.
  Debug and Release both target `net11.0`.

## Adopting the theme controls

The Theming page on the demo site shows the current controls. In C#, call
`MaterialTheme` before you build the page:

```csharp
MaterialTheme.Apply(ThemeMode.Dark, Accent.Blue);
MaterialTheme.SetDensity(...);       // compact, standard or comfortable
MaterialTheme.SetShape(...);         // small, default or large
MaterialTheme.SetDirection(...);     // left to right or right to left
MaterialTheme.ApplySeed("#0b57d0");  // derive tokens from one brand colour
```

The exact enum names and methods are listed in `MaterialWasm/Theme/MaterialTheme.cs`
and [MaterialAOTWasm/CONTROLS.md](MaterialAOTWasm/CONTROLS.md); check those files
for the current spelling of each value. A seed colour
sets the accent from a hex value; call the reset method or `SetAccent` to return
to one of the five named accents. The demo site writes the selected tokens into
a copyable CSS block, so a static site can keep the same values without C#.

For a `.razor` page, use the theme provider or call `MaterialTheme` from the
page's code block. The controls read the same CSS custom properties as the C#
path.

## Adopting RTL and localization

`MaterialTheme` exposes the page direction. Set right-to-left for languages
such as Arabic, Hebrew, Persian or Urdu, and set it back to left-to-right when
the user changes language. The stylesheet uses logical properties where it can
and has right-to-left overrides for the drawer, app bar, fields and switch.

Use the locale helpers for numbers and dates instead of formatting with the
current machine culture. The helpers keep the decimal separator, thousands
separator and date order of the selected locale. A locale change also selects a
right-to-left direction when the locale is an RTL language. `MaterialLocale.Text`
and `Digits` translate the built-in text of `DataGrid` paging, filter, export, row
details, cell editing and group controls, the `Table` row details labels, the date
and time pickers, and the scheduler month and editor controls. Check the helper
names in `MaterialWasm/Core/Localization.cs` and the Theming demo.

## Adopting the data and chart features

The data controls remain compatible with existing `DataGrid` and `Chart` calls.
The next release adds optional features:

- `DataGrid` saved views store and restore the current search, page size and
  page. Column resizing uses a handle in each header. Virtualized rows keep
  long tables responsive.
- `TreeTable` shows nested rows with expandable parents. Existing `TreeView`
  and `TreeItem` calls are unchanged.
- `Chart` adds more variants and live-update helpers. Existing `Line`, `Bar`
  and `Area` values draw the same way. New chart classes are styled by the same
  `material.css` sheet.

The Data page on both demo sites shows the new calls and the C# examples. The
reference entries are in [MaterialAOTWasm/CONTROLS.md](MaterialAOTWasm/CONTROLS.md)
and the `.razor` parameters are listed on each control page.

## Adopting the new templates

The template packages now include two more templates beside `mataot`,
`mataotrazor` and `matcontrols`:

```bash
dotnet new install MaterialAOTWasm.Templates
dotnet new mataotstarter -n MyStarter
dotnet new mataotpwa -n MyPwa
```

`mataotstarter` wires client-side routing, an API request page and a sign-in
page. Set `API_URL` in `appsettings.json` or `appsettings.<Mode>.json` to the
base address of your API.

`mataotpwa` adds a web manifest, a service worker and an install action to the
`.razor` app shell. Publish the Release output to a static host over HTTPS for
the service worker and install action to work.

Both templates include the same `.vscode` files and launch settings as the
existing templates. Copy any new launch configuration from a fresh template if
you want the same editor setup. The template sources and their README live in
`MaterialAOTWasm.Templates/`.
