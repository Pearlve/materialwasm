# MaterialWasm

A **Material Design 3 component library written in C#**, built ahead of time
with NativeAOT-LLVM into one WebAssembly module. The controls also ship as
`.razor` files you copy into your project and own.

The IL compiler turns the C# into WebAssembly before the page loads, so no .NET
runtime goes to the browser. The page calls a few JavaScript DOM functions, and
the module calls back into the page for events. Components are ordinary C#
objects that build DOM nodes once and attach event handlers; the Material look
comes from a single CSS token sheet with light/dark schemes and eight accent
palettes.

No virtual DOM, no JavaScript framework, no runtime CSS-in-JS.

**Live demo:** <https://pearlve.github.io/materialwasm/>  
**Source:** <https://github.com/Pearlve/materialwasm>  
**Docs:** [Roadmap](ROADMAP.md) · [Migration guide](MIGRATIONS.md) · [Debugging](DEBUGGING.md) · [Size report](SIZE.md) · [Test harness](MaterialWasm.Testing/README.md)  
**Version:** 0.7.16  
**License:** [MIT](LICENSE)

## What's included

### Actions
- `Button` — filled, tonal, outlined, text and elevated variants; small, medium
  and large sizes; leading icons; full width and disabled states.
- `IconButton` — standard, filled, tonal and outlined variants.
- `SpeedDial` — a FAB that expands into a short list of labelled actions.
- `Fab` — regular and extended floating action button.
- `SplitButton` — a primary action joined to a menu of related actions.
- `ThemeToggle` — light/dark icon button that stays in sync with `MaterialTheme`.

### Inputs
- `TextField` — outlined and filled, floating labels, leading/trailing icons,
  supporting and error text, native input types.
- `TextArea` — multiline field with a floating label.
- `SelectField` — select styled as a Material field. It has one native value,
  or `Multi()` with ordered chips, `Values`, `SetValues` and `OnSelectionChanged`.
- `Autocomplete` — text field that filters a list of suggestions while the user
  types, with arrow-key, Enter and Escape handling. `Multi(max)` turns picks into
  chips; Razor adds `SelectedValues` and `SelectedValuesChanged`.
- `DatePicker` — docked month calendar with previous/next month, today marker
  and a selected day.
- `TimePicker` — clock dial with an hour step, a minute step and an AM/PM
  toggle.
- `SearchBar` — rounded search field with a clear action and Enter handling.
- `OtpField` — a row of single-digit boxes for a one-time code. Typing moves
  to the next box, Backspace steps back, a paste spreads over the boxes, and a
  full code calls `onComplete`.
- `FileField` — dashed drop-zone style picker that lists selected file names,
  clears the file, and plays audio files. A form reset clears it, stops the
  audio and releases the object URL.
- `MaterialForm` — form wrapper with submit routed to C#, plus `Validate()`,
  `NoValidate()`, `Reset()` and `OnReset(Action)`. `Reset()` clears the form
  errors.
- `ValidationProvider` — one rule per field. `Validate()` marks each field with
  its message and focuses the first one that fails. Fields clear their own error
  when the user edits them. Rules: `Required`, `Email` and `Check`.
- A required field shows a red star on its label, for fields, selects and
  checkboxes.

### Selection
- `Checkbox`, `RadioGroup`, `Switch`, `Slider`, `Chip` / `ChipSet`, `Segmented`.
- `Rating` — star score from one to five with a hover preview.

### Navigation and layout
- `TopAppBar`, `NavigationDrawer` (with mobile scrim), `Divider`, `Section`,
  `Container`, `Breadcrumbs`, `Tabs`, `Pagination`, `Accordion`, `Stepper`.
- `NavigationRail` and `NavigationBar` — compact vertical and bottom navigation.
- `BottomAppBar` — a bar of icon actions at the bottom edge with a slot for a
  FAB.

### Feedback and overlays
- `Dialog` (native `<dialog>` + backdrop), `BottomSheet`, `SideSheet` (slides
  in from either side edge), `Snackbar`, `Menu`,
  `ContextMenu` (opens at the pointer on right-click), `LinearProgress`,
  `CircularProgress`, `Alert`, `Banner` (in-flow message with an action and a
  dismiss control), `Badge`, `Avatar`, `Tooltip`.
- `Skeleton` — shimmering placeholder for text, circles, rectangles or
  paragraphs, plus a paragraph helper.
- `EmptyState` — centered placeholder with an icon, copy and optional action.

### Data display
- `Card` (elevated/filled/outlined, media, content, actions), `ListItem` /
  `MaterialList`, `Table` (with `Sortable()` headers and `Selectable()` rows),
  `ExpansionCard`, `Carousel`, `Timeline`.
- `DataGrid` — filtering, paging, editing, row details, saved views, column
  resizing, pinned columns, collapsible row grouping with summary rows, CSV
  export and virtualized rows.
- `TreeTable` — nested rows with expandable parents.
- `VirtualTable` — many rows in a scroll box. Both the C# and `.razor` controls
  make only the rows near the viewport and take the far rows off the page.
- `Chart` — line, bar, area, scatter and donut variants, named series, hover
  and focus value tips, and live-update helpers.

### Foundation
- `DomNode` — fluent wrapper around a DOM element: attributes, classes, styles,
  children, text/HTML, value/checked state, focus, scrolling and events.
- `Dom` — factories (`Create`, `Div`, `Span`, `Paragraph`, `Link`, `Icon`) and
  page helpers (mount, theme, scroll, title).
- `Icons` — 124 inline Material Symbols (outlined) rendered as SVG. `Icons.Names` lists every name, `Icons.Svg(name)` returns the markup and `Icons.Create(name)` makes a span.
- `ControlSize` — `Small`, `Normal` or `Large`. `Size(ControlSize)` on every
  control scales its height, padding, icon and text together.
- `MaterialSize` — one global size for every control (`SetGlobal(ControlSize.Small)`,
  `SetGlobal("large")` or `Reset()`). Every C# and .razor control takes the
  global size, and a change updates the controls already on the page. A control
  with `.Size(ControlSize)` keeps its own size.
- `Motion` — `FadeUp` and `FadeIn` entrance animations for any node. Cards rise
  on hover, dialogs and sheets fade in, and the clock hand and tab panels move
  between states. All motion stops under `prefers-reduced-motion`.
- `MaterialTheme` — light/dark plus Violet, Blue, Green, Orange, Rose, Teal, Indigo and Lime accents,
  density and shape scales, right-to-left direction, a seed-colour generator,
  `CssTokens()` for a copyable token block and locale-aware number and date
  formatting.
- `material.css` — Material 3 tokens, typography, elevation, state layers,
  ripples, responsive layout and every component style.

## Install from NuGet

The library ships as packages. Each path takes one reference:

- `MaterialAOTWasm` — the components in C#, with the DOM layer, the theme, the
  icons and the ahead-of-time back end. It holds no `.razor` file.
- `MaterialAOTWasm.Web` — the `.razor` controls as source, with the runtime they
  call, the stylesheet and the build steps. `dotnet new mataotrazor` uses it.
- `MaterialAOTWasm.Controls` — the same controls as one DLL, with the same
  runtime. `dotnet new matcontrols` uses it.
- `MaterialAOTWasm.Controls.Template` — `dotnet new matcontrols`, a project that
  uses the controls package alone and publishes one `.wasm`.
- `MaterialAOTWasm.Cli` — the `material` tool, which copies a control into a
  project and applies a token preset.

The project templates now number five: `mataot`, `mataotrazor`,
`mataotstarter` (routing, API and sign-in wiring) and `mataotpwa` (web
manifest, service worker and install support) ship in
`MaterialAOTWasm.Templates`, and `matcontrols` ships in
`MaterialAOTWasm.Controls.Template`. The template browser check verifies all
five from the packed packages before a publish.

`MaterialAOTWasm.Base` is not a package. Its runtime travels inside
`MaterialAOTWasm.Web`, and so inside `MaterialAOTWasm.Controls`.

### The ahead-of-time package

`MaterialAOTWasm` holds the components, built with NativeAOT-LLVM.

```bash
dotnet add package MaterialAOTWasm
```

It carries the C# library, `dom.js`, `material.css`, `Aot.SetStart` and the
build settings this app type needs. A targets file in the package links
`dom.js` into the module and lets the DOM P/Invoke calls resolve inside it.

Every control, with the call that makes it and an example, is in
[MaterialAOTWasm/CONTROLS.md](MaterialAOTWasm/CONTROLS.md).

To make a new app with every file it needs, use the template:

```bash
dotnet new install MaterialAOTWasm.Templates
dotnet new mataot -n MyApp
dotnet new mataotstarter -n MyStarter   # routing, API and sign-in wiring
dotnet new mataotpwa -n MyPwa            # offline cache and install support
cd MyApp
dotnet run             # Debug (Mono): C# debugging
dotnet publish -c Release -o out  # Release: one .wasm, no _framework
```

The `GerardSmit.NativeAOT.LLVM` 11.0.1-llvm.6 SDK brings the compiler, runtime
and Emscripten 6.0.2 packages from nuget.org, and sets the linker values.
`dotnet publish -c Release -o out` writes the static site, with a Brotli `.br`
file beside each static web file. Set `MaterialAOTWasmBrotli` to `false` to turn
this off.

## Quick start

Requirements: **.NET SDK 11** and **Node.js 22 or later** for the build scripts
and browser checks. Release builds use the `GerardSmit.NativeAOT.LLVM`
11.0.1-llvm.6 SDK, which restores the compiler, runtime and Emscripten 6.0.2
packages from nuget.org. Debug builds use the Mono browser-wasm runtime and the
`wasm-tools` workload (`dotnet workload install wasm-tools`). The two .razor
projects build with C# 15, and C# 15 needs SDK 11.

The code builds with **C# 14** and the libraries target both `net10.0` and
`net11.0`. The apps target `net11.0` for both Debug and Release. The version is
pinned in `Directory.Build.props` at the repository root, so every project uses
the same one. Do not set `LangVersion` to `latest`: that value follows the
installed SDK and can put C# 15 on an older runtime, which is unsupported.

The **.razor projects** are the exception: `MaterialAOTWasm.Web`, the .razor app
and the Razor pass that compiles the `.razor` files all set **C# 15**. The pass
needs the same version as the app, because it compiles the `.razor` files and the
app compiles the C# the pass writes. The Release output does not change: one
`.wasm` module, with no framework folder. The C# site and the `mataot` template
stay on C# 14.

```bash
dotnet restore
bash MaterialAotRazorSite/build.sh
python -m http.server 8080 --directory MaterialAotRazorSite/out
```

The page is at `http://127.0.0.1:8080/`. The C# page builds the same way:
`bash MaterialAOTSite/build.sh`.

Production build:

```bash
dotnet publish MaterialAotRazorSite/MaterialAotRazorSite.csproj -c Release -o publish
```

Serve `publish/` from any static web server. The deployment is fully static:
`index.html`, `material.css`, the JavaScript glue and one `.wasm` module.

## Debugging `.razor` controls

**Debug** builds target `net11.0` and use the standard .NET 11 browser-wasm
(Mono) runtime. `dotnet run` starts WasmAppHost, which serves the page files at
the printed address and opens the browser debug proxy. The Razor pass emits
`#line` directives to the original `.razor` files, and portable PDBs carry the
`.razor` source paths, so a breakpoint opens the `.razor` source you wrote.

**Release** builds target `net11.0` and publish the NativeAOT-LLVM single-`.wasm`
output, with no `_framework` folder.

```bash
dotnet run                        # Debug: Mono, C# debugging
dotnet publish -c Release -o out  # Release: one .wasm, no _framework
```

For Release AOT browser DWARF debugging, opt in explicitly:

```bash
dotnet publish -c Release -p:MaterialAOTWasmDebug=true -o debug-out
```

The same switch is an MSBuild property in the project:

```xml
<MaterialAOTWasmDebug>true</MaterialAOTWasmDebug>
```

In an AOT build, `<MaterialAOTWasmDebug>true</MaterialAOTWasmDebug>` keeps the
debug info and stack-trace names, and `-p:MaterialAOTWasmDebug=false` turns them
off. `<MaterialAOTWasmDebugInfo>true</MaterialAOTWasmDebugInfo>` keeps the source
line table without stack-trace method names. Release AOT debug info increases
size; the normal Release publish stays stripped. A Debug Mono build uses the
SDK's debug settings and portable PDBs.

- **VS / VS Code (Debug, recommended):** run `dotnet run` and use the normal
  .NET WebAssembly debugger and browser debug proxy. The templates include
  `.vscode` launch and task files for Chrome and Edge, and
  `Properties/launchSettings.json`; the task runs
  `dotnet run -c Debug --launch-profile http`.
- **Chrome or Edge (Release AOT DWARF):** install the **C/C++ DevTools Support
  (DWARF)** extension from the Chrome Web Store, allow file URL access, serve
  the `debug-out` folder with any static web server, then open DevTools →
  **Sources** and set breakpoints in your `.razor` files.
- **VS Code (Release AOT DWARF):** install the **WebAssembly DWARF Debugging**
  extension (`ms-vscode.wasm-dwarf-debugging`) and point it at the served
  `debug-out` page. The templates' `.vscode` files are for the Debug Mono
  launch; they do not add a Release DWARF configuration.
- **Library controls:** with `MaterialRazorLibrary=true` the controls compile
  from the `MaterialAOTWasm.Web` package in the NuGet cache
  (`~/.nuget/packages/materialaotwasm.web/<version>/Razor`), and the debugger
  opens those files from there. Copy a control into your project with
  `material add <name> --razor` when you want to change it. In this repository,
  the controls are in `MaterialAOTWasm.Web/Razor/`.
- **Other build machine:** DWARF stores the absolute paths of the build machine.
  When you debug a module built elsewhere (CI, a container or another folder),
  map the old source path to the local checkout in the DWARF extension options
  or your launch configuration.
- **No hot reload:** an ahead-of-time module is linked as a whole. Use
  `dotnet watch --no-hot-reload run` to rebuild and restart the Debug app after
  a change. A Release AOT change needs a full publish.

See [DEBUGGING.md](DEBUGGING.md) for the full source-map and VS Code guide.

### Deploying the demo

`dotnet publish` produces a self-contained static folder, so any static host
works. This repository is published to GitHub Pages from the `gh-pages` branch,
which contains exactly the contents of `publish/` (plus an empty `.nojekyll` so
Pages does not run Jekyll over the site):

```bash
dotnet publish MaterialAotRazorSite/MaterialAotRazorSite.csproj -c Release -o publish
touch publish/.nojekyll

git worktree add --detach .pages
git -C .pages checkout --orphan gh-pages
git -C .pages rm -r --cached . -q 2>/dev/null || true
cp -r publish/. .pages/
git -C .pages add -A
git -C .pages commit -m "Deploy demo"
git -C .pages push -f origin gh-pages
git worktree remove .pages --force
```

In the repository settings, **Pages → Build and deployment → Source** must be set
to *Deploy from a branch*, branch `gh-pages`, folder `/ (root)`. The site is then
served at `https://<owner>.github.io/<repo>/`.

The host must send `Content-Type: application/wasm` for the `.wasm` file; GitHub
Pages, Netlify, Cloudflare Pages, Vercel and any static server configured with a
standard MIME table all do this.

### Publishing the packages

The **Publish** workflow packs `MaterialAOTWasm`, `MaterialAOTWasm.Web`,
`MaterialAOTWasm.Controls`, `MaterialAOTWasm.Controls.Template`,
`MaterialAOTWasm.Cli` and `MaterialAOTWasm.Templates`, and pushes each one to
nuget.org. The key lives in a repository secret, so no one needs it in a shell:

To make a release, change `<Version>` in `Directory.Build.props` and add the
section with that heading in `CHANGELOG.md`. Every package reads the version
and the notes from those two places, so they cannot disagree. Before it pushes,
the workflow runs `node scripts/release-preflight.mjs`. The script checks a
clean tree, the version and changelog, the size docs and page budget, and the
packed packages. Run it locally after `dotnet pack` writes `nupkg/`.

```bash
gh secret set NUGET_API_KEY        # paste the key from nuget.org
```

GitHub reads a `workflow_dispatch` workflow from the default branch, so
`gh workflow run publish.yml` fails with `404` while `publish.yml` is only on
another branch. Start the run in one of these ways:

```bash
gh workflow run publish.yml --ref main     # once the file is on main
git tag v0.2.2 && git push origin v0.2.2   # a tag runs the copy on that commit
```

A tag works without the file on the default branch. The workflow stops at once
when the secret is missing, so a click cannot publish by accident.

## The components as source (in progress)

`material` copies a control's C# file into your project, records it in
`material.json`, and leaves it there to read and change. The behavior stays in
the package. The
plan and the open steps are in [DESIGN.md](DESIGN.md).

```bash
dotnet run --project MaterialAOTWasm.Cli -- list
dotnet run --project MaterialAOTWasm.Cli -- add button data-grid
dotnet run --project MaterialAOTWasm.Cli -- update
dotnet run --project MaterialAOTWasm.Cli -- apply forest
```

`material.json` records the tool version and a hash for each copied file. `add`
and `update` say `copied`, `replaced`, `unchanged` or `kept` for each file, and a
copy you changed stays as it is. When the record names another tool version, the
tool prints a warning: a stale binary carries old sources, so build the tool
again before you copy.

### Token presets

`material apply <preset>` restyles a built page through CSS tokens, with no C#
rebuild. The tool carries four token files under
`MaterialWasm/wwwroot/presets/`:

- `default` — violet accent and the default Material 3 shape scale.
- `forest` — green accent and tight corners.
- `ocean` — blue accent and round corners.
- `sunset` — orange accent and the default shape scale.

Each preset sets `--md-accent` and the five `--md-shape-*` tokens. `material.css`
derives the other colour roles from `--md-accent` with `color-mix`, in light and
dark schemes, so the page follows the new preset without a C# change.

```bash
material apply forest          # write material-preset.css and link it in index.html
material apply --list          # show the preset names
material apply ocean --dry-run # print the changes and write nothing
```

The command writes `material-preset.css` beside the project, adds a stylesheet
link for it after `material.css` in `index.html`, and adds a Content item to the
project file so publish copies it. If a built page already has `index.html.br`
or `material-preset.css.br`, the command updates that Brotli sidecar too, so a
compressed host serves the new link and tokens. Run the command again with
another preset to switch; the link and Content item stay single.

A project that copies the controls references `MaterialAOTWasm.Web`, which
carries the DOM layer, the theme, the icons, the sizes and the signals. Its
`.razor` files stay out of the build unless the project sets
`MaterialRazorLibrary`, so nothing is declared twice. Do not add
`MaterialAOTWasm` next to it: the two carry the same types, and the build stops.

Every control also ships as a `.razor` file you own: `MaterialAOTWasm.Web/Razor/` has 125
of them, and `material add <name> --razor` copies one and tops up `_Imports.razor`.
A copied control names no `MaterialWasm` type: a variant is a string, an icon is
markup the page passes in with `Icon="@((MarkupString)Icons.Svg("add"))"`, and
the event names run from `onclick` to `onwheel`, and a key or a change handler
receives the key or the field text.

A control that wraps a `<details>` row can read the new state from the toggle
event. The handler takes the plain event argument, and the state is in it:

```csharp
private void Toggled(EventArgs args)
{
    _open = ((ToggleEventArgs)args).Open;
    OpenChanged.InvokeAsync(_open.Value);
}
```

`Accordion` returns `OpenChanged` and `ExpansionCard` returns `ExpandedChanged`
this way. No control has to guess the state from the old value, and no control
fires the event a second time.

`MaterialAOTWasm.Web` also carries what a `.razor` control needs: the Razor
pass, the `MaterialAOTWasm.Razor.targets` file that runs it, `dom.js` and
`material.css`. So `material add button --razor` and a plain `dotnet publish`
make one `.wasm` module, with no `_framework` folder and no build step in the
project file.

The controls also ship as one package, `MaterialAOTWasm.Controls`. An app adds
that package alone: it brings the runtime, the stylesheet and the build steps,
and every control comes from the DLL, so the app holds no control `.razor` file. The package carries two builds of the
same controls:

- `lib/net10.0/MaterialRazorControls.dll` is built against the MaterialWasm
  types. It is the DLL the page links.
- `tools/net10.0/MaterialRazorControls.Real.dll` is built against the real
  Blazor types, with the stubs a page gets (`Dom`, `ToggleEventArgs`). The props
  file of the package puts that path in `MaterialRazorRefs`, so the app's own
  pass reads the page together with the control types.

A page that uses the app's own model or helper types lists stub `.cs` files in
`MaterialRazorPassExtra`. The pass compiles the stubs, and the app compiles its
own real types. The stubs are left out of the app compile, and the app needs no
local copy of the pass project:

```xml
<ItemGroup>
  <MaterialRazorPassExtra Include="PassStubs\Order.cs" />
  <MaterialRazorPassExtra Include="PassStubs\Customer.cs" />
</ItemGroup>
```

A stub gives the pass only the shape the page names, such as the properties of
`Order`. The app keeps the real `Order` type in its own file, where its build
finds it.

A plain app adds one package and uses a control: `MaterialAOTWasm.Controls`. It
leaves out `MaterialAOTWasm.Web`: the controls come from the DLL, not from
source files.

```xml
<ItemGroup>
  <PackageReference Include="MaterialAOTWasm.Controls" Version="0.4.0" />
</ItemGroup>
```

```razor
@using MaterialRazorControls.Components.Material
@using MaterialWasm

<Button Label="Save" Variant="ButtonVariant.Tonal" />
```

Then `dotnet publish` makes one `.wasm` module. The app adds no reference to a
DLL and runs no script. The props file of the package points the pass at its own
copy of the control types.

`dotnet new matcontrols -n MyApp` makes such an app, from the
`MaterialAOTWasm.Controls.Template` package. Its page uses a field, a label and
two buttons.

`spike/razor-dll/` is a test site for that path. `spike/razor-dll/build.sh` packs
the controls into a local feed, then publishes the app, which has one
`PackageReference` and no reference of its own. The test page names every
control, so a build proves that all of them link from a DLL, not only the ones
the page shows with a handler.

The test `DllPathTests.AControlPackageGivesTheDlls` packs the package into a
scratch feed and builds a scratch app from it with plain `dotnet build`. The
test `DllPathTests.APageNamesAControlFromADll` makes a small control DLL and an
app by hand, to check the references themselves.

`MaterialAotRazorSite/` is a site built only from those files. It takes all 125
controls from `MaterialAOTWasm.Web/Razor/`, not from copies: the project adds
those files to its build under `Components/Material`. The site shows only the
controls: it has no routed accounts demo, sign-in gate or report demo. It runs
on the component model this repository owns: the build reads `@page` and
`@layout` into the route and layout tables, `Program.cs` mounts `PageRenderer`
on a host with `Router`, and `SiteLayout` wraps the `Site` page. `bash
MaterialAotRazorSite/build.sh` publishes `out/` with one module of about
<!-- size-report:razor.wasm.human -->2.95 MB<!-- /size-report --> and no `_framework` folder, and the page shows each control with its
icon.

## Using the library

Reference the project (or pack it as a NuGet package) and compose components:

```csharp
using MaterialWasm;

MaterialTheme.Apply(ThemeMode.Light, Accent.Violet);

var page = Container.Create();
var card = new Card(CardVariant.Elevated)
    .Title("Ship faster")
    .Body("Material 3, compiled to wasm.")
    .Actions(new Button("Get started").Root);

page.Add(card.Root);
page.Add(new TextField("Work email", "email", leadingIcon: "mail").Root);
page.Add(new Switch("Auto-deploy", true).Root);

Dom.Mount("#app", page);
```

The package links `dom.js` into the module, so the consuming project needs no
extra JavaScript for the components. It only supplies its own `index.html` and
stylesheet.

### Signals and binding

`Signal<T>` holds one value. `Computed<T>` derives a value from signals.
`Binding` connects them to controls and nodes:

```csharp
var name = new Signal<string>("Ada");
var greeting = new Computed<string>(() => "Hello, " + name.Value + ".");

var field = new TextField("Your name");
Binding.Bind(name, field);                 // writes both ways
Binding.Text(greeting, label);             // one way
Binding.Style(radius, card.Root, "border-radius", value => value + "px");
Binding.Show(open, panel);                 // visible while true
```

`Bind` has overloads for `TextField`, `Switch`, `Checkbox`, `Slider`,
`SelectField` and `Rating`. The one-way helpers are `Text`, `Show`, `Class`,
`Attribute` and `Style`. Every helper returns `IDisposable`, so a binding can be
removed. A binding also ties itself to the node it writes to and stops when that
node is removed, so a removed node is never written to again. A computed value
runs again only when a signal it read changes.

### Theming

```csharp
MaterialTheme.Apply(ThemeMode.Dark, Accent.Green); // immediately applies tokens
MaterialTheme.ToggleMode();
MaterialTheme.SetAccent(Accent.Rose);
```

`MaterialTheme` also carries density and shape scales, page direction and
locale helpers for numbers and dates. `MaterialLocale.Text` returns built-in
control text in the locale in use, `Digits` writes locale digits, and a locale
change repaints `DataGrid` paging, filter, export, row details, cell editing and
group text, the `Table` row details labels, the date and time pickers, and the
scheduler month and editor controls. `ApplySeed`
sets the accent from a `#rgb`
or `#rrggbb` seed colour and returns false for other text, `ClearSeed` goes
back to the accent palette, and `SeedColor` and `HasSeed` report the current
seed. `CssTokens()` returns the current theme tokens as text a page can copy
into its stylesheet. The Theming pages on both demo sites show these controls
and copy the current token block, and
[MaterialAOTWasm/CONTROLS.md](MaterialAOTWasm/CONTROLS.md) lists the calls.

`ThemeProvider` scopes a scheme and an accent to one box on either path:
`new ThemeProvider(ThemeMode.Dark, Accent.Blue)` in C#, or
`<ThemeProvider Mode="ThemeMode.Dark" Accent="Accent.Blue">` in `.razor`.

Under the hood this sets `data-theme="light|dark"` and
`data-accent="violet|blue|green|orange|rose|teal|indigo|lime"` on `<html>`, with optional
`data-density` and `data-shape` settings and `dir="rtl"` for right-to-left
pages. The color roles are `--md-primary`, `--md-secondary-container`,
`--md-tertiary-container`, the `--md-surface` scale, their `--md-on-*` pairs,
and the outline, error, success and warning roles; `material.css` derives them
from `--md-accent` with `color-mix`. To extend the theme, override any `--md-*`
custom property:

```css
:root {
  --md-accent: #6750a4;
  --md-primary: var(--md-accent);
  --md-surface: #fef7ff;
  --md-shape-lg: 20px;
}
```

### Global control size

`MaterialSize` sets one size for every control that does not set its own:

```csharp
MaterialSize.SetGlobal(ControlSize.Small); // every control with no size of its own
MaterialSize.SetGlobal("large");            // the same, by name
MaterialSize.Reset();                       // back to normal
```

A control keeps its own size with `.Size(ControlSize)` in C# or `Size="small"` in
Razor:

```csharp
MaterialSize.SetGlobal(ControlSize.Small);
page.Add(new Button("Save").Root);                             // small, from the global size
page.Add(new TextField("Email").Size(ControlSize.Large).Root); // fixed large
```

```razor
<Button Label="Save" />                 @* uses the global size *@
<Button Label="Save" Size="small" />    @* keeps small *@
```

A change updates the controls that are already on the page. To keep the choice
across pages and reloads, save it in browser storage and restore it before the
page builds its controls:

```csharp
MaterialSize.SetGlobal(Dom.GetStorage("material-size"));
```

```csharp
Dom.SetStorage("material-size", MaterialSize.Name(MaterialSize.Global));
```

Read the current value with `MaterialSize.Global`. `MaterialSize.Changed` runs
with the new size after each change. A `.razor` page that changes the global
size after it renders must render again to update its controls.

## Project guides

- [ROADMAP.md](ROADMAP.md) — what has shipped and what is next.
- [MIGRATIONS.md](MIGRATIONS.md) — upgrade notes for 0.5.0, 0.4.19, 0.4.18,
  0.4.17 and the newer theme, data, chart and template features.
- [DEBUGGING.md](DEBUGGING.md) — source maps, VS Code launch notes and
  Release AOT debugging.
- [SIZE.md](SIZE.md) — the wasm and CSS size report and how to trim unused
  controls.
- [MaterialWasm.Testing/README.md](MaterialWasm.Testing/README.md) — a small
  in-memory test harness for user apps that tests controls without a browser.

The demo site also runs accessibility, visual regression and browser
compatibility checks before a deploy.

## Repository layout

```
MaterialWasm/               Component sources, shared by both packages
  Dom/                      DomNode and the icon set
  Components/               Actions, inputs, selection, layout, navigation,
                            feedback, data display
  Theme/                    MaterialTheme
  wwwroot/material.css      Material 3 tokens and component styles
MaterialAOTWasm.Web/        The .razor path: the controls as source, with the
                            runtime they call
  Razor/                    the 125 .razor controls `material add` copies
  buildTransitive/          the Razor pass, dom.js and material.css
MaterialAOTWasm/            Ahead-of-time package (net10.0 and net11.0)
  Aot/                      Aot.SetStart, Aot.Log, Aot.Error
  Dom/                      the NativeAOT-LLVM back end and dom.js
  buildTransitive/          the props and targets the package supplies
MaterialAOTSite/            The C# page, built ahead of time
  Program.cs                Main, and the start method the page calls
  Site/                     shell, hero, gallery, form, data, theming
  build.sh                  finds emscripten, then publish to out/
  index.html                page shell that calls Module.onMaterialStart
MaterialAotRazorSite/       The .razor control site, built from the library
  SiteInfo.cs               the numbers the page shows
  Sections/                 eight sections that use every control
  Site.razor                the page that puts the sections together
  build.sh                  finds emscripten, then publish to out/
```

## How the page host works

- `index.html` loads the module and calls `Module.onMaterialStart(start)`.
- `start()` builds the page in C# and calls `Dom.Mount("#app", site)`. A
  `.razor` page calls `new PageRenderer(new Site()).Mount("#app")` instead.
- DOM calls are P/Invokes into `dom.js`, which the targets file links into the
  module.
- C# event handlers arrive as JavaScript callbacks; `DomNode` keeps the
  subscriptions alive.

All DOM writes go through a small set of primitives (`create`, `setAttr`,
`append`, `on`, `onValue`, `onSubmit`, …), which keeps the wasm-to-JS boundary
narrow.

## Verification

-   `dotnet publish -c Release` passes with the .NET 11 SDK and the
  NativeAOT-LLVM 11.0.1-llvm.6 SDK. The `.razor` control site is one module of
  <!-- size-report:razor.wasm.raw -->3,093,204<!-- /size-report --> bytes
  (about <!-- size-report:razor.wasm.human -->2.95 MB<!-- /size-report -->), the C# page is one module of
  <!-- size-report:aot.wasm.raw -->4,061,467<!-- /size-report --> bytes (about
  <!-- size-report:aot.wasm.mb1 -->3.9 MB<!-- /size-report -->), and neither has a `_framework` folder.
  The stylesheet is <!-- size-report:razor.css.raw -->191,614<!-- /size-report --> bytes (about
  <!-- size-report:razor.css.kb0 -->187 KB<!-- /size-report -->). Their brotli files are
  <!-- size-report:razor.wasm.brotli -->718,378<!-- /size-report --> bytes for the `.razor` module,
  <!-- size-report:aot.wasm.brotli -->1,060,421<!-- /size-report --> bytes for the C# module and
  <!-- size-report:razor.css.brotli -->25,779<!-- /size-report --> bytes for the stylesheet.
- To measure the numbers again, run `bash MaterialAotRazorSite/build.sh` and
  `bash MaterialAOTSite/build.sh`, then `wc -c` on
  `MaterialAotRazorSite/out/materialaotrazorsite.wasm`,
  `MaterialAOTSite/out/MaterialAOTSite.wasm` and
  `MaterialAotRazorSite/out/material.css`, and on their `.br` files
  (`MaterialAotRazorSite/out/materialaotrazorsite.wasm.br`,
  `MaterialAOTSite/out/MaterialAOTSite.wasm.br` and
  `MaterialAotRazorSite/out/material.css.br`). The publish copies the stylesheet
  from `MaterialWasm/wwwroot/material.css`.
- A headless Chromium test loaded the `.razor` control site over a static
  server: all eight sections and 124 icons are in the rendered DOM, and typing in
  the email field reached the page and painted back.
- A headless Chromium test loaded the C# page the same way: the page mounts,
  every section and icon renders, and the host serves the module with
  `Content-Type: application/wasm`.
- Visual styling was not reviewed in a real browser window. Open
  <https://pearlve.github.io/materialwasm/> and check the layout at desktop and
  mobile widths.

## License

MaterialWasm is released under the [MIT License](LICENSE). You may use it,
change it and sell it, including for commercial work, provided the copyright
notice stays.

The build uses NativeAOT-LLVM and no NetWasm code, so it carries no NetWasm
license terms.

Third-party notice: the inline SVG paths in
`MaterialWasm/Dom/MaterialIcons.cs` are generated from Google's Material Design
Icons (`@material-design-icons/svg`), which are licensed under the Apache
License 2.0. That license continues to apply to those icon paths.


