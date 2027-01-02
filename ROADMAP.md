# MaterialWasm roadmap

This page lists what has shipped and what is next. Dates are not promises.
Items move to **Shipped** only after they pass the build and the browser checks
in this repository.

## Shipped

### 0.7.16
- Release builds move to NativeAOT-LLVM 11.0.1-llvm.6, recover the wasm size growth and pass the feature flags to wasm-opt; `WasmEnableThreads=true` adds `--enable-threads`.
- Both demo sites build with threads enabled and run a worker thread at start, with cross-origin isolation headers from `serve.js` or `coi-serviceworker.js` on GitHub Pages. Awaited work, `Task.Delay` handlers and HTTP body reads continue on the page thread through a main-thread `SynchronizationContext` and page calls sent back from pool threads.
- `FileField` adds Clear, Reupload and audio controls, and `Form` and `MatForm` reset DOM fields.

### 0.7.15
- `check-multi-select.mjs`, `check-popups.mjs` and `PopupAriaTests` cover multi-select, popup ARIA state and Fieldset behavior on both paths. The C# path removes stale `aria-activedescendant`, and disabled multi-select triggers use `aria-disabled` and stay focusable.
- Fixed dialog headers and footers paint above scrolled body content. Popup triggers keep their expanded state after outside clicks, Escape and item picks.

### 0.7.14
- `Autocomplete` caps `SetValues` and Razor `SelectedValues` at `Max`, and the new C# and Razor `Fieldset` control groups fields under a native `legend`.
- `SelectField` and `Autocomplete` add multi-select with chips, ordered picks, keyboard and ARIA support, a pick limit for `Autocomplete`, and localized labels on both the C# and Razor paths.
- Both dialog paths keep modal surfaces clear and fixed headers full width; `check-dialog.mjs` adds fixed pixel checks on both sites.
- Publish writes `.br` files with fixed Brotli settings, checks the packaged Brotli script in both AOT packages and reuses one demo-site build; the size docs and budget checks keep raw bytes exact and allow a 0.5% difference in compressed bytes between build machines.
- Headless browser checks disable extensions in the test browser, so idle pages do not reload during checks.

### 0.7.13
- The C# `DialogHost` service matches the `.razor` service with text or node body, action lists, sync and async handlers, close options and host defaults.
- The Razor `Dialog` adds `CloseOnAction`; `DialogHost.Show` returns the picked action and supports async handlers; `SnackbarHost.Show` adds action handlers and a duration.
- The size docs and page budget checks allow a small compressed-size difference between build machines.

### 0.7.12
- `DialogHost.Show` takes per-call `fixedHeader` and `fixedFooter` overrides, falling back to the host settings when null.
- `check-dialog.mjs` checks the host fallback and the per-call override for service dialogs.

### 0.7.11
- Both `Dialog` paths add fixed header and footer options; the Razor dialog adds `Header` and `Footer` templates and `DialogHost` pass-through.
- The white dialog stays readable in the dark scheme.
- `check-dialog.mjs` covers dark-scheme contrast, fixed scrolling, templates and service dialogs.

### 0.7.10
- The Razor `Dialog` adds `CloseOnEscape` and `CloseOnOutsideClick`; set either to false to keep the dialog open until a `DialogAction` closes it.
- A focused `check-dialog.mjs` browser check covers the default dialog and both false options on the built `.razor` site.
- The browser check scripts use one shared helper for browser exit and temp profile cleanup.

### 0.7.9
- `DataGrid` adds collapsible row grouping and summary rows; `Chart` adds named series and value tips on hover and focus.
- `MaterialLocale` translates built-in control text, and a locale change repaints the data controls, pickers and scheduler.
- `material apply <preset>` switches CSS token presets and refreshes existing Brotli sidecars without a C# rebuild.
- Per-control wasm size checks in CI, with a checked-in baseline for both demo sites, and a preset browser check.

### 0.5.0
- Theme playground on the demo site: scheme, accent, density and shape
  controls, with a copyable CSS token block.
- Seed colour generator and density, shape and RTL direction support in
  `MaterialTheme` and the stylesheet.
- Locale-aware date and number formatting for seven locales in `MaterialLocale`.
- Data grid saved views and column resizing, tree table and virtual table.
- Scatter and donut chart variants and live-update helpers.
- `mataotstarter` and `mataotpwa` templates; the template browser check covers
  all five templates.
- `MaterialWasm.Testing` in-memory test harness, wasm and CSS size report,
  debugging guide, migration notes and this roadmap.
- Accessibility, visual regression and browser compatibility checks in the
  workflows.
- Every C# field error links to a polite live message, and the Razor `Field`
  matches it.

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

## Next

- More data controls: server-side paging and bulk row selection.
- More chart types and data labels.
- More locale packs and translated text for the remaining controls.
- A published NuGet package for the test harness.
- More starter templates for common app shapes.

## Later

- A visual theme editor that exports a full `material.css` override block.
- Automated migration checks for older template projects.
- A gallery of community apps built with MaterialWasm.

## How to help

Open an issue or discussion on
[GitHub](https://github.com/Pearlve/materialwasm) with the use case, the
control or template you need, and the browser you use. The release notes and
migration steps live in [CHANGELOG.md](CHANGELOG.md) and
[MIGRATIONS.md](MIGRATIONS.md).
