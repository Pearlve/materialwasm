#!/usr/bin/env bash
# The site whose controls come from a package. It is a new app from the
# mataotdll template, with the page that names every control, so the template and
# this site cannot drift apart.
set -e

ROOT="H:/Github/netwasm"
SPIKE="$ROOT/spike/razor-dll"
DOTNET=dotnet
BASE_VERSION=$($DOTNET msbuild "$ROOT/MaterialAOTWasm.Controls/MaterialAOTWasm.Controls.csproj" -getProperty:Version -nologo)

# A version of this run. The package cache keeps one entry for each version, so
# a new version never gets an old DLL, and nothing in the cache is deleted.
VERSION="$BASE_VERSION-local.$(date +%s)$RANDOM"

rm -rf "$SPIKE/feed" "$SPIKE/App"
mkdir -p "$SPIKE/feed"

# The pack reads its release notes from a section of the changelog that carries
# the version. A test build has a version of its own, so it gets notes of its own.
NOTES="$SPIKE/changelog.local.md"
printf '## %s\n\nA local test build of the controls package.\n' "$VERSION" > "$NOTES"

# Every package of this repo that the app takes, at one version of this run.
# A version of its own keeps the cache of this machine out of it, so the pass and
# the controls are always the ones this tree makes now.
echo "pack: the controls ($VERSION)"
for project in MaterialAOTWasm.Base/MaterialAOTWasm.Base.csproj \
               MaterialAOTWasm.Web/MaterialAOTWasm.Web.csproj \
               MaterialAOTWasm.Controls/MaterialAOTWasm.Controls.csproj; do
  $DOTNET pack "$ROOT/$project" -c Release --nologo -v:q \
    -o "$SPIKE/feed" \
    -p:Version="$VERSION" \
    -p:ChangeLogFile="$NOTES"
done

echo "pack: the template"
$DOTNET pack "$ROOT/MaterialAOTWasm.Templates/MaterialAOTWasm.Templates.csproj" -c Release --nologo -v:q \
  -o "$SPIKE/feed" \
  -p:Version="$VERSION" \
  -p:ChangeLogFile="$NOTES"

# A version of this run also keeps the template folder of this machine clear of
# an older copy of the same file.
TEMPLATE="$SPIKE/feed/MaterialAOTWasm.Templates.$VERSION.nupkg"

# The template is installed from a folder of its own, and the uninstall at the
# end names that same folder. So this run removes the copy it made, and a copy
# of this template that you installed yourself stays as it is.
THIS_TEMPLATE="$SPIKE/template/content/templates/mataotdll"
# The whole package is unpacked, because a pattern over `*` skips the hidden
# .template.config folder.
rm -rf "$SPIKE/template"
unzip -q "$TEMPLATE" -d "$SPIKE/template"

$DOTNET new install "$THIS_TEMPLATE" > /dev/null
trap '$DOTNET new uninstall "$THIS_TEMPLATE" > /dev/null 2>&1 || true' EXIT

echo "new: the app"
$DOTNET new mataotdll -n RazorDllApp -o "$SPIKE/App" > /dev/null

# The page that names every control. A build then proves that all of them link
# from the DLL, not only the ones a small page shows.
cp "$SPIKE/all-controls.razor" "$SPIKE/App/App.razor"

# The package of this run comes from the feed beside it.
sed -i "s|<clear />|<clear />\n    <add key=\"local\" value=\"$(cygpath -m "$SPIKE/feed")\" />|" "$SPIKE/App/nuget.config"
sed -i "s|Version=\"$BASE_VERSION\"|Version=\"$VERSION\"|g" "$SPIKE/App/RazorDllApp.csproj"

# The publish the template gives, with the emscripten values.
echo "publish: the site"
cd "$SPIKE/App"
bash publish.sh

ls -l "$SPIKE/App/out/RazorDllApp.wasm"
