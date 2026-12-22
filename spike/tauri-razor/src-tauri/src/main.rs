// A desktop window that shows the razor controls this repository builds for a
// browser. Tauri embeds the published files and serves them from its own
// scheme, so the .wasm starts as it does on the web.
//
// Run it:  cargo run            (opening window, stays open)
// Beat it: cargo run -- --smoke (prints what the page rendered, then exits)

use std::thread;
use std::time::Duration;

/// The page calls this with what it holds, so a smoke run can prove that the
/// wasm started and drew the controls.
#[tauri::command]
fn report(fields: usize, numbers: usize, title: String) {
    println!("smoke: page holds {fields} fields and {numbers} number fields, title {title:?}");
}

fn main() {
    let smoke = std::env::args().any(|arg| arg == "--smoke");

    let app = tauri::Builder::default()
        .invoke_handler(tauri::generate_handler![report])
        .build(tauri::generate_context!())
        .expect("the shell did not start");

    if smoke {
        let handle = app.handle().clone();
        thread::spawn(move || {
            // The page starts its wasm after the window opens, so wait before
            // asking the document what it holds.
            thread::sleep(Duration::from_secs(12));

            if let Some(window) = tauri::Manager::get_webview_window(&handle, "main") {
                let probe = "window.__TAURI__.core.invoke('report', {
                    fields: document.querySelectorAll('.md-field').length,
                    numbers: document.querySelectorAll('.md-number').length,
                    title: document.title,
                }).catch((e) => console.error('report failed', e));";
                let _ = window.eval(probe);
                thread::sleep(Duration::from_secs(3));
                println!("smoke: url is {:?}", window.url().map(|u| u.to_string()).unwrap_or_default());
            } else {
                println!("smoke: the window is missing");
            }

            handle.exit(0);
        });
    }

    app.run(|_handle, _event| {});
}
