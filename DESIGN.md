# The components as source

The components are also a tool's cargo. `material add button` copies the
component's C# file into your project, records it in `material.json`, and leaves
it there for you to read and change. The behavior stays in the package.

The runtime sits in the
package, the styled part ships as source you own, and one small tool copies it in
and keeps a record.

## What you get

- **The package is the runtime.** `MaterialAOTWasm.Web` keeps the DOM layer, the
  theme, the icons, the sizes and the signals, together with the `.razor`
  controls, which stay out of the build unless the project sets
  `MaterialRazorLibrary`. A copied control and the package never make the same
  type twice.
- **The source is yours.** `material add` writes the control files under
  `Components/Material/`. Rename them, split them, change the markup classes.
- **The record is small.** `material.json` holds the tool version, the folder
  and one hash for each file. `material update` uses the hash to tell a file
  you changed from a file you left alone.
- **No network, no copy of this repository.** The sources travel inside the
  tool as embedded files.

## Commands

```text
material list            the files the tool carries, with their controls
material add <name...>   copy controls into the project
    --to <folder>        where they go (default Components/Material)
    --razor              copy the .razor file, not the C# file
material update          replace the files you did not change
material apply <preset>  copy a token preset and link it after material.css
    --list               show the token presets
    --dry-run            print what would change, write nothing
```

`material add button --razor` copies `Button.razor`, and writes the `@using`
lines that a `.razor` control needs into `_Imports.razor` beside it. The tool
adds only the lines that are missing, so a later add leaves the file alone. A
C# file and a `.razor` file can carry the same name; without `--razor` the C#
file is the one that is copied.

A name matches a control or a file, with or without dashes: `button`,
`Button`, `data-grid` and `DataGrid` all work. One file holds a family of
controls, so a name that matches any control in a file copies the whole file.

A control that uses another one carries it along, so `material add button`
also copies the menu that `SplitButton` opens.

## What is done

- The tool: `MaterialAOTWasm.Cli`, commands `list`, `add` and `update`, with a
  run in a scratch project.
- **The split.** `MaterialAOTWasm.Web` holds the DOM layer, the theme, the
  icons, the sizes and the signals, with the `.razor` controls.
  `MaterialAOTWasm` keeps the controls in C# for the people who want them in the
  package, and holds no `.razor` file. A project was built against the runtime
  with the copied controls, and it compiled with no type twice.
- The helpers a copied file needs are public: `Dom`, `DomNode.Handle`, `Icons`,
  `Numbers`, `Paging`, `ControlSizeCss` and the `Subscription` constructor.
- A test of the tool: a scratch project in a temp folder, `add button`, an edit,
  then `update`, which kept the edit. A second test: `add button --razor` copies
  `Button.razor` and tops up `_Imports.razor` once.
- **An unknown name is not lost.** A name a control does not know goes to its
  `Attributes` property, which `[Parameter(CaptureUnmatchedValues = true)]`
  marks, and the markup writes it on the root element. Two such names both land
  there. A control without that property stops the build with the component and
  the name, so a wrong name cannot vanish.
- **All the controls as `.razor`.** `MaterialAOTWasm.Web/Razor/` holds 125 control files,
  one per control that draws markup, each on the `md-*` classes the stylesheet has. The
  tool offers all of them, and the whole set compiles in one project with the
  Razor pass and the stub. The library carries the files: a project that sets
  `MaterialRazorLibrary` compiles them all, and `MaterialAotRazorSite/` names
  the library files in its own build, so the site holds no copy. A control names no `MaterialWasm` type: a variant is a
  string, an icon is `MarkupString` markup the page passes in, and the event
  names run from `onclick` to `onwheel`, with the key and the field text handed
  to the handler. Helpers that draw nothing — `ControlSizeCss`, `Motion`,
  `ErrorProvider`, `ValidationProvider`, `FormModel<T>`, `ToastQueue` — stay in
  the runtime.
- **The 0.5.0 features match on both paths.** `TreeTable` and `VirtualTable`
  exist in C# and as `.razor` controls, with a demo on each site. `MaterialTheme`
  on both paths has the seed colour (`ApplySeed`, `ClearSeed`, `SeedColor`,
  `HasSeed`) and the `CssTokens()` block. `DataGrid` saved views and resizable
  columns also match on both paths.
- **`material apply <preset>`.** The tool carries token presets (`default`,
  `forest`, `ocean` and `sunset`) from `MaterialWasm/wwwroot/presets/`. The
  command writes `material-preset.css`, links it after `material.css` in
  `index.html`, refreshes any existing `.br` sidecar for those files, and adds a
  Content item to the project. The page restyles through the CSS variables with
  no C# rebuild.

## The publish shape

The product is the IL compiler path, not Blazor. A Blazor app carries the .NET
runtime in the browser, so it always ships a `_framework` folder of modules. The
IL compiler makes one module, and no folder. A scratch project proved it:
`MaterialAOTWasm.Web` plus `material add button textfield card`, then a publish
that made one `aotbasedemo.wasm` of 806,879 bytes with no `_framework`. The start
hook moved into the runtime, because an app needs it to start.

A package carries the whole build, so a project that uses the package names no
step of its own:

- `buildTransitive/MaterialAOTWasm.Razor.targets` and `buildTransitive/razor-pass/`
  give the Razor pass, which runs before the compile.
- `buildTransitive/dom.js` and `buildTransitive/material.css` sit beside the
  targets, so the link step and the app find them in the package.
- `MaterialAOTWasm.Web` holds the `[EventHandler]` attributes, and the runtime.
  Its assembly is named `Microsoft.AspNetCore.Components.Web`, because the Razor
  compiler finds `@onclick`, `@oninput` and `@onchange` only there.
  `MaterialAOTWasm` needs none of it.

A scratch project with only package references proved it: `MaterialAOTWasm.Web`
from a local feed, `material add button --razor`, and one `dotnet publish` made
one `pkgrazor.wasm` of 822,946 bytes with no `_framework` folder.

## What is next

1. **Razor files on the IL path.** The research and the plan are in
   [RAZOR-PLAN.md](RAZOR-PLAN.md): the three designs, and the
   spikes that decide between them. The first spike is a `.razor` file that
   compiles in a browser-wasm app against our own component types.
2. **Pack `Base` and the tool** in the publish workflow, after the three
   packages that are there now.
3. **Say in the tool what a control needs.** Today the file list is a table in
   `Catalog.cs`. Reading it from the sources keeps it right when a control
   starts to use another one.
