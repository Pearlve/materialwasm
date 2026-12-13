#!/usr/bin/env bash
# The site whose controls come from a package. It is a new app from the
# matcontrols template, with the page that names every control, so the template
# and this site cannot drift apart.
set -e

ROOT="H:/Github/netwasm"
SPIKE="$ROOT/spike/razor-dll"
BASE_VERSION=$(dotnet msbuild "$ROOT/MaterialAOTWasm.Controls/MaterialAOTWasm.Controls.csproj" -getProperty:Version -nologo)

# A version of this run. The package cache keeps one entry for each version, so a
# new version never gets an old DLL, and nothing in the cache is deleted.
VERSION="$BASE_VERSION-local.$(date +%s)$RANDOM"

rm -rf "$SPIKE/feed" "$SPIKE/App" "$SPIKE/template"

# The pack reads release notes from a changelog section that carries the version,
# and a test build has a version of its own.
NOTES="$SPIKE/changelog.local.md"
printf '## %s\n\nA local test build of the controls package.\n' "$VERSION" > "$NOTES"

# Every package the app takes, at one version of this run. The version keeps the
# cache of this machine out of it, so the pass and the controls are always the
# ones this tree makes now. `-o` makes the feed folder.
echo "pack: the four packages ($VERSION)"
for project in MaterialAOTWasm.Base MaterialAOTWasm.Web MaterialAOTWasm.Controls MaterialAOTWasm.Controls.Template; do
  dotnet pack "$ROOT/$project/$project.csproj" -c Release --nologo -v:q \
    -o "$SPIKE/feed" -p:Version="$VERSION" -p:ChangeLogFile="$NOTES"
done

# The template is installed from an unpacked copy of its own, and the uninstall at
# the end names that same folder. So this run removes the copy it made, and a copy
# you installed yourself stays. The whole package is unpacked, because a pattern
# over `*` skips the hidden .template.config folder.
TPL="$SPIKE/template/content/templates/matcontrols"
unzip -q "$SPIKE/feed/MaterialAOTWasm.Controls.Template.$VERSION.nupkg" -d "$SPIKE/template"
dotnet new install "$TPL" > /dev/null
trap 'dotnet new uninstall "$TPL" > /dev/null 2>&1 || true' EXIT

echo "new: the app"
dotnet new matcontrols -n RazorDllApp -o "$SPIKE/App" > /dev/null

# The same page the razor site shows: the app bar, the drawer, the hero, a
# section for each family of controls and the footer. A build then proves that
# every control links from the DLL.
cp "$ROOT/MaterialAotRazorSite/Site.razor" "$SPIKE/App/App.razor"
cp -r "$ROOT/MaterialAotRazorSite/Sections" "$SPIKE/App/Sections"
echo '@using RazorDllApp.Sections' >> "$SPIKE/App/_Imports.razor"
# The page has an Icons of its own and writes the theme as MaterialWasm.X, so
# the import that the template adds for Env would give Icons two meanings.
sed -i '/^@using MaterialWasm$/d' "$SPIKE/App/_Imports.razor"

# The app takes the package of this run from the feed beside it.
sed -i "s|<clear />|<clear />\n    <add key=\"local\" value=\"$(cygpath -m "$SPIKE/feed")\" />|" "$SPIKE/App/nuget.config"
sed -i -E "s|(Include=\"MaterialAOTWasm\.Controls\" Version=\")[^\"]+\"|\1$VERSION\"|" "$SPIKE/App/RazorDllApp.csproj"

echo "publish: the site"
cd "$SPIKE/App"
bash publish.sh

ls -l out/*.wasm
