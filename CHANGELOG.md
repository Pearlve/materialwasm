# Changelog

Every package takes its release notes from the section below whose heading is
the version in `Directory.Build.props`. To make a release, change the version
there and add its section here.

Earlier versions are on nuget.org:
https://www.nuget.org/packages/MaterialWasm

## 0.7.16

- Release builds move to the `GerardSmit.NativeAOT.LLVM` 11.0.1-llvm.6 SDK and target `net11.0`. The SDK restores the compiler, runtime and Emscripten 6.0.2 packages from nuget.org; the templates, sample apps, file-based app and workflows use it, and no pinned Emscripten restore or `dotnet-experimental` feed is needed.
- Release builds recover the wasm size growth of the new toolchain. Post-link `wasm-opt` now gets the feature flags that the module uses, `WasmEnableSIMD` is false by default and `UseSystemResourceKeys` is true by default. The threaded `.razor` demo module is 3,093,204 bytes (718,254 brotli) and the C# one is 4,061,467 bytes (1,059,299 brotli); set `WasmEnableSIMD=true` or `UseSystemResourceKeys=false` to restore the old settings.
- `WasmEnableThreads=true` adds `--enable-threads` to the post-link `wasm-opt` flags, so threaded Release builds pass wasm-opt, and links `-sEXIT_RUNTIME=0` so the runtime stays alive after `Main` returns and page callbacks keep working. A threaded page needs cross-origin isolation headers (`Cross-Origin-Opener-Policy: same-origin` and `Cross-Origin-Embedder-Policy: require-corp`) for `SharedArrayBuffer`; the default Release build stays single-threaded.
- Both demo sites build Release with `WasmEnableThreads=true` and run a small worker thread at start. They include `coi-serviceworker.js`, which adds the cross-origin isolation headers on hosts such as GitHub Pages that cannot set response headers; `serve.js` sends the headers itself when a page has that file.
- A threaded page keeps awaited work on the page thread. `Aot.SetStart` installs a main-thread `SynchronizationContext`, and `dom_post` proxies its callbacks to the main thread, so an `await` continuation or a `Task.Delay` handler updates the page instead of running on a worker thread. The HTTP body stream also sends its page calls back to the main thread, so a response read that resumes on a pool thread still reaches the page.
- `check-report.mjs` waits for the report pages or the error text, so the loading placeholder no longer ends its wait early.
- The libraries, tools, templates, sample apps and tests target `net11.0` only. The `net10.0` package assets and compatibility branches are gone; update an app that targets `net10.0` to `net11.0`.
- `FileField` adds Clear, Reupload and audio play, pause and stop controls on both paths. `Form` and `MatForm` reset DOM fields so a `FileField` clears its file, stops audio and releases its object URL.

## 0.7.15

- `check-multi-select.mjs` checks multi-select `SelectField`, multi-select `Autocomplete` and `Fieldset` on both demo sites. Both sites now show disabled and required multi-select examples, and the C# controls remove a stale `aria-activedescendant` when a closed list clears its active option.
- Popup controls keep their ARIA state in step. C# `SpeedDial` clears its open state on an outside click or Escape. C# `Menu`, `Popover` and `SplitButton` triggers publish `aria-haspopup` and `aria-expanded`; Razor menus, popovers and split buttons set the matching trigger and item roles. `check-popups.mjs` checks these states on both sites, `PopupAriaTests` covers the C# controls, and `check-dialog.mjs` retries a failed page navigation before it reports a page as not ready.
- Fixed dialog headers and footers paint above scrolled body content, including positioned field labels and multi-select chips; `check-dialog.mjs` checks the paint order on both sites.
- Disabled multi-select `SelectField` triggers keep focus and use `aria-disabled` on both paths instead of a native disabled attribute. Disabled options and chip remove buttons stay disabled, and single `SelectField` keeps its native disabled state.

## 0.7.14

- `Autocomplete` respects `Max` when C# `SetValues` or Razor `SelectedValues` holds more picks than the limit: it keeps the first picks. The new C# and Razor `Fieldset` control groups fields under a native `legend`, with `Size` and extra classes.
- `SelectField` and `Autocomplete` support multi-select on both paths. C# `SelectField` adds `Multi`, `Values`, `SetValues` and `OnSelectionChanged`; C# `Autocomplete` adds `SetValues`, `OnSelectionChanged`, a max limit and comma-list `Value` compatibility. Razor `SelectField` completes `Multiple`/`SelectedValues`/`SelectedValuesChanged`; Razor `Autocomplete` adds `SelectedValues`/`SelectedValuesChanged`. Both show removable chips in pick order, ignore unknown or duplicate values, keep callbacks to user changes, and add combobox/listbox/listbox-option ARIA, keyboard handling, live selection status and localized labels. Tests, both demo sites, localization and docs cover the feature.
- Both dialog paths keep modal surfaces clear and fixed headers full width; `check-dialog.mjs` adds fixed pixel checks on both sites.
- Publish writes `.br` files with fixed Brotli settings, checks the packaged Brotli script in both AOT packages and reuses one demo-site build; the size docs and page budget checks keep raw bytes exact and allow a 0.5% difference in compressed bytes between build machines.
- Headless browser checks disable extensions in the test browser, so idle pages do not reload during checks.

## 0.7.13

- The C# path adds the `DialogHost` service with the same API as `.razor`: `DialogHost.Show` takes a title and text or `DomNode` body, one action label or a list of `DialogHost.Action` items with sync or async handlers and a primary flag. Each handler runs before the dialog closes. `Show` returns the picked action label, or null when Escape, an outside click, `Hide()` or a new dialog closes it. `Size`, `FixedHeader`, `FixedFooter`, `CloseOnEscape` and `CloseOnOutsideClick` set host defaults and per-call overrides; `Dialog` adds `CloseOnAction`, `CloseOnEscape` and `CloseOnOutsideClick` on the C# path.
- The Razor `Dialog` adds `CloseOnAction`. The Razor `DialogHost.Show` returns a task with the picked action or null, supports a list of actions with sync or async handlers and custom markup, and adds size, Escape and outside-click options. `SnackbarHost.Show` adds an action handler, sync or async, and a duration; an async handler is awaited before the message closes, and `Snackbar` stops its timer on dispose.
- Both demo sites and `check-dialog.mjs` cover service dialogs, async handlers, close options and snackbar handlers. The size docs and page budget checks allow a 0.5% difference for compressed sizes between SDK builds while raw sizes must match.

## 0.7.12

- `DialogHost.Show` takes optional `fixedHeader` and `fixedFooter` values for one service dialog. Null, the default, uses the `FixedHeader` and `FixedFooter` settings on the host, so different service dialogs can choose different fixed options. `RAZOR.md`, the feedback demo and `check-dialog.mjs` cover the fallback and the per-call override.
- The size docs, page budget and control-size baseline match the build.

## 0.7.11

- The Razor `Dialog` adds `FixedHeader` and `FixedFooter`, both false by default. Set either to true to keep the title or the footer actions in view while the body scrolls. The dialog keeps its white surface and scopes the light colour tokens and `color-scheme` so its text stays readable in the dark scheme.
- The Razor `Dialog` adds `Header` and `Footer` templates in place of `Title` and `Actions`. `DialogHost` exposes `FixedHeader` and `FixedFooter`, so service dialogs use them too.
- The C# `Dialog` adds `FixedHeader(bool)` and `FixedFooter(bool)`, with a header wrapper that shares the same stylesheet rules. `CONTROLS.md` documents the methods, and the C# site shows a long fixed dialog.
- `check-dialog.mjs` checks dark-scheme contrast, fixed header and footer scrolling, templates and service dialogs. Both demo sites and the size docs, page budget and control-size baseline match the build.

## 0.7.10

- The Razor `Dialog` adds `CloseOnEscape` and `CloseOnOutsideClick`, both true by default. Set either to false to keep the dialog open on Escape or on a click behind it; a `DialogAction` or `Close()` closes it. The dialog surface is now white, and `RAZOR.md` documents the options. The control preview shows dialogs with each option off.
- `check-dialog.mjs` checks the default Escape, outside-click and action closing, and that each option set to false keeps the dialog open until its `DialogAction` closes it. Deploy runs the check before it publishes the site.
- The browser check scripts share `browser-check.mjs` for the headless browser, exit wait and temp profile cleanup. On Windows the helper opens the profile by its volume path so a security filter does not lock the folder.

## 0.7.9

- `DataGrid` on both paths adds collapsible row grouping and summary rows: `GroupBy`, `Summarize`, `ClearSummaries`, `GroupColumn`, `Summaries`, `IsGroupCollapsed`, `CollapseGroup`, `ExpandGroup` and `ToggleGroup`, with `SummaryKind` (`Count`, `Sum`, `Average`, `Min`, `Max`). Groups keep their state across pages and filters, summaries use the filtered rows, and a group that crosses a page edge shows its header and summary on both pages. Both demo sites show the grouped grid, and `check-data.mjs` checks the group headers, summaries and collapse toggle.
- `Chart` on both paths adds named series with `ChartSeries`, `AddSeries`, `SetSeries` and `Series`, each with a theme colour or its own colour, and a value tip on pointer hover or keyboard focus for every point, bar and slice. Both demo sites show a two-series chart, and `check-data.mjs` checks the series, value targets and tips.
- `MaterialLocale` adds `Text` and `Digits`. The built-in text of `DataGrid` paging, filter, export, row details, cell editing and group controls, the `Table` row details labels, the date and time pickers and the `CalendarScheduler` month and editor controls follows locale changes. Custom labels stay as set.
- `material apply <preset>` writes `material-preset.css` for `default`, `forest`, `ocean` or `sunset`, links it after `material.css` in `index.html`, adds a Content item to the project and updates existing `.br` sidecars for `index.html` and `material-preset.css`. It supports `--list` and `--dry-run`. Tests and `check-presets.mjs` cover preset switching, including a built page with `.br` sidecars kept.
- The Deploy and Compatibility workflows check per-control wasm sizes with `scripts/check-control-sizes.mjs` and the checked-in `scripts/control-size-baseline.json`; `SIZE.md` documents the report. Deploy also runs `check-presets.mjs`.

## 0.7.8

- Release builds append `-Oz` and `-sMALLOC=emmalloc` to the link flags when `OptimizationPreference` is `Size`, because the LLVM targets link at `-O1`. The `.razor` control module falls from 3,286,909 to 2,702,543 bytes (brotli 655,798 to 650,010) and its JavaScript glue from 231,434 to 116,158 bytes; the C# module falls from 4,318,322 to 3,534,770 bytes (brotli 994,487 to 986,824). A debug build or an explicit `-O` flag in `EmccExtraArgs` keeps its own setting.

## 0.7.7

- `DataGrid` on both paths pins leading and trailing columns: sticky cells with edge shadows, `PinnedLeading`, `PinnedTrailing` and `PinnedWidth`. New CSV export button (`Exportable`, `ExportFileName`) uses a shared CSV builder with a formula guard and a browser save call. Focused tests, demo cards, docs and a browser check cover both.
- The C# path adds `ThemeProvider`, like the Razor path, with demo examples, token docs and tests. `check-theme.mjs` also checks WCAG AA text contrast for the main token pairs in both schemes and all eight accents.
- The Deploy workflow runs `check-screens.mjs`: it compares screenshots of the ThemeProvider examples, the main `DataGrid` and the pinned `DataGrid` on both demo sites with PNG baselines.
- The Razor `DataGrid` rows-per-page select shows the current page size before the user picks a size.

## 0.7.6

- Razor controls repaint after a programmatic call outside an event handler. `DataGrid` shows the result of `Search`, `NextPage` and `PreviousPage`. `Carousel` shows the result of `Next`, `Previous` and `Select`. `Dialog`, `BottomSheet` and `SideSheet` show the result of `Close`, and `MatForm` shows the result of `Reset`.
- The Razor pass now finds by itself whether a reference DLL carries the pass stub types. Each stub type is in its own file and a stub file is left out of the pass compile when the reference DLLs declare its type, so no type is declared twice and the build shows no CS0436 warning. This works for any subset of the stub types. The `MaterialRazorRefStubs` property is gone: a custom `MaterialRazorRefs` DLL needs no extra value.
- Three more accents: Teal, Indigo and Lime. There are now eight accents.

## 0.7.5

- The Razor pass now finds by itself whether a reference DLL carries the pass stub types. Each stub type is in its own file and a stub file is left out of the pass compile when the reference DLLs declare its type, so no type is declared twice and the build shows no CS0436 warning. This works for any subset of the stub types. The `MaterialRazorRefStubs` property is gone: a custom `MaterialRazorRefs` DLL needs no extra value.
- Three more accents: Teal, Indigo and Lime. There are now eight accents.

## 0.7.4

- The Razor pass no longer declares the stub types twice when an app uses the `MaterialAOTWasm.Controls` package. It reads them from `MaterialRazorControls.Real.dll`, which now carries every stub type, so the build shows no CS0436 warnings. An app that sets `MaterialRazorRefs` to a DLL with the stubs also sets the new `MaterialRazorRefStubs` property.
- The Razor pass `razor-tables` now stops the build with a clear error when two `@page` files use the same route template. Templates that differ only by parameter name or letter case count as the same route, and constraints, optional parts and catch-all parts are compared as the runtime `Router` compares them.

## 0.7.3

- The Razor pass `Dom.After` stub now returns `Subscription`, as the real `Dom.After` does, and the stub files add `Subscription`. A new test compares every public member of the Razor pass stubs with the real `MaterialWasm` types, so a stub that falls behind the real API fails the test.

## 0.7.2

- The Razor pass has a new `MaterialRazorPassExtra` hook. An app lists its own model and stub `.cs` files in the app project, the pass compiles them, and the app compiles its real types. The user needs no local copy of the pass project. `README.md` shows an example.

## 0.7.1

- `Router` guards now get the query values in the `values` map together with the route values, so a guard can read a query value such as `?open=1` in the open gate case. `RAZOR.md` and the `NavigationGuard` comment already said so.

## 0.7.0

- Hash routing for `.razor` pages: `@page` route templates with typed constraints (`int`, `long`, `bool`, `double`, `decimal`, `guid`), optional segments and catch-all segments, and `@layout` with `LayoutComponentBase`, `PageGate` and the new `PageLayout`. The build writes `MaterialRouteTable` and `MaterialLayoutTable`, and stops with an error when a route value has no matching `[Parameter]` property or a layout type is not compiled in the app. `Router` matches the hash path, wraps the page in its layout, moves focus to the first heading and scrolls to the top on a route change, and sets the route and query values on the page. A route change gives a new page, and a query change keeps the page state.
- `Router` adds `Redirects`, `Guards` and `Stopped`: a guard or a redirect sends the page to another path before it renders. `NavigationResult` and `NavigationGuard` name the guard results. `Router.Navigate` moves to a path.
- New `RouteLink` component with `Match` (`Exact` or `Prefix`), `ActiveClass`, `aria-current` and `KeepQuery`. `Router.SetQuery` and `Router.QueryPath` set and read query values.
- The router and layouts run on the repository's `PageRenderer` model and also compile on the real ASP.NET `RenderTreeBuilder`.
- `Router` sets a page key by its route template and route values, so a missing optional value gives a new page. `RenderTreeBuilder.SetKey` sets a key only on an open component or element.
- `BrowserHttpHandler` streams response bodies as bytes in chunks, and the templates drop their own handler copies.
- Both demo sites run on the router and layouts. Their browser checks cover routing, links, guards and redirects after AOT.

## 0.6.0

- Controls-only split: the `.razor` controls no longer create an `HttpClient`, load `appsettings.json`, or supply the `AuthApi` transport. Apps supply their own settings, `BrowserHttpHandler`, and `AuthApi.BaseUrl` with a `Send` callback. `AuthApi` has an `Unconfigured` default, and the page shows a clear message when an app has not set them.
- The templates, demo sites, and new `MaterialSampleApp` show the app-owned settings and HTTP setup. The `.razor` controls packages no longer reference `Microsoft.Extensions.Configuration.Json`.
- `MaterialAOTWasm.Controls.Template` and `MaterialAOTWasm.Templates` include the updated templates for the split.

## 0.5.1

- New `ReportViewer` control and `Rdl.Render` on the C# and `.razor` paths draw an RDLC report definition as pages in the page, with no server and no report engine. The reader covers text boxes with runs and styles, lines, rectangles, images and `Tablix` tables with detail and group rows, headers, footers, aggregates, parameters and page breaks. A page header and footer draw on each page with `PrintOnFirstPage` and `PrintOnLastPage`, report aggregates and the page number and count of pages. Both demo sites show a report.
- `Tabs` is redesigned after MudBlazor's [`MudTabs`](https://mudblazor.com/components/tabs): a header of uppercase tabs with a 2px primary slider, icons and badges, disabled tabs, `TabPosition` (`Top`, `Bottom`, `Start`, `End`), `Grow`, `Centered`, `Scrollable`, `Border`, `Outlined`, `Rounded`, `HideSlider` and `KeepPanelsAlive`. The C# and `.razor` controls, the stylesheet and both demo sites take the new options. `Dom.ScrollBy` scrolls an element by a pixel offset, and the scrollable tab bar uses it for its arrows.

## 0.5.0

- `MaterialTheme` adds control density (`ThemeDensity`), shape scale (`ThemeShape`), page direction (`TextDirection`), seed colors (`ApplySeed`, `ClearSeed`, `SeedColor`, `HasSeed`) and a copyable CSS token block (`CssTokens`). Both demo sites add a theme playground, and `check-theme.mjs` checks the new controls.
- `MaterialLocale` formats numbers and short dates for seven locales (`en-US`, `en-GB`, `de-DE`, `fr-FR`, `es-ES`, `ja-JP` and `ar-EG`) without runtime culture data. The Arabic locale also sets right-to-left direction and Arabic digits. The stylesheet adds density, shape and right-to-left rules.
- `DataGrid` adds saved views (`SaveView`, `ApplyView`, `DeleteView`, `SavedViews`) and draggable column widths (`ResizableColumns`, `ColumnWidth`). New `TreeTable` and `VirtualTable` controls show nested rows and many rows with only the visible rows in the page. The `.razor` `VirtualList` and `VirtualTable` build only the rows near the viewport, measure rows taller than `RowHeight`, and `check-data.mjs` checks the row count and the scroll to the last row of both sites. Both demo sites show the new data features.
- `Chart` adds the `Scatter` and `Donut` variants, `AddValues`, `Push`, `Shift`, `StartLive`, `StopLive` and `Remove`. Both demo sites show scatter, donut and live charts.
- Two new templates: `mataotstarter` has hash routing, an API helper and sign-in wiring; `mataotpwa` has a web manifest, a service worker and an install button. The template browser check now covers all five templates.
- New `MaterialWasm.Testing` harness tests controls in memory without a browser. New `scripts/size-report.mjs` reports wasm and CSS sizes. New guides: `DEBUGGING.md`, `MIGRATIONS.md`, `ROADMAP.md` and `SIZE.md`.
- New browser checks: `check-a11y.mjs` checks keyboard order, focus traps, labels and ARIA states; `check-visual.mjs` compares a theme token specimen with `visual/baseline.json`; `check-browsers.mjs` checks Chrome, Edge, Firefox and WebKit, with a weekly Compatibility workflow. The Deploy workflow runs the accessibility and visual checks before it publishes the site.
- Every C# field with an `Error` method now sets `aria-describedby` on its input and a polite live error message with a unique id. The Razor `Field` sets the same `aria-describedby` link. `ErrorTests` checks the ids, live state and cleanup.

## 0.4.19

- The Publish workflow checks all three templates in a browser from the packed packages before it pushes to NuGet. A restore or build error, a missing page heading or a browser console error stops the release.

## 0.4.18

- The light scheme tokens apply at the root, so a `ThemeProvider` with the light scheme keeps its accent. The `.razor` site shows a light rose `ThemeProvider` example.
- The theming section reads the current scheme and accent from `MaterialTheme`, so its buttons and pills stay in sync with the page. Browser checks cover the scheme and accent controls and both `ThemeProvider` examples.
- The light `surface-dim` token, the positive stat trend color and the light and dark `surface-container` tokens use theme tokens. The surface containers follow the chosen accent instead of keeping a violet tint, and browser checks fail if they stop changing with the accent.

## 0.4.17

- Debug builds target `net11.0` and use the .NET 11 browser-wasm (Mono) runtime
  for C# and `.razor` debugging; Release builds keep the NativeAOT-LLVM
  single-`.wasm` output.
- `dotnet run` in Debug starts WasmAppHost and serves the page files, route pages
  and router in both demo sites and the templates. The page calls
  `dotnet.runMain()` so the Mono runtime stays alive, and Debug turns hot reload
  off so the missing browser-tools settings file gives no console error.
- The templates include `.vscode` launch and task files for Chrome and Edge, and
  `Properties/launchSettings.json` for the Debug run.
- The Razor and Controls templates use `ButtonVariant.Outlined` in their sample
  button, so their Debug build compiles.
- The library packages add `net11.0` targets, and the publish and deploy
  workflows use the .NET 11 SDK.
- Clarify the Debug and Release debug documentation and the template launch
  configuration claims.

## 0.4.16

- Add `Icons.Names`, the list of every icon name the library carries.
- Add an Icons page to the `.razor` and C# demo sites, with every icon and its name.

## 0.4.15

- Fix the `.razor` `RangeSlider` error styles: the root uses `md-range--error` and the supporting text uses `md-range__support` and `md-range__support--error`, matching the C# control.
- Add normal and error examples for six selection controls to the `.razor` demo, and add a test that every `.razor` catalog card has a live preview.

## 0.4.14

- Add error support across the C# and `.razor` input controls: error text, `aria-invalid`, `aria-describedby`, `aria-live` and `ErrorChanged` callbacks. `OtpField` keeps its old bool `Error` flag and adds `ErrorText`.
- Add C# `Error(string?)` methods for `RadioGroup`, `Switch`, `Slider`, `Rating`, `ColorField`, `RangeSlider`, `ColorPicker`, `FileField`, `SearchBar`, `DateRangePicker`, `DatePicker`, `TimePicker`, `NumberField`, `TagInput`, `Field` and `MaskedField`.
- Add error styles for those controls, including dark-mode colors, focus and checked states, and layout fixes for supporting text under `Switch` and `Rating`.
- Make the surface token follow the theme accent in light and dark schemes.
- Fix `OtpField` input, focus, paste and keyboard navigation behavior.
- Add C# `DateRangePicker` and error examples to the C# demo, and add error tests for C# controls.

## 0.4.13

- Fix Razor IntelliSense for `MaterialRazorLibrary` apps outside the Razor SDK.
  The design-time target adds the Razor compiler and its shared utilities from
  the .NET SDK at their full path, and stops C# Dev Kit from adding a duplicate
  analyzer.
- Add `CalendarScheduler` to both the C# and `.razor` paths, with add, edit and
  delete in a dialog, shared event helpers, styles, demos and tests.
- The stepper step is a real button inside the list item. Twelve field controls
  point their input at the error text with `aria-describedby`, and four announce
  errors with `aria-live="polite"`.
- A released listener's forget callback now goes through the WebAssembly table,
  so removing the scheduler's string panel no longer calls a table index as a
  function.

## 0.4.12

- Fix the ahead-of-time DOM UTF-8 writer so short ASCII and non-ASCII strings
  cannot crash the page at startup. Short strings stay on the stack and copy
  only their written bytes into the native buffer, with a regression test.
- `RadioGroup` takes a `Direction` setting in C# and `.razor`, with a row layout
  and wrapped supporting text.
- `Chart` skips a redraw when a setter names an unchanged value, and its C# and
  `.razor` accessibility labels name the plotted numbers.
- Tabs pair each tab to its panel with ids, and tooltips expose their text to
  readers through `aria-describedby`.
- Snackbar reports its close once, and `AuthorizeView` and `PageGate` release
  their listener and page when disposed.
- Plain table rows are pooled for reuse, DataGrid caches its sorted and filtered
  rows, and the DOM layer releases old watchers and skips scans that cannot find
  a dialog, palette or placed panel.
- Number formatting on hot paths is culture-free, so a locale that uses a comma
  cannot write one into CSS or an attribute.

## 0.4.11

- `.razor` pages can put `@ref` on an HTML element and read its `DomNode` with
  `Node()`, as in Blazor.
- `.razor` controls reuse the shared enums for variants, placement, chart,
  image, overlay, visibility, button and field options. `Alert` takes
  `ButtonVariant`, and `Tooltip` takes `OverlayPlacement`.
- `MatForm` replaces `DataForm` in the `.razor` library.
- The Razor IntelliSense target adds app pages and the Razor compiler for
  design-time builds.
- The demo site has clear descriptions and copyable examples for all 103 control
  cards, and lists the extra `.razor` controls.

## 0.4.10

- `FormModel<T>` adds `Annotations` for .NET data annotations, `Bind(NumberField)`,
  `IsValid`, `Errors`, `Reset()` and `HasErrors`. The fluent `Errors(ErrorProvider)`
  method is renamed to `ErrorsOn(ErrorProvider)`.
- `NumberField` reports a user change through `OnChange`, so a form binding to it
  needs no DOM event from the page.
- `.razor` `RuleSet` adds `Errors`, `HasErrors` and `Reset()`. `MatForm` adds
  `IsValid`, `HasErrors`, `Errors`, `Reset()` and `OnReset`.
- `.razor` pages can hold a child control with `@ref`, as in Blazor. The Forms
  demo uses it to call `MatForm.Reset()` from its Reset button.
- Inline controls and the extended FAB keep their own width in a column flex
  parent.

## 0.4.9

- `.razor` `Tabs`, `Pagination`, `Stepper`, `SelectField`, `NumberField` and
  `DataGrid` keep the value or page the user chose until the page sends a new
  one, then follow the page again.
- Error text on `.razor` fields has `aria-live="polite"`, `DataGrid` headers
  expose `aria-sort`, and a disabled `Stepper` removes its items from the tab
  order.
- `Confirm` and `Snackbar` clear their open state before they run their
  callbacks, so a later native close or timer does not run the action twice.
- `Error(null)` removes the error line from `TextField`, `TextArea`,
  `SelectField` and `Checkbox`. `TextField` shows its supporting hint again when
  the error goes away.
- `RuleSet.Clear(name?)` clears one validation message or every message. The
  `.razor` demo forms clear their field messages, rules and result text when the
  user edits a field.
- The real frame renderer reads typed event arguments from the event name for a
  plain `EventCallback`, and sets a select value again after its options exist.

## 0.4.8

- `dotnet run` and `dotnet publish` find the Emscripten packs from `wasm-tools`
  and set the linker paths, so apps no longer need `publish.sh` or `serve.py`.
  `dotnet watch --no-hot-reload` rebuilds and restarts the server after a change.
- The templates reference the current package version and set `SelfContained`
  and `PublishTrimmed` before restore, so a fresh app restores the linker task
  package and publishes.
- `MaterialAOTWasmDebug=true` keeps the debug line table and stack-trace method
  names. `dotnet run --property:MaterialAOTWasmDebug=true` passes the switch to
  its publish, and the Razor pass names the real `.razor` file in the line table.
- Each control page has its own URL path on both demo sites, such as
  `/components/button`, instead of only a hash. Old `#control-button` links move
  to the new path.
- Link clicks use the browser history, so Back and Forward move between pages
  without a reload, and a shared path opens the same control directly.
- Both demo builds write an `index.html` for each route, under the base path set
  by `MATERIAL_BASE`. Each route page has its own title and description, and
  the page title and description follow route changes in the browser.
- Both demo sites share one router script, `site-router.js`.
- Control pages on both demo sites show small, normal and large samples under
  the preview when the control has a `Size` API and a sample in the catalog.
- `MaterialSize` sets one global size for every C# and .razor control, with
  `SetGlobal(ControlSize.Small)` or `SetGlobal("small")` and `Reset()`. Every C#
  control now takes the global size, and the controls with size styles have a
  `.Size(ControlSize)` method to override it. A change of the global size updates
  the C# controls already on the page. The .razor controls use the global size
  when `Size` is empty, which is the new default. Both demo sites have a small
  Small/Normal/Large switcher in the app bar, and they keep the selected size in
  local storage across pages and reloads.
- `Dom.GetStorage(key)` and `Dom.SetStorage(key, value)` read and write a value in
  the browser's local storage.
- The Deploy workflow runs `check-routes.mjs`, `check-pages.mjs` and
  `check-layout.mjs` after the site builds, so a route, page or layout break
  stops the deploy. `check-pages.mjs` opens every generated route page on both
  sites and checks its title, description and active page.
- `Dom.CurrentPath()` returns the path part of the page URL, such as
  `/components/button`, or an empty string.

## 0.4.7

- A control page now has its own heading and description above the tabs, and a
  link back to the Components page.
- The active sidebar item and top bar link follow the current page.
- The footer stays at the bottom of the page on short pages.
- The `.razor` site stamps its script, stylesheet and module URLs with the build
  time, so a new deploy does not stay behind a cached copy.

## 0.4.6

- Both demo sites show one control on each page. A new Components page lists all
  103 controls, and a URL hash opens one control directly, also after a reload.
- The search box in the drawer filters the control list on both sites as you type,
  and shows a message when no control matches.
- The `.razor` `SearchBar` updates its text on each input event.
- `Dom.CurrentHash()` returns the hash part of the page URL, such as
  `#control-table`, or an empty string.

## 0.4.5

- Both paths have eight new controls: `Spacer`, `Paper`, `Typography`, `Field`,
  `ButtonGroup`, `NavMenu`, `Collapse` and `ScrollToTop`. Each one has a C#
  class, a `.razor` file and a card on both sites.
- The `.razor` controls document every parameter with an XML comment, and the
  `.razor` site has an API tab that reads them. The drawer of the site groups
  the controls like `CONTROLS.md`.
- `NumberField` keeps its label and its step buttons inside one box, on both
  paths.
- The `.razor` renderer places the child content of a control where the
  control sits, sends the arguments of a change event, stops the browser's
  own submit when the page handles it, and reads a check box as a bool.
- Both paths share the DOM layer, and the binding types stay out of the
  runtime package.
- The `.razor` site runs on the real ASP.NET Core component model through the
  new `FrameRenderer`, and its hero shows the size of the published module.

## 0.4.4

- The component model runs the steps a .razor control writes. `ShouldRender` is
  asked before each paint after the first, so a control can keep the tree of its
  last paint. `OnAfterRender` and `OnAfterRenderAsync` run once the page holds
  the new tree, so a control can measure an element and then ask for one more
  paint.
- `OnInitializedAsync` and `OnParametersSetAsync` run as well, so a control that
  overrides only the async steps is no longer skipped. A step that fails writes
  one line in the page's console, with the control and the error, and the page
  goes on. The task of `DisposeAsync` is kept until it ends.

## 0.4.3

- A page lets go when it leaves the screen. `PageRenderer` has `Dispose`, and a
  second page puts the first page away: its controls run their clean-up, its
  listeners stop and its elements leave the page. A page that left cannot paint
  again, so a timer in an old control cannot change the page.
- A parent that leaves the page stops the listeners of its children, and C#
  drops their handlers. Before this, `dom.js` kept a listener for every child
  under a removed element, and the callback table kept the control behind it,
  for the life of the app.

## 0.4.2

- The `.razor` renderer runs the clean-up of a control that leaves the page and
  drops the control. `AuthorizeView` and `PageGate` stop listening to
  `Session.Changed` when their page removes them, so a dead view or gate does
  not stay in the tree. A control that comes back is a new instance.

## 0.4.1

- The `.razor` renderer gives an event listener the callback of the latest
  paint. A listener that kept the callback of the first paint made a reused
  element, or a new instance of a control, act on a control that the page no
  longer showed: a table sort, a tab pick and a row click could go to an old
  control. A slot now lets go of its listeners when the page removes it.

## 0.4.0

Events that a page could not hear before. Each one is a chainable `On*` call
that returns the control, and its handler gets the value it needs.

- `TreeView` and `TreeItem` report `OnToggle`, `OnSelect` and `OnActivate`.
- `Table` reports `OnSort`, and `DataGrid` reports `OnPage` and `OnSearch`.
- `TextField` and `TextArea` report `OnFocus`, `OnBlur` and `OnEnter`.
- `Slider` and `RangeSlider` report `OnChange` when the user lets go.
- `Accordion` and `ExpansionCard` report `OnToggle`.
- `Wizard` reports `OnStep`, `OnBack` and `OnCancel`.
- `Carousel` reports `OnChange`, and `Calendar` reports `OnMonthChange`.
- `NavigationRail`, `NavigationBar` and `ResponsiveNav` report `OnSelect`.
- `Menu`, `ContextMenu`, `Popover` and `CommandPalette` report `OnOpen` and `OnClose`.
- `Snackbar` and `ToastQueue` report `OnDismiss`.
- `FileField` reports `OnFiles` with the name, size and type of each file.
- `DataGrid` shows the rows on screen and the total in its footer, as in
  `1–10 of 137 rows`, and lets the user pick the rows per page with
  `PageSizes` and `OnPageSize`. `Total` and `RowsPerPage` came with it.
- `DomNode` has `OnKeyDown(key, handler)`.
- The C# path has the nine controls that the `.razor` library had first:
  `Highlighter`, `Image`, `Element`, `AvatarGroup`, `ToolBar`, `Chart`,
  `ColorPicker`, `DateRangePicker` and `Overlay`. Both paths draw the same
  markup, so one stylesheet serves them.
- A `.razor` overlay runs the page's close handler after the paint, so the page
  shows the change at once, and the renderer no longer paints from within a
  paint.
- Both paths have `Link`, a text link with the colour and the underline of
  Material 3. `External` opens it in a new tab, `Underline` of `false` draws the
  line on hover only, and `Disabled` takes the address away.
- Both paths have a sign-in: `Session` holds the person and the roles, `User`
  reads a token or an answer of the API, `Policies` names a rule, `AuthApi`
  signs in and out through the API, `AuthorizeView` shows one part to a person
  who fits and another to the rest, and `SignInCard` is the form. The session
  comes from a cookie, or from a token the page keeps in memory. The page does
  not check a signature: the API checks every call.
- Both paths have `PageGate`, which holds a whole page back until a person signs
  in, and returns the page to the sign-in card when the API answers 401 or 403.
  `AuthApi.Refused(answer)` does the same for a call of the page itself. The
  `.razor` `AuthorizeView` and `PageGate` stop listening to `Session.Changed`
  when they leave the page, so dead views do not pile up.
- The `.razor` renderer calls `OnInitialized` for the page and for every control,
  one time for each instance, as Blazor does. A control that sets itself up
  there, as `PageGate` does with its listener and its call to `AuthApi.Me`, now
  works.
- `NavigationDrawer` reports `OnToggle` in both paths, with `true` when the drawer
  expands and `false` when it collapses. The C# drawer also has `IsOpen`.
  `.razor` reports each change of `Open`, because the page holds that value.
- The sign-in card takes controls of the page in both paths: `Extras` in C# and
  `Extra` in `.razor`, under the two fields and above the button. The C#
  `PageGate` gives the card it shows as `Card`, and a `.razor` page passes
  `Extra` on the card itself, so a second way in needs no screen of its own.
  The two demo sites no longer ask a guest to sign in, and each shows the card
  with an extra control as a specimen.

## 0.3.1

One package for each path. The runtime of `MaterialAOTWasm.Base` now travels
inside `MaterialAOTWasm.Web`, and so inside `MaterialAOTWasm.Controls`, so an
app references one package and not two.

- `MaterialAOTWasm.Web` carries the `.razor` controls, the event handler
  names, the DOM layer, the theme, the stylesheet and the build steps.
  `dotnet new mataotrazor` references it alone.
- `MaterialAOTWasm.Controls` carries the same runtime and every control as one
  DLL, and depends on `MaterialAOTWasm.Web`.
- `MaterialAOTWasm.Controls.Template` is a new package, and it owns the DLL path.
  `dotnet new matcontrols` makes a project that uses the controls package alone,
  and its publish output is one `.wasm` file with no `_framework` folder.
- `mataotdll` is gone: `matcontrols` makes the same app, in the package of the
  path it uses.
- `MaterialAOTWasm.Base` is no longer a package. Its content is in
  `MaterialAOTWasm.Web`.
- `MaterialAOTWasm` is the C# path alone: it holds no `.razor` file and no Razor
  type, and it references none. `MaterialAOTWasm.Web` is the `.razor` path
  alone. An app takes one of the two.
- `MaterialAOTWasm.Cli` stays as it is: a package that is a tool cannot also
  carry a library.
- The Web package keeps `Razor/Button.razor` at the top of that folder and its
  props at the top of `buildTransitive`, so the Razor pass finds the controls.
- The package turns debug info off in a target, for a `browser-wasm` build only,
  so a plain library that references it keeps its own debug info.
- A `.razor` page reads `Env` as a C# page does. The Razor pass has a stub of it,
  so `Env.Get("API_URL")` compiles, and `_Imports.razor` gives the page
  `@using MaterialWasm`.
- The `.razor` templates show the mode, the app name and the API address from
  `appsettings.json` and the file of the mode, so a new app starts with them.
- The `.razor` controls carry the events of the C# controls: keys, a clear
  button, the wait before a search, the open state of a select and its several
  values, the error text of a toggle, the open and close of a picker, a menu and
  a dialog, the page size and a double click on a row, a tree item's activate,
  the wizard's back and cancel, the stepper's step and the snackbar's dismiss.
- A `.razor` dialog closes on Escape, on a click behind it and on a click of any
  footer action, and it hides when the page turns `Open` off, as the C# dialog
  does.
- A dialog of either path runs its close handler on Escape even when the browser
  holds back the close event: the script sends the close itself.
- The `.razor` data grid takes a filter row, a click on a cell and an edited
  cell, and the file picker takes a file that the user drags onto it.
- The `.razor` library adds `Highlighter`, `Image`, `Element`, `AvatarGroup`,
  `ToolBar`, `DateRangePicker`, `Chart`, `ColorPicker` and `Overlay`.
- The `.razor` stepper takes `Linear`, `AlternativeLabel`, `ErrorStep` and
  `Disabled`; the tree takes `Dense`, `Selected`, `Disabled` and `EndText`; the
  alert takes `Variant`, `Dense`, `Square` and `ShowCloseIcon`; the tooltip takes
  `Placement`, `Arrow`, `Delay` and `Disabled`.
- A handler with no argument works on an event that carries one, as the click of
  a clear button does.
- Every package names the MIT license.

## 0.3.0

The `.razor` control library ships as its own package, with a template that uses it.

- `MaterialAOTWasm.Web` carries the 96 `.razor` controls and the props file that adds them to the Razor pass. The publish workflow packs it.
- `dotnet new mataotrazor` makes a `.razor` page that uses the control library and publishes one `.wasm`. `mataot` stays as it is.
- `ThemeProvider` sets a scheme and an accent on its own part of the page.
- `Form` and `FormRules` check a form before it sends.
- A select shows the option the page chose, and a control's `OnParametersSet` runs before its render.

## 0.2.2

Material 3 components in C#, with small, normal and large sizes on every control,
light and dark themes with five accents, and a demo site at
https://pearlve.github.io/materialwasm/.

- A signal binding ties itself to the node it writes to, and stops when that node is removed.
- A computed value made on a node is disposed with the node, so the signals drop it.
- `ForEach` keeps a keyed list, so a filter or a sort moves only the rows that changed.
- `CommandPalette.Remove()` takes the palette's dialog off the page and frees its handlers.
- `MaterialAOTWasm.Templates` carries these notes too.
