# Changelog

Every package takes its release notes from the section below whose heading is
the version in `Directory.Build.props`. To make a release, change the version
there and add its section here.

Earlier versions are on nuget.org:
https://www.nuget.org/packages/MaterialWasm

## Unreleased

Events that a page could not hear before. Each one is a chainable `On*` call
that returns the control, and its handler gets the value it needs.

- `TreeView` and `TreeItem` report `OnToggle`, `OnSelect` and `OnActivate`.
- `Table` reports `OnSort`, and `DataGrid` reports `OnPage` and `OnSearch`.
- `TextField` and `TextArea` report `OnFocus`, `OnBlur` and `OnEnter`.
- `Slider` and `RangeSlider` report `OnChange` when the user lets go.
- `Accordion` and `ExpansionCard` report `OnToggle`.
- `Wizard` reports `OnStep`, `OnBack` and `OnCancel`.
- `Carousel` reports `OnChange`, and `Calendar` reports `OnMonthChange`.
- `NavigationRail`, `NavigationBar` and `ResponsiveNav` report `OnSelect`.
- `Menu`, `ContextMenu`, `Popover` and `CommandPalette` report `OnOpen` and `OnClose`.
- `Snackbar` and `ToastQueue` report `OnDismiss`.
- `FileField` reports `OnFiles` with the name, size and type of each file.
- `DataGrid` shows the rows on screen and the total in its footer, as in
  `1–10 of 137 rows`, and lets the user pick the rows per page with
  `PageSizes` and `OnPageSize`. `Total` and `RowsPerPage` came with it.
- `DomNode` has `OnKeyDown(key, handler)`.

## 0.2.2

Material 3 components in C#, with small, normal and large sizes on every control,
light and dark themes with five accents, and a demo site at
https://pearlve.github.io/materialwasm/.

- A signal binding ties itself to the node it writes to, and stops when that node is removed.
- A computed value made on a node is disposed with the node, so the signals drop it.
- `ForEach` keeps a keyed list, so a filter or a sort moves only the rows that changed.
- `CommandPalette.Remove()` takes the palette's dialog off the page and frees its handlers.
- `MaterialAOTWasm.Templates` carries these notes too.
