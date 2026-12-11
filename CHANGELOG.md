# Changelog

Every package takes its release notes from the section below whose heading is
the version in `Directory.Build.props`. To make a release, change the version
there and add its section here.

Earlier versions are on nuget.org:
https://www.nuget.org/packages/MaterialWasm

## 0.2.2

Material 3 components in C#, with small, normal and large sizes on every control,
light and dark themes with five accents, and a demo site at
https://pearlve.github.io/materialwasm/.

- A signal binding ties itself to the node it writes to, and stops when that node is removed.
- A computed value made on a node is disposed with the node, so the signals drop it.
- `ForEach` keeps a keyed list, so a filter or a sort moves only the rows that changed.
- `CommandPalette.Remove()` takes the palette's dialog off the page and frees its handlers.
- `MaterialAOTWasm.Templates` carries these notes too.
