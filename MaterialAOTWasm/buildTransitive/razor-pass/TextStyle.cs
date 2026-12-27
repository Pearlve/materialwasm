// The control enums a page may name. The pass compiles a page against these,
// and the app compiles the same names against the real enums in
// MaterialAOTWasm.Base. Nothing here ships to the browser.

namespace MaterialWasm;

public enum TextStyle
{
    Body,
    Display,
    Headline,
    TitleLarge,
    Title,
    Lead,
    Label,
    Small,
    Caption,
}
