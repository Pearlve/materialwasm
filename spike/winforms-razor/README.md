# Desktop window for the file-based app (WinForms + WebView2)

`MaterialFileApp` publishes a static folder: `index.html`, the `.js` glue,
`material.css` and one `.wasm`. `MaterialFileApp/out` holds that folder.
`spike/winforms-razor` shows it in a C# Windows Forms window.

The controls are WebAssembly, so a WinForms window cannot draw them with
`Button`, `Label` and other WinForms controls. It hosts them in a browser
control instead. The WinForms app uses the WebView2 control from
`Microsoft.Web.WebView2`, the Edge engine that ships with Windows 10 1803 and
later. The page opens with a `file://` URL from the `MaterialFileApp/out`
folder, with the `--allow-file-access-from-files` browser flag, so the app
starts no web server.

## Files

- `WinFormsRazor.cs` — a file-based app with no project file. Its `#:package` and
  `#:property` directives set `net10.0-windows`, `UseWindowsForms`, `Exe`, the
  `Microsoft.Web.WebView2` package and `Microsoft.Extensions.DependencyInjection`.
  It creates a service collection and resolves a `HostValue` from it, creates the
  form, adds the `WebView2` control, and opens `MaterialFileApp/out/index.html`
  with a `file://` URL and the value in the URL fragment. The `Alert` Razor
  control on the page reads that fragment through `Dom.CurrentHash()` and shows
  the value.
  With `--smoke` the window stays off the screen, the code waits for the page to
  mount, clicks **Say hello**, checks the `Alert` message, prints what the page
  shows, and exits.

## Build and run

```bash
# Make the site first.
dotnet publish MaterialFileApp/MaterialFileApp.cs -c Release -o MaterialFileApp/out

cd spike/winforms-razor
dotnet run WinFormsRazor.cs                 # opens the window and stays open
dotnet run WinFormsRazor.cs -- --smoke      # prints what the page rendered, then exits
```

## What the smoke line proves

```
smoke: page reports {"heading":"Hello from a file-based app.","fields":1,"greeting":"Hello, stranger.","host":"Value from Windows Forms dependency injection."}
```

That line means the WebView2 control loaded the published folder from its
`file://` URL, the .wasm module started, the Razor page mounted its controls, the
`Alert` control showed the value resolved from the WinForms dependency injection
container, and a button click reached the C# handler.

## Notes

- **`file://` URL.** The page opens from its file path, not from a web server.
  The environment passes `--allow-file-access-from-files` so the script can read
  the `.wasm` module in the same folder.
- **The console window.** The app uses `OutputType` `Exe` so `--smoke` can
  print to the terminal. For a real app, use `WinExe` and copy
  `MaterialFileApp/out` beside the program, or embed the files as resources.
- **File-based app.** `WinFormsRazor.cs` has no `.csproj`; the directives at the
  top give the SDK the framework, the WinForms switch and the packages. The app
  sets `PublishAot=false`, because file-based apps turn Native AOT on by default.
- **Same pattern for the other apps.** `MaterialAotRazorSite/out-real` or a
  site from `dotnet new matcontrols` works the same way: point the file URL at
  that folder and open its `index.html`. `spike/photino-razor` and
  `spike/tauri-razor` show the same site in other desktop shells.
- **Not a native WinForms UI.** The window controls (title bar, resize) are
  WinForms. The page inside is HTML drawn by WebView2. To call WinForms code
  from the page, use `web.CoreWebView2.WebMessageReceived` with
  `window.chrome.webview.postMessage` in the page.
