# Desktop window for the file-based app (WinForms + WebView2)

`MaterialFileApp` publishes a static folder: `index.html`, the `.js` glue,
`material.css` and one `.wasm`. `MaterialFileApp/out` holds that folder.
`spike/winforms-razor` shows it in a C# Windows Forms window.

The controls are WebAssembly, so a WinForms window cannot draw them with
`Button`, `Label` and other WinForms controls. It hosts them in a browser
control instead. The WinForms app uses the WebView2 control from
`Microsoft.Web.WebView2`, the Edge engine that ships with Windows 10 1803 and
later. The site folder is mapped to the private host
`https://material.local/` with `SetVirtualHostNameToFolderMapping`, so the app
starts no web server.

## Files

- `WinFormsRazor.csproj` — `net10.0-windows`, `UseWindowsForms`, one package:
  `Microsoft.Web.WebView2`.
- `Program.cs` — creates the form, adds the `WebView2` control, maps
  `MaterialFileApp/out` to `https://material.local/`, and navigates to
  `index.html`. With `--smoke` the window stays off the screen, the code waits
  for the page to mount, clicks **Say hello**, prints what the page shows, and
  exits.

## Build and run

```bash
# Make the site first.
dotnet publish MaterialFileApp/MaterialFileApp.cs -c Release -o MaterialFileApp/out

cd spike/winforms-razor
dotnet build
dotnet run                       # opens the window and stays open
dotnet run -- --smoke            # prints what the page rendered, then exits
```

## What the smoke line proves

```
smoke: page reports {"title":"MaterialFileApp","heading":"Hello from a file-based app.","fields":1,"greeting":"Hello, stranger."}
```

That line means the WebView2 control loaded the published folder over the
virtual host, the .wasm module started, the Razor page mounted its controls, and
a button click reached the C# handler.

## Notes

- **Virtual host, not `file://`.** A browser script cannot fetch or
  stream-compile a `.wasm` file from `file://`. The virtual host gives the page
  a normal `https` origin and serves `.wasm` as `application/wasm`.
- **The console window.** The project uses `OutputType` `Exe` so `--smoke` can
  print to the terminal. For a real app, use `WinExe` and copy
  `MaterialFileApp/out` beside the program, or embed the files as resources.
- **Same pattern for the other apps.** `MaterialAotRazorSite/out-real` or a
  site from `dotnet new matcontrols` works the same way: point the mapping at
  that folder and navigate to its `index.html`. `spike/photino-razor` and
  `spike/tauri-razor` show the same site in other desktop shells.
- **Not a native WinForms UI.** The window controls (title bar, resize) are
  WinForms. The page inside is HTML drawn by WebView2. To call WinForms code
  from the page, use `web.CoreWebView2.WebMessageReceived` with
  `window.chrome.webview.postMessage` in the page.
