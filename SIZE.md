# Size guide

MaterialWasm builds one static WebAssembly module for each site or app. The
module carries the controls, the runtime layer and the DOM bridge. The browser
also downloads the JavaScript glue, the stylesheet and the page shell.

## Measure a build

Build a site, then run the size report:

```bash
bash MaterialAotRazorSite/build.sh
bash MaterialAOTSite/build.sh
node scripts/size-report.mjs
```

The script reads `MaterialAotRazorSite/out` and `MaterialAOTSite/out`. It prints
the size of each core file as raw bytes, gzip and brotli, followed by the core
total and the size of all build files without debug symbols. The gzip size is
measured with zlib. The brotli size is read from the `.br` file that publish
writes beside the file, so it matches what the static host sends. Use it after
a change, and before a release.

Options:

```bash
node scripts/size-report.mjs --site razor   # only the .razor site
node scripts/size-report.mjs --site aot     # only the C# site
node scripts/size-report.mjs --json         # machine-readable output
node scripts/size-report.mjs --update-docs  # write the size numbers in the docs
node scripts/size-report.mjs --check-docs   # fail when a doc number does not match
node scripts/size-report.mjs --update-budget # write the overall page budgets
node scripts/size-report.mjs --check-budget  # fail when a page size is over budget
```

The script needs Node 18 or later and no packages. It skips `.pdb` and `.map`
files in the build-folder total. If a site is not built, the script says so. If
a built site is missing a core file, the script exits with status 1. The checks
have tests in `scripts/size-report.test.mjs`; run them with
`node --test scripts/size-report.test.mjs`.

### Example output

The numbers below come from a local Release build. They change with the source,
the SDK and the compiler; measure your own build instead of copying these. The
size numbers in `README.md`, `MaterialAOTSite/README.md` and
`MaterialAotRazorSite/Sections/SiteInfo.razor` come from the same report.
Run `node scripts/size-report.mjs --update-docs` after a size change. The CI
check runs `node scripts/size-report.mjs --check-docs` and fails when a doc
value does not match the built sites. Raw sizes must match exactly. Gzip and
brotli sizes may differ by up to 0.5% between SDK versions on different
machines, so the check accepts that small difference. The example leaves out the
build-file byte total and extra page files because their size changes with the
page base path.

The overall page budget lives in `scripts/page-size-baseline.json`. It limits
the raw and brotli bytes for wasm, JavaScript, CSS and the core total on both
sites. The Deploy and Compatibility workflows run
`node scripts/size-report.mjs --check-budget` after both site builds. Raw
budgets must match exactly; brotli budgets allow the same 0.5% difference. After
you review a size change, update the file with
`node scripts/size-report.mjs --update-budget`.

<!-- size-report:sites:start -->
```text
.razor site (MaterialAotRazorSite/out)
  file                         role         raw       gzip     brotli
  materialaotrazorsite.wasm    wasm     2.95 MB   986.7 KB   701.4 KB
  materialaotrazorsite.js      js      126.4 KB    34.5 KB    30.2 KB
  material.css                 css     187.1 KB    32.0 KB    25.2 KB
  ...
  core total (wasm + js + css)          3.26 MB    1.03 MB   756.8 KB
  raw bytes: 3,414,207 B core; 256 build files (no .pdb/.map)

C# site (MaterialAOTSite/out)
  file                         role         raw       gzip     brotli
  MaterialAOTSite.wasm         wasm     3.87 MB    1.43 MB    1.01 MB
  MaterialAOTSite.js           js      138.6 KB    37.4 KB    32.8 KB
  material.css                 css     187.1 KB    32.0 KB    25.2 KB
  ...
  core total (wasm + js + css)          4.19 MB    1.50 MB    1.07 MB
  raw bytes: 4,395,039 B core; 254 build files (no .pdb/.map)
```
<!-- size-report:sites:end -->

The `wasm` row is the main cost. The `js` row is the Emscripten glue and
`dom.js`, and the `css` row is the shared stylesheet. The gzip and brotli
columns show what a static host sends when compression is on.

## What a release build already does

A normal Release publish sets the small defaults for a `browser-wasm` build:

- `MaterialAOTWasmRuntime=Aot` in Release; Debug uses the Mono browser-wasm
  runtime.
- `PublishTrimmed=true`, `SelfContained=true` and
  `OptimizationPreference=Size`.
- The final emcc link runs at `-Oz` for a size build, so the module and the
  JavaScript glue shrink in the link. The post-link `wasm-opt` pass runs at
  `-Oz` too, with the feature flags that the module needs. A build that keeps
  debug info does not run that pass.
- `WasmEnableSIMD=false`, because the controls do little bulk data work. Set
  `-p:WasmEnableSIMD=true` to keep SIMD and accept a larger module.
- Threads are off by default. Set `-p:WasmEnableThreads=true` to build a
  threaded module; the build also adds `--enable-threads` to the wasm-opt
  flags. The host must send cross-origin isolation headers
  (`Cross-Origin-Opener-Policy: same-origin` and
  `Cross-Origin-Embedder-Policy: require-corp`) so the browser can use
  `SharedArrayBuffer`. A threaded page installs a main-thread
  `SynchronizationContext` at start, so an `await` continuation or a
  `Task.Delay` handler updates the page on the main thread. The HTTP body
  stream also sends its page calls back to the main thread.
- `InvariantGlobalization=true` and `UseSystemResourceKeys=true`. Framework
  exception messages become resource keys; set
  `-p:UseSystemResourceKeys=false` to keep the full messages.
- `StackTraceSupport=false` and no native debug symbols, so debug info stays
  out unless it is asked for.
- A Brotli file sits beside each static web file in the publish folder
  (`material.css.br`, `app.js.br`, `app.wasm.br` and so on). The publish writes
  them by default. Set `-p:MaterialAOTWasmBrotli=false` to turn this off.

A normal Release module is about 0.8 MB smaller than a module with debug info.
Debug info is the largest single part of a wasm module.

## Keep a release small

- **Build Release for production.** `dotnet publish -c Release -o out` uses the
  NativeAOT-LLVM single-`.wasm` output. A Debug build uses the larger Mono
  runtime and is for debugging only.
- **Do not turn on debug info in production.** Keep
  `MaterialAOTWasmDebug=false` and do not set `MaterialAOTWasmDebugInfo=true`.
  Use them only for a local debug build:
  `dotnet publish -c Release -p:MaterialAOTWasmDebug=true -o debug-out`.
  Use `MaterialAOTWasmDebugInfo=true` when only the line table is needed, for
  example for source-level stack traces without method names.
- **Reference one control package, not two.** `MaterialAOTWasm` is the C# path.
  `MaterialAOTWasm.Web` is the `.razor` source path, and
  `MaterialAOTWasm.Controls` is the `.razor` controls as one DLL. Do not put
  `MaterialAOTWasm` next to `MaterialAOTWasm.Web` or
  `MaterialAOTWasm.Controls`: the same types enter twice and the build stops.
- **Copy only the `.razor` controls you use.** With
  `MaterialRazorLibrary=true`, every `.razor` control in `MaterialAOTWasm.Web`
  enters the build. For a small app, use `material add <name> --razor` to copy
  the controls you need into the project, or use `MaterialAOTWasm.Controls` for
  the DLL path. Keep `MaterialRazorLibrary` off in that case.
- **Keep hot paths free of large runtime helpers.** The library avoids
  `double.TryParse`, `ToString` on numbers and LINQ in hot paths. Use
  `Numbers.Digits`, `Numbers.Format` and `Numbers.TryNumber` in your own
  controls. The full number and LINQ code adds tens of KB.
- **Do not add a second framework.** The page needs no React, Vue, Angular or
  runtime CSS-in-JS. A small static script is enough for an API call or a PWA
  service worker.
- **Check the stylesheet.** `material.css` is one shared file with every control
  style. If the app uses only a few controls, a production site can remove the
  unused rules from its copy or serve the file compressed. The report shows the
  raw, gzip and brotli sizes.
- **Serve compressed files.** Publish writes a `.br` file beside each static
  web file. A static host can send it with `Content-Encoding: br` when the
  browser accepts brotli. The bundled `serve.js` does this for local checks and
  `dotnet run`. The compressed size is the payload the browser downloads.
  GitHub Pages and the common static hosts compress on the fly themselves.
- **Set the wasm MIME type.** Serve `.wasm` as `application/wasm`. A wrong type
  stops the module before it starts, including the smaller builds.

## Per-control sizes

The current package links one module, so the compiler makes one `.wasm` file for
the whole app. The size of one control is not a separate number: the trimmer
removes code that nothing references, and controls share the runtime, DOM layer
and theme.

The per-control check reads the wasm object files from a built site and sums the
function bytes whose symbols belong to each control type. It counts nested
types, lambdas and closures with their control. It does not count the shared
runtime, BCL, site code or link-time trimming. Use the numbers for comparison
between builds and for the CI guard; they are not the size of a standalone app.

```bash
bash MaterialAotRazorSite/build.sh
bash MaterialAOTSite/build.sh
node scripts/check-control-sizes.mjs
```

The check covers the `.razor` controls in `MaterialAOTWasm.Web/Razor` and the C#
classes in `MaterialWasm/Components`. It uses the Emscripten 6.0.2 toolchain's
`llvm-nm --print-size`, which the NativeAOT-LLVM SDK restores for the site
builds. The script prints
each active control in descending byte order, with its baseline and change.
Options:

```bash
node scripts/check-control-sizes.mjs --top 20     # only the 20 largest per site
node scripts/check-control-sizes.mjs --site razor # only the .razor site
node scripts/check-control-sizes.mjs --site aot   # only the C# site
node scripts/check-control-sizes.mjs --json       # machine-readable output
```

The budgets live in `scripts/control-size-baseline.json`. The check fails when a
control grows by more than 64 B or 1% of its baseline (0 B for an inactive
control), or when a source control has no baseline entry. After you review an
intended growth, update the baseline and commit it:

```bash
node scripts/check-control-sizes.mjs --update-baseline
```

The Deploy, Compatibility and Publish workflows run the check after both site
builds. The release preflight also runs it before any package is pushed to
NuGet. When `GITHUB_STEP_SUMMARY` is set, the check also writes the largest controls and
any guard failures to the workflow summary. The full table is in the step log.

For an end-to-end estimate that includes shared code, build a baseline app that
does not use the control, build the same app with the control and one real event
handler, and compare the raw `.wasm` rows from `scripts/size-report.mjs`.

## CSS and token changes

`MaterialWasm/wwwroot/material.css` is copied into each built page as
`material.css`. The sheet carries all component rules and the theme tokens for
light, dark and the eight accents. When you add a rule, check the CSS row in the
report. Keep component rules together and avoid repeating long token blocks:
the color roles derive from `--md-accent` with `color-mix`, which keeps the light
and dark blocks small and consistent.
