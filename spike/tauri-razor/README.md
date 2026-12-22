# Desktop window for the razor controls (Tauri 2 spike)

The razor path already publishes a static site: `MaterialAotRazorSite/out-real`
holds `index.html`, the `.js` glue, the `.wasm` and `material.css`. No server is
needed. Tauri embeds that folder in a native binary and serves it from its own
scheme, so the same build runs on Windows, macOS and Linux.

## Files

- `src-tauri/Cargo.toml` — one dependency, `tauri` 2.
- `src-tauri/tauri.conf.json` — `build.frontendDist` points at the built razor
  site, and `app.windows` opens one 1200x800 window.
- `src-tauri/src/main.rs` — starts the window; `--smoke` waits 12 s, asks the
  document how many `.md-field` and `.md-number` nodes it holds, prints them and
  exits.

## Build and run

```bash
# Make the site first (needs the Emscripten pin, see MaterialAotRazorSite/build.sh)
bash MaterialAotRazorSite/build.sh --real

cd spike/tauri-razor/src-tauri
cargo build            # ~5 min the first time, then seconds
cargo run              # opens the window and stays open
cargo run -- --smoke   # prints what the page rendered, then exits
```

`frontendDist` is read at compile time, so rebuild after a new site build.

## What each OS needs

| OS | Needs |
|---|---|
| Windows | MSVC build tools, WebView2 runtime (already on Windows 10 1803+) |
| macOS | Xcode command line tools (`xcode-select --install`), WKWebView ships with the OS |
| Linux | `libwebkit2gtk-4.1-dev`, `build-essential`, `libssl-dev`, `librsvg2-dev`, `libayatana-appindicator3-dev` |

## Known limits found in the research

- Tauri serves `application/wasm` by content sniffing, so
  `WebAssembly.instantiateStreaming` works. A missing file comes back as
  `index.html` with status 200, so a wrong path shows a MIME error, not a 404.
- The window origin is `http://tauri.localhost` on Windows and
  `tauri://localhost` on macOS and Linux. macOS does not treat that as a secure
  context, so `SharedArrayBuffer` is `undefined` there; WebKitGTK has no
  `SharedArrayBuffer` at all. Our wasm build is single-threaded today, so it does
  not need it.
- Shipping needs signing per OS: Authenticode on Windows, Developer ID plus
  notarization on macOS, and AppImage or deb on Linux. `bundle.active` is `false`
  here, so this spike builds the binary and no installer.
