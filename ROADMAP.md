# MaterialWasm roadmap

This page lists what has shipped and what is next. Dates are not promises.
Items move to **Shipped** only after they pass the build and the browser checks
in this repository.

## Shipped

### 0.4.19
- The Publish workflow checks all three templates in a browser from the packed
  NuGet packages before it pushes to NuGet.
- `mataot`, `mataotrazor` and `matcontrols` remain the supported project
  templates.

### 0.4.18
- Light and dark `surface-container` tokens follow the chosen accent.
- `ThemeProvider` keeps its accent in both light and dark schemes.
- The theming section reads the current scheme and accent from `MaterialTheme`.
- The theming section and `ThemeProvider` examples have browser checks.

### 0.4.17
- Debug builds use the .NET 11 Mono runtime for C# and `.razor` debugging.
- Release builds keep the single-file NativeAOT-LLVM `.wasm` output.
- `dotnet run` in Debug starts WasmAppHost and serves both demo sites and the
  templates.
- The templates include `.vscode` launch and task files and launch settings.

## Now: next release

These items are implemented in the current work on `open-runtime`:

### Theme and language
- Theme playground on the demo site: scheme, accent, density and shape
  controls, with a copyable CSS token block.
- Seed colour generator that derives a Material palette from one brand colour.
- Density and shape scales in `MaterialTheme` and the stylesheet.
- RTL direction support and locale-aware date and number formatting.
- Browser checks for density, shape, seed colour, direction and formatting.

### Data and charts
- Data grid saved views, column resizing and virtualized rows.
- Tree table for nested data.
- New chart variants and live-update helpers.
- Examples for the new data and chart features on both demo sites.

### Templates
- `mataotstarter`: a starter with client-side routing, an API page and sign-in
  wiring.
- `mataotpwa`: a Progressive Web App template with a web manifest, a service
  worker and an install action.
- The template browser check covers all five templates before any package is
  pushed to NuGet.

### Developer tools and docs
- A small in-memory test harness for user apps that tests controls without a
  browser.
- A wasm and CSS size report with guidance for trimming unused controls.
- Source-map notes and a VS Code debugging guide.
- Migration notes for every release and this public roadmap.

### Quality and releases
- Automated accessibility checks for keyboard order, focus traps, labels and
  ARIA states.
- Visual regression checks across light, dark and all five accents.
- A browser compatibility check for current Chrome, Edge, Firefox and Safari.
- The Deploy workflow runs the new browser checks before it publishes the demo
  site.

## Next

- More data controls: column pinning, row grouping and export.
- More chart types and data labels.
- More locale packs and translated control text.
- A published NuGet package for the test harness.
- More starter templates for common app shapes.

## Later

- A visual theme editor that exports a full `material.css` override block.
- Per-control wasm size checks in CI.
- Automated migration checks for older template projects.
- A gallery of community apps built with MaterialWasm.

## How to help

Open an issue or discussion on
[GitHub](https://github.com/Pearlve/materialwasm) with the use case, the
control or template you need, and the browser you use. The release notes and
migration steps live in [CHANGELOG.md](CHANGELOG.md) and
[MIGRATIONS.md](MIGRATIONS.md).
