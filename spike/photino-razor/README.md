# Desktop window for the razor controls (Photino.NET spike)

The razor path publishes a static site: `MaterialAotRazorSite/out-real` holds
`index.html`, the `.js` glue, the `.wasm` and `material.css`. No server is
needed. This spike shows that folder in a native window and proves, with a count,
whether the .NET wasm started inside it.

## Files

- `Desktop.csproj` — `net10.0`, `Photino.NET` 4.0.16 (newest official), and the
  ASP.NET Core framework for Kestrel. No other packages.
- `Program.cs` — starts Kestrel on a free loopback port, serves the folder with
  `.wasm` -> `application/wasm`, `.js`/`.mjs` -> `text/javascript`,
  `.json` -> `application/json`, then opens a 1200x800 Photino window at
  `/probe.html`.
- `/probe.html` is served from memory, not from the site folder. It holds
  `/index.html` in an iframe of the same origin, waits 12 s, then sends the
  counts of `.md-field`, `.md-number` and `.md-number__step` to .NET with
  `window.external.sendMessage`. It also reports the same facts over
  `/report?...`, so a run can tell "the page did not start" from "the Photino
  bridge did not work".

## Run

```bash
# Make the site first (see MaterialAotRazorSite/build.sh for the Emscripten pin)
bash MaterialAotRazorSite/build.sh --real

cd spike/photino-razor
dotnet build
dotnet run                       # opens the window and stays open
dotnet run -- --smoke            # prints what the page drew, then exits
dotnet run -- --smoke --scheme   # same, but served through an app:// scheme
```

## What the smoke line proves

```
smoke: page reports {"stage":"counted","fields":33,"numbers":4,"steps":8,"title":"MaterialWasm .razor site"}
```

That line means the window's webview ran the published page, the .NET wasm
started inside it, and the razor controls were drawn: 33 fields, 4 number fields
and 8 step buttons. A timeout line with exit code 1 means the page never
reported.

## Prerequisites per OS

| OS | Needs |
|---|---|
| Windows | .NET 10 SDK, WebView2 runtime (already on Windows 10 1803+) |
| macOS | .NET 10 SDK, WKWebView ships with the system |
| Linux | .NET 10 SDK, `libwebkit2gtk-4.1-0` and `gir1.2-gtk-3.0` |

## Result on this machine (Windows, 14 Dec 2026)

Passes. The first run opened the window but the webview stayed blank and asked
for nothing. The cause was a missing `[STAThread]` on `Main`: WebView2 needs a
single-threaded apartment, and without it the browser control never starts. With
it, one run shows the whole chain:

```
req: /probe.html
smoke: page reports {"stage":"boot","bridge":"function"}
req: /index.html
req: /materialaotrazorsite.js
req: /material.css
smoke: page reports {"stage":"frame-loaded","title":"MaterialWasm .razor site"}
req: /materialaotrazorsite.wasm
smoke: page reports {"stage":"counted","fields":33,"numbers":4,"steps":8,"title":"MaterialWasm .razor site"}
```

Exit code 0. The window closes itself on the `counted` message.

### If it is blank on your machine

Photino.NET 4.0.16 is the newest official package (January 2025) and targets
`net8.0`/`net9.0`; it runs on `net10.0` here. These were checked and are not the
cause: the address is set as Photino needs it on Windows (`StartUrl` before
`WaitForClose`, tryphotino/photino.NET#274), `--no-proxy-server`,
`--disable-gpu`, the `app://` custom scheme, and a Tauri 2 window on the same
machine with the same WebView2, which loaded this site fine. The maintained fork
`PhotinoX` 5.6.0 targets `net10.0` with another API (`PhotinoApplication`,
`Initialize()`/`Show()`); use it if 4.0.16 fails.
