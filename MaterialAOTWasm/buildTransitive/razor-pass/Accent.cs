// The theme names a page may call. The pass compiles a page against these, and
// the app compiles the same calls against the real MaterialTheme in
// MaterialAOTWasm.Base. Nothing here ships to the browser.

using System;

namespace MaterialWasm;

public enum Accent
{
    Violet,
    Blue,
    Green,
    Orange,
    Rose,
    Teal,
    Indigo,
    Lime,
}
