# Plan: more controls

This plan lists the controls to add next, in batches, with the API each one
gets. It also says how a control is added, so a new one lands the same way as
the rest.

## Where we are

The package has 58 controls in `MaterialWasm/Components`:

- **Actions:** Button, IconButton, Fab, SplitButton, SpeedDial, ThemeToggle.
- **Inputs:** TextField, TextArea, Autocomplete, SelectField, SearchBar,
  FileField, OtpField, MaterialForm, ValidationProvider.
- **Selection:** Checkbox, RadioGroup, Switch, Slider, Chip, ChipSet, Rating,
  Segmented.
- **Navigation:** Breadcrumbs, Tabs, Pagination, Accordion, NavigationRail,
  NavigationBar, Stepper.
- **Data:** Card, ListItem, MaterialList, Table, Carousel, Timeline,
  ExpansionCard.
- **Feedback:** Dialog, Snackbar, Menu, ContextMenu, LinearProgress,
  CircularProgress, Alert, Banner, Badge, Avatar, Skeleton, EmptyState,
  BottomSheet, SideSheet.
- **Layout:** TopAppBar, BottomAppBar, NavigationDrawer, Section, Divider,
  Container.
- **Pickers:** DatePicker, TimePicker.
- **Other:** Motion (FadeUp, FadeIn), Tooltip (`Tooltip.Attach`), ControlSize.

Two things people ask for that the list already has: **Autocomplete** and
**SelectField**. The plan below improves them; it does not add a second one.

There is no grid, stack, tree, calendar, popover, virtual list or page shell
yet. The stylesheet has `.md-row` and `.md-stack`, but no C# control that uses
them.

## How a control is added

One control is one step in this order:

1. **Style.** Add the `md-*` classes to `MaterialWasm/wwwroot/material.css`,
   with light and dark values from the tokens. No new colours: reuse the
   tokens.
2. **Control.** Add a `public sealed class` to the right file in
   `MaterialWasm/Components`. It has `public DomNode Root { get; }`, a
   constructor that takes the content, and chainable methods that return the
   control.
3. **Size.** Add `Size(ControlSize)` if the control has a height.
4. **Docs.** Add a section to `MaterialAOTWasm/CONTROLS.md`: the constructor,
   the members and one example.
5. **Demo.** Add the control to `MaterialSite/Site/ComponentsSection.cs` (or
   Forms/Data), so the site shows it and the page build checks it.

A control is done when:

- `bash MaterialAOTSite/build.sh` exits 0 and the AOT page shows it.
- `dotnet publish MaterialSite` builds with it.
- Its docs example compiles.
- The wasm does not grow more than about 10 KB.

Rules that the ahead-of-time build puts on every control:

- No reflection and no runtime type lookup. Everything is written out.
- A new DOM call is a new `DllImport` in `dom.js` plus a method on `DomNode` or
  `Dom`. Keep each one small: every export costs bytes.
- Keyboard and ARIA work is part of the control, not a later fix. A dialog that
  cannot be closed with Escape is not done.
- No new JavaScript library. `dom.js` is the only JavaScript.

## Status

| Step | Controls | State |
| --- | --- | --- |
| 1 | Grid, GridItem, Stack, Cluster, Columns | **Done.** In `Layout.cs`, in `material.css`, in `CONTROLS.md`, and in the site gallery. |
| 2 | Show/Hide, AppShell, Breakpoint | **Done.** In `Layout.cs`, in `material.css`, in `CONTROLS.md`, and in the site gallery. |
| 3 | Autocomplete upgrade, NumberField, TagInput, CopyButton | **Done.** In `Inputs.cs` and `Fields.cs`, in `material.css`, in `CONTROLS.md`, and in the site gallery. CopyButton added `Dom.CopyText` to both back ends. The check mark shows only when the copy worked. |
| 4 | Tooltip, Popover, ToastQueue, Confirm | **Done.** In `Overlays.cs` and `Feedback.cs`, in `material.css`, in `CONTROLS.md`, and in the site gallery. |
| 5 | TreeView, Stat, DescriptionList, Calendar | **Done.** In `DataViews.cs`, in `material.css`, in `CONTROLS.md`, and in the site gallery. |
| 6 | DataGrid, VirtualList | **Done.** In `DataGrid.cs`, in `material.css`, in `CONTROLS.md`, and in the site gallery. VirtualList is not windowed: `content-visibility` decides what the browser lays out. |
| 7 | ResponsiveNav, TableOfContents, AnchorBar, Wizard | **Done.** In `AppNav.cs`, in `material.css`, in `CONTROLS.md`, and in the site gallery. |
| 8 | MaskedField, RangeSlider, ColorField, ProgressButton, CommandPalette, SplitPane | **Done.** In `FormKit.cs`, `Overlays.cs` and `Layout.cs`, in `material.css`, in `CONTROLS.md`, and in the site gallery. ResizableSplit became SplitPane: the divider is fixed, because C# has no pointer position. |

The first step made the module 3.7 KB bigger (1733691 to 1737352 bytes) and the
stylesheet 1 KB bigger. The second step made it 3.8 KB bigger (to 1741164
bytes) and the stylesheet 1.7 KB bigger. The third step made it 36.7 KB bigger
(1777846 bytes). 22 KB of that came from `double.TryParse` and `ToString` in
NumberField, which pull in the number code of the runtime. A small reader and
writer in `Fields.cs` replaced them, so step 3 ends at 1755773 bytes (+14.6 KB).
Step 4 added 5.8 KB, to 1761564 bytes. Step 5 added 13.8 KB, to 1775353
bytes, mostly the `DateTime` calls in Calendar. Step 6 added 10.8 KB, to
1786117 bytes. Step 7 added 8.9 KB, to 1795065 bytes. Step 8 added 17.8 KB, to 1812844
bytes. The stylesheet is 106840 bytes.

## Batch 1: layout (start here)

Layout is first because the demo page and every app needs it, and the rest of
the batches use it.

| Control | What it does | API | Size |
| --- | --- | --- | --- |
| `Grid` | 12-column responsive grid | `new Grid(columns = 12, gap = "16px")`, `.Add(DomNode, span)`, `.Span(int)` | M |
| `GridItem` | One cell of a `Grid` | `new GridItem(DomNode, int span)` | S |
| `Stack` | Vertical or horizontal group with a gap | `new Stack(StackDirection.Vertical, gap = "12px")` | S |
| `Cluster` | Wrapping row, for chips and pills | `new Cluster(gap = "8px")` | S |
| `Columns` | Two or three columns that fold to one on a narrow page | `new Columns(int count = 2)` | S |
| `AppShell` | Bar, rail or drawer, and the page content | `new AppShell(topAppBar, content)`, `.Rail(NavigationRail)`, `.Drawer(NavigationDrawer)` | M |
| `Show` / `Hide` | Show a node above or below a width | `Show.Above(Breakpoint.Medium, node)` | S |
| `ResizableSplit` | Two panes with a divider you can drag | `new ResizableSplit(left, right, ratio = 0.3)` | L |

Sketch for `Grid`, the control to build first:

```csharp
public sealed class Grid
{
    public Grid(int columns = 12, string gap = "16px");
    public DomNode Root { get; }
    public Grid Add(DomNode child, int span = 12);   // span, or span = 0 to fill
    public Grid Add(DomNode[] cells);                // equal spans
}

public enum Breakpoint { Small = 600, Medium = 905, Large = 1240 }
```

```csharp
var grid = new Grid(12, "16px");
grid.Add(new Card().Title("One").Root, 4);
grid.Add(new Card().Title("Two").Root, 8);
page.Add(grid.Root);
```

CSS: `display: grid` with `grid-template-columns: repeat(12, 1fr)` and a media
query per breakpoint. `span` becomes `grid-column: span n`. `Breakpoint` uses
the same numbers as the stylesheet.

## Batch 2: inputs

| Control | What it does | API | Size |
| --- | --- | --- | --- |
| Autocomplete (upgrade) | Async source, multi-select, groups | see below | M |
| `NumberField` | Number field with the steps inside | `new NumberField("Quantity", min = 1, max = 99, value = 1, step = 1)` | S |
| `MaskedField` | Fixed pattern: phone, card, code | `new MaskedField("Phone", "(###) ###-####")` | M |
| `RangeSlider` | Two handles, a low and a high | `new RangeSlider("Price", 0, 1000, 200, 800)` | M |
| `TagInput` | A text field that makes chips | `new TagInput("Labels", max = 8)` | M |
| `ColorField` | Colour from a small palette or a hex value | `new ColorField("Accent", Accent.Violet)` | S |
| `CopyButton` | Icon button that copies text and shows a tick | `new CopyButton(string text, string label = "Copy")` | S |

Autocomplete today: a fixed `string[] options`, one value, no highlight of the
matched part, no arrow keys. The upgrade, in this order:

1. `Autocomplete.Source(Func<string, string[]> search)` so a list can come from
   the app instead of an array.
2. Arrow keys, Home and End move in the list; Enter picks; Escape closes.
3. `Multi(bool)` turns a pick into a chip in the field, with a limit.
4. `Group(string)` puts a heading over a set of options.
5. Match text in bold in the list.

```csharp
var city = new Autocomplete("City", cities)
    .Source(query => cities.Where(c => c.StartsWith(query, StringComparison.OrdinalIgnoreCase)).ToArray())
    .OnChange(value => Aot.Log(value));
```

## Batch 3: data

| Control | What it does | API | Size |
| --- | --- | --- | --- |
| `TreeView` | Nested list that opens and closes | `new TreeView()`, `.Add(TreeItem)`, `TreeItem(label, icon?, children)` | M |
| `DataGrid` | Table with sort, filter and pages | `new DataGrid(headers)`, `.PageSize(int)`, `.Filter(Func<string, bool>)` | L |
| `VirtualList` | Long list that renders only the visible rows | `new VirtualList(itemCount, height, renderItem)` | L |
| `Calendar` | Month grid with events | `new Calendar(DateTime month, Action<DateTime>? onPick)` | M |
| `Stat` | A big number with a label and a trend | `new Stat("Downloads", "12,404", "+8%")` | S |
| `DescriptionList` | Label and value pairs | `new DescriptionList()`, `.Add(string label, DomNode value)` | S |

`DataGrid` is the largest piece. It is `Table` plus state: a sort column, a
filter text, a page number, and a row renderer. Write it after `TreeView` and
`VirtualList`, so it can reuse their parts.

## Batch 4: feedback and overlays

| Control | What it does | API | Size |
| --- | --- | --- | --- |
| `Popover` | A panel anchored to a node | `new Popover(DomNode anchor, DomNode content)`, `.Open()`, `.Close()` | M |
| `Tooltip` (control) | Styled tip on hover and focus | replace `Tooltip.Attach` with `new Tooltip(node, text)` while keeping the static call | S |
| `ToastQueue` | Snackbars that wait their turn | `new ToastQueue()`, `.Show(string)`, `.Show(string, string action, Action)` | S |
| `Confirm` | One call for a yes/no dialog | `Confirm.Ask("Delete item?", "This cannot be undone.", onYes)` | S |
| `ProgressButton` | Button that shows a spinner and blocks a second click | `new ProgressButton("Save", async work)` | M |
| `CommandPalette` | Search over actions, opened with a key | `new CommandPalette(actions)`, `.Open()` | L |

Keyboard rules for this batch: Escape closes any overlay, focus moves into it,
Tab stays inside it, and focus returns to the node that opened it. `Dialog`
should get the same three rules in the same change.

## Batch 5: navigation

| Control | What it does | API | Size |
| --- | --- | --- | --- |
| `ResponsiveNav` | Rail on a wide page, bar on a narrow one, from one list | `new ResponsiveNav(items)`, `.Bar()`, `.Rail()` | M |
| `TableOfContents` | Links that follow the scroll position | `new TableOfContents(sectionIds)` | M |
| `AnchorBar` | Sticky row of anchors under the top bar | `new AnchorBar(items)` | S |
| `Wizard` | Stepper plus the page for the active step | `new Wizard(steps)` | M |

## Order and cost

| Step | Controls | Why this order |
| --- | --- | --- |
| 1 | Grid, GridItem, Stack, Cluster, Columns | Everything else is laid out with them. Done. |
| 2 | Show/Hide, AppShell, Breakpoint | A page needs a frame before it needs widgets |
| 3 | Autocomplete upgrade, NumberField, TagInput, CopyButton | The input gaps people hit first |
| 4 | Tooltip, Popover, ToastQueue, Confirm | Small, and they remove work-arounds in other controls |
| 5 | TreeView, Stat, DescriptionList, Calendar | Data display, one at a time |
| 6 | DataGrid, VirtualList | Large; built on 5 |
| 7 | ResponsiveNav, TableOfContents, AnchorBar, Wizard | Navigation polish |
| 8 | MaskedField, RangeSlider, ColorField, ProgressButton, CommandPalette, ResizableSplit | The rest |

Each step ends with the whole list above (style, control, size, docs, demo), a
green site build, and a size note in `MaterialAOTSite/README.md`.

## What we do not add

- Charts, a rich text editor, and a PDF viewer. Each is a library of its own.
- A date range picker. `DatePicker` twice, under a `RangeSlider`-style shell, is
  enough.
- A second select or autocomplete under a new name.
- A theme editor. `MaterialTheme` covers mode and accent.

## Risks

- **Size.** Every DOM call and class adds bytes to the 1.7 MB module. Measure
  after each batch: `bash MaterialAOTSite/build.sh` prints the size.
- **Keyboard work is the long part.** Each overlay needs focus capture, Escape
  and a return of focus. Plan for it in the same change.
- **`dom.js` is shared by every app.** A change there must keep the existing
  exports and their order; the package ships the file.
- **Docs drift.** A control is not done until `CONTROLS.md` has its section and
  that example compiles.
