// The control enums a page may name. The pass compiles a page against these,
// and the app compiles the same names against the real enums in
// MaterialAOTWasm.Base. Nothing here ships to the browser.

namespace MaterialWasm;

public enum ButtonVariant
{
    Filled,
    Tonal,
    Outlined,
    Text,
    Elevated,
}

public enum IconButtonVariant
{
    Standard,
    Filled,
    Tonal,
    Outlined,
}

public enum CardVariant
{
    Elevated,
    Filled,
    Outlined,
}

public enum StatTone
{
    Neutral,
    Positive,
    Negative,
}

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

public enum AlertSeverity
{
    Info,
    Success,
    Warning,
    Error,
}

public enum SkeletonShape
{
    Text,
    Circle,
    Rect,
}

public enum SheetSide
{
    End,
    Start,
}

public enum FieldVariant
{
    Outlined,
    Filled,
}

public enum PaperVariant
{
    Elevated,
    Filled,
    Outlined,
}

public enum StackDirection
{
    Vertical,
    Horizontal,
}

public enum Breakpoint
{
    Small = 600,
    Medium = 905,
    Large = 1240,
}

public enum Justify
{
    FlexStart,
    Center,
    FlexEnd,
    SpaceBetween,
    SpaceAround,
    SpaceEvenly,
}

public enum ChartVariant
{
    Line,
    Bar,
    Area,
    Scatter,
    Donut,
}

public enum VisibilityMode
{
    Above,
    Below,
}

public enum ImageFit
{
    Cover,
    Contain,
}

public enum ImageRadius
{
    None,
    Small,
    Normal,
    Large,
    Circle,
}

public enum ImageLoading
{
    Lazy,
    Eager,
}

public enum OverlayPlacement
{
    Center,
    Top,
    Bottom,
    Start,
    End,
}

public enum ButtonType
{
    Button,
    Submit,
}

public enum TabPosition
{
    Top,
    Bottom,
    Start,
    End,
}

public enum TextFieldType
{
    Text,
    Email,
    Password,
    Number,
    Search,
    Tel,
    Url,
    Date,
    Time,
    Month,
    Week,
    DateTimeLocal,
    Color,
}
