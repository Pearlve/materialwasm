# MaterialWasm

A **Material Design 3 component library written in C#** for
[NetWasm](https://github.com/zion-sati/netwasm), plus a complete responsive
demo website built with it.

NetWasm compiles the CIL that Roslyn emits straight to WebAssembly, with its own
core library and garbage collector, so no .NET runtime goes to the browser. It
also exposes a page host: C# can call a few JavaScript DOM functions, and
JavaScript can call the C# module's exports.
MaterialWasm sits on that boundary. Components are ordinary C# objects that
build DOM nodes once and attach event handlers; the Material look comes from a
single CSS token sheet with light/dark schemes and five accent palettes.

No virtual DOM, no JavaScript framework, no runtime CSS-in-JS.

**Live demo:** <https://pearlve.github.io/materialwasm/>  
**Source:** <https://github.com/Pearlve/materialwasm>  
**Version:** 0.2.2  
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
- `SelectField` — native select styled as a Material field. The label sits
  inside the field until the user picks a value, then floats to the top edge.
- `Autocomplete` — text field that filters a list of suggestions while the user
  types, with arrow-key, Enter and Escape handling.
- `DatePicker` — docked month calendar with previous/next month, today marker
  and a selected day.
- `TimePicker` — clock dial with an hour step, a minute step and an AM/PM
  toggle.
- `SearchBar` — rounded search field with a clear action and Enter handling.
- `OtpField` — a row of single-digit boxes for a one-time code. Typing moves
  to the next box, Backspace steps back, a paste spreads over the boxes, and a
  full code calls `onComplete`.
- `FileField` — dashed drop-zone style picker that lists selected file names.
- `MaterialForm` — form wrapper with submit routed to C#, plus `Validate()`,
  `NoValidate()` and `Reset()`.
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

### Foundation
- `DomNode` — fluent wrapper around a DOM element: attributes, classes, styles,
  children, text/HTML, value/checked state, focus, scrolling and events.
- `Dom` — factories (`Create`, `Div`, `Span`, `Paragraph`, `Link`, `Icon`) and
  page helpers (mount, theme, scroll, title).
- `Icons` — 122 inline Material Symbols (outlined) rendered as SVG.
- `ControlSize` — `Small`, `Normal` or `Large`. `Size(ControlSize)` on every
  control scales its height, padding, icon and text together.
- `Motion` — `FadeUp` and `FadeIn` entrance animations for any node. Cards rise
  on hover, dialogs and sheets fade in, and the clock hand and tab panels move
  between states. All motion stops under `prefers-reduced-motion`.
- `MaterialTheme` — light/dark plus Violet, Blue, Green, Orange and Rose accents.
- `material.css` — Material 3 tokens, typography, elevation, state layers,
  ripples, responsive layout and every component style.

## Install from NuGet

```bash
dotnet add package MaterialWasm
```

0.2.2 is a stable release, so no `--prerelease` flag is needed. To pin the
version, run `dotnet add package MaterialWasm --version 0.2.2`.

The package carries three things:

- the C# library,
- `material.dom.mjs`, which NetWasm bundles into every app that references the
  package,
- `material.css`, the Material 3 token and component stylesheet.

Add the stylesheet to your app with the `MaterialWasmCss` property that the
package defines:

```xml
<ItemGroup>
  <Content Include="$(MaterialWasmCss)" Link="material.css"
           CopyToPublishDirectory="PreserveNewest" />
</ItemGroup>
```

Then link it in `index.html`:

```html
<link rel="stylesheet" href="material.css" />
```

### The ahead-of-time package

`MaterialAOTWasm` holds the same components, built with NativeAOT-LLVM instead
of NetWasm. It uses no NetWasm code.

```bash
dotnet add package MaterialAOTWasm
```

It carries the C# library, `dom.js`, `material.css`, `Aot.SetStart` and the
build settings this app type needs. A targets file in the package links
`dom.js` into the module and lets a P/Invoke to `__Internal` resolve inside
it.

Every control, with the call that makes it and an example, is in
[MaterialAOTWasm/CONTROLS.md](MaterialAOTWasm/CONTROLS.md).

To make a new app with every file it needs, use the template:

```bash
dotnet new install MaterialAOTWasm.Templates
dotnet new mataot -n MyApp
cd MyApp
bash publish.sh        # finds emscripten, then publish to out/
python serve.py        # http://127.0.0.1:8123/
```

The publish needs one script because emcc reads four values from its config
file that the .NET SDK does not set. The package README shows the values.

## Quick start

Requirements: **.NET SDK 11** (or 10.0.303+), Node.js 24+ (used by the NetWasm
toolchain).

The code builds with **C# 14** and targets `net10.0`. The version is pinned in
`Directory.Build.props` at the repository root, so every project uses the same
one. Do not set `LangVersion` to `latest`: that value follows the installed SDK
and can put C# 15 on an older runtime, which is unsupported.

```bash
dotnet restore
dotnet run --project MaterialSite
```

`dotnet run` publishes the page and serves it at `http://localhost:5080/`.

Production build:

```bash
dotnet publish MaterialSite/MaterialSite.csproj -c Release -o publish
```

Serve `publish/` from any static web server. The deployment is fully static:
`index.html`, `material.css`, `app.mjs`, and `browser/` with the wasm module and
generated JavaScript glue.

### Deploying the demo

`dotnet publish` produces a self-contained static folder, so any static host
works. This repository is published to GitHub Pages from the `gh-pages` branch,
which contains exactly the contents of `publish/` (plus an empty `.nojekyll` so
Pages does not run Jekyll over the site):

```bash
dotnet publish MaterialSite/MaterialSite.csproj -c Release -o publish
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

The **Publish** workflow packs `MaterialWasm`, `MaterialAOTWasm` and
`MaterialAOTWasm.Templates` and pushes each one to nuget.org. The key lives in
a repository secret, so no one needs it in a shell:

To make a release, change `<Version>` in `Directory.Build.props` and add the
section with that heading in `CHANGELOG.md`. The three packages read the version
and the notes from those two places, so they cannot disagree.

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
the package. This follows the model of [Blaizio](https://blaiz.io/), and the
plan and the open steps are in [DESIGN.md](DESIGN.md).

```bash
dotnet run --project MaterialAOTWasm.Cli -- list
dotnet run --project MaterialAOTWasm.Cli -- add button data-grid
dotnet run --project MaterialAOTWasm.Cli -- update
```

A project that copies the controls references `MaterialAOTWasm.Base`, which holds
the DOM layer, the theme, the icons, the sizes and the signals, with no control.
Nothing is declared twice. Keep the current `MaterialAOTWasm` for the batteries
included, and do not reference it next to `Base`.

Every control also ships as a `.razor` file you own: `MaterialWasm/Razor/` has 93
of them, and `material add <name> --razor` copies one and tops up `_Imports.razor`.
A copied control names no `MaterialWasm` type: a variant is a string, an icon is
markup the page passes in with `Icon="@((MarkupString)Icons.Svg("add"))"`, and
the event names run from `onclick` to `onwheel`, and a key or a change handler
receives the key or the field text.

The package also carries what a `.razor` control needs: the Razor pass, the
`MaterialAOTWasm.Razor.targets` file that runs it, `dom.js`, `material.css`, and
the dependency on `MaterialAOTWasm.Web`. So `material add button --razor` and a
plain `dotnet publish` make one `.wasm` module, with no `_framework` folder and
no build step in the project file.

`MaterialAotRazorSite/` is a site built only from those files. The tool copied
all 93 controls into `Components/Material/`, and seven section files use every
one of them. `dotnet publish -c Release -o out` makes one module of about 2.6 MB
with no `_framework` folder, and the page shows each control with its icon.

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

The library declares its own JavaScript module:

```xml
<NetWasmJavaScriptModule Include="wwwroot/material.dom.mjs" Module="material.dom" />
```

NetWasm bundles a library's module into every application that references it, so
the consuming project needs no extra JavaScript for the components. It only
supplies its own `index.html`, stylesheet and `app.mjs`, which calls the generated
`open()`/`start()` exports.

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

Under the hood this sets `data-theme="light|dark"` and
`data-accent="violet|blue|green|orange|rose"` on `<html>`. To extend the theme,
override any `--md-*` custom property:

```css
:root {
  --md-accent: #6750a4;
  --md-primary: var(--md-accent);
  --md-surface: #fef7ff;
  --md-shape-lg: 20px;
}
```

## Repository layout

```
MaterialWasm/               Component library (net10.0-netwasm)
  Dom/                      DomNode, JS imports and the icon set
  Components/               Actions, inputs, selection, layout, navigation,
                            feedback, data display
  Theme/                    MaterialTheme
  wwwroot/material.dom.mjs  DOM host called from C#
  wwwroot/material.css      Material 3 tokens and component styles
MaterialAOTWasm/            Ahead-of-time package (net10.0)
  Aot/                      Aot.SetStart, Aot.Log, Aot.Error
  Dom/                      the NativeAOT-LLVM back end and dom.js
  buildTransitive/          the props and targets the package supplies
MaterialAOTSite/            The same page, built ahead of time
  Program.cs                Main, and the start method the page calls
  build.sh                  finds emscripten, then publish to out/
  index.html                page shell that calls Module.onMaterialStart
MaterialAotRazorSite/       A site built from the copied .razor controls
  Components/Material/      the 93 controls `material add --razor` copied
  Sections/                 seven sections that use every control
  Site.razor                the page that puts the sections together
MaterialSite/               Demo website (JsModule page host)
  Program.cs                start/stop exports and page composition
  Site/                     shell, hero, gallery, form, data, theming
  index.html, app.mjs       static page shell
SctsReg/                    SCTS member portal migrated from Angular
                            (see SctsReg/README.md)
global.json                 pins NetWasm.Sdk 0.16.1
```

## How the page host works

- `app.mjs` imports `browser/MaterialSite.mjs` — generated by NetWasm — opens
  the module and calls `start()`.
- `start()` builds the page in C# and calls `Dom.Mount("#app", site)`.
- DOM calls compile to `[JSImport]` bindings against `material.dom.mjs`.
- C# event handlers arrive as JavaScript callbacks through `JSSubscription`;
  `DomNode` keeps the subscriptions alive.

All DOM writes go through a small set of primitives (`create`, `setAttr`,
`append`, `on`, `onValue`, `onSubmit`, …), which keeps the wasm-to-JS boundary
narrow.

## Verification

- `dotnet build` and `dotnet publish -c Release` pass with NetWasm 0.16.1 and
  the .NET 11.0.101 SDK. In 0.2.2 the NetWasm page module is 861,935 bytes
  (about 842 KB), the ahead-of-time module is 2,008,574 bytes (about 1.9 MB),
  and the stylesheet is 112,868 bytes.
- A headless Edge smoke test loaded the published site over a static server and
  confirmed that the C# page mounts: all five sections, the app bar, drawer,
  tables, dialogs, fields and gallery are present in the rendered DOM, with no
  empty icons or managed errors.
- The published demo was loaded from GitHub Pages in a headless browser: the
  C# page mounts, every section and icon renders, and the host serves the module
  with `Content-Type: application/wasm`.
- Visual styling was not reviewed in a real browser window. Open
  <https://pearlve.github.io/materialwasm/> and check the layout at desktop and
  mobile widths.

## License and NetWasm

MaterialWasm is released under the [MIT License](LICENSE). You may use it,
change it, and sell it, for commercial work.

The NetWasm build needs the NetWasm compiler, `NetWasm.Sdk`. NetWasm is not open
source: it uses the **NetWasm Community License 1.0**, a source-available
license. Under that license, an organization with fewer than 250 employees and
revenue under USD 10 million may use NetWasm internally for commercial work,
including production builds, and may sell what it builds. A larger organization
needs the paid sponsorship tier that covers its developers. Shipping NetWasm
itself in a product, or letting other people run the compiler through your
service, needs a written agreement with the NetWasm licensor
(<https://github.com/zion-sati/netwasm>). Output of the compiler, such as the
wasm module and its glue, stays yours.

The ahead-of-time build in `MaterialAOTSite` uses NativeAOT-LLVM and no
NetWasm code. It carries no NetWasm license terms.

## License

Released under the [MIT License](LICENSE). You may use, modify and redistribute
the library and demo freely, including commercially, provided the copyright
notice is retained.

Third-party notice: the inline SVG paths in
`MaterialWasm/Dom/MaterialIcons.cs` are generated from Google's Material Design
Icons (`@material-design-icons/svg`), which are licensed under the Apache
License 2.0. That license continues to apply to those icon paths.
