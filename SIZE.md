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
```

The script needs Node 18 or later and no packages. It skips `.pdb` and `.map`
files in the build-folder total. If a site is not built, the script says so. If
a built site is missing a core file, the script exits with status 1.

### Example output

The numbers below come from a local Release build. They change with the source,
the SDK and the compiler; measure your own build instead of copying these.

```text
.razor site (MaterialAotRazorSite/out)
  file                         role         raw       gzip     brotli
  materialaotrazorsite.wasm    wasm     2.58 MB   876.5 KB   634.8 KB
  materialaotrazorsite.js      js      113.4 KB    30.7 KB    27.1 KB
  material.css                 css     183.0 KB    30.6 KB    24.4 KB
  ...
  core total (wasm + js + css)          2.87 MB   937.8 KB   686.2 KB
  raw bytes: 3,006,088 B core; 6,257,687 B in 264 build files (no .pdb/.map)

C# site (MaterialAOTSite/out)
  file                         role         raw       gzip     brotli
  MaterialAOTSite.wasm         wasm     3.37 MB    1.31 MB   963.7 KB
  MaterialAOTSite.js           js      123.4 KB    33.0 KB    29.2 KB
  material.css                 css     183.0 KB    30.6 KB    24.4 KB
  ...
  core total (wasm + js + css)          3.67 MB    1.37 MB  1017.3 KB
  raw bytes: 3,848,470 B core; 5,368,535 B in 254 build files (no .pdb/.map)
```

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
  JavaScript glue shrink in the link.
- `InvariantGlobalization=true`.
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

Use these steps to estimate the cost of a control:

1. Build a baseline app that does not use the control.
2. Build the same app with the control and one real event handler.
3. Run `node scripts/size-report.mjs --site <site>` on both outputs and compare
   the raw `.wasm` rows.

The browser checks and release scripts use the same report, so a large change to
the modules shows up before a deploy or a NuGet push.

## CSS and token changes

`MaterialWasm/wwwroot/material.css` is copied into each built page as
`material.css`. The sheet carries all component rules and the theme tokens for
light, dark and the eight accents. When you add a rule, check the CSS row in the
report. Keep component rules together and avoid repeating long token blocks:
the color roles derive from `--md-accent` with `color-mix`, which keeps the light
and dark blocks small and consistent.
