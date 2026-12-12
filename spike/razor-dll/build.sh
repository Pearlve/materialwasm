#!/usr/bin/env bash
# The controls as one package, then a site that uses that package.
set -e

ROOT="H:/Github/netwasm"
SPIKE="$ROOT/spike/razor-dll"
DOTNET=dotnet
BASE_VERSION=$($DOTNET msbuild "$ROOT/MaterialAOTWasm.Controls/MaterialAOTWasm.Controls.csproj" -getProperty:Version -nologo)

# A version of this run. The package cache keeps one entry for each version, so
# a new version never gets an old DLL, and nothing in the cache is deleted.
VERSION="$BASE_VERSION-local.$(date +%s)$RANDOM"

rm -rf "$SPIKE/feed" "$SPIKE/App/out" "$SPIKE/App/obj" "$SPIKE/App/bin"
mkdir -p "$SPIKE/feed"

# The pack reads its release notes from a section of the changelog that carries
# the version. A test build has a version of its own, so it gets notes of its own.
NOTES="$SPIKE/changelog.local.md"
printf '## %s\n\nA local test build of the controls package.\n' "$VERSION" > "$NOTES"

# 1. The package: every control as one DLL, plus the copy the pass reads.
echo "pack: the controls ($VERSION)"
$DOTNET pack "$ROOT/MaterialAOTWasm.Controls/MaterialAOTWasm.Controls.csproj" -c Release --nologo -v:q \
  -o "$SPIKE/feed" \
  -p:Version="$VERSION" \
  -p:ChangeLogFile="$NOTES"

# 2. The site. Nothing here is special to the DLL: the app adds the package and
#    publishes, and the package points the pass at its real-types copy.
echo "publish: the site"
$DOTNET publish "$SPIKE/App/RazorDllApp.csproj" -c Release --nologo -v:q \
  -p:MaterialControlsVersion="$VERSION" \
  -o "$SPIKE/App/out"

ls -l "$SPIKE/App/out/razordll.wasm"
