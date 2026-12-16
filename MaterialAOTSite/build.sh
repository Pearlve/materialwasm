#!/usr/bin/env bash
# Builds the ahead-of-time page. Run from the repo root or from this folder:
#   bash MaterialAOTSite/build.sh
# The publish exits non-zero when it fails, so a caller can trust the code.
set -euo pipefail
cd "$(dirname "$0")"

# The NativeAOT-LLVM packages are built for Emscripten 3.1.56. A newer
# Emscripten links glue that reads the module memory before it exists, and the
# page then stops at start-up with "Cannot read properties of undefined
# (reading 'buffer')". So the tools are pinned here, and a machine whose SDK
# ships a newer set gets the pinned ones from NuGet.
emscripten_major="${MATERIAL_EMSCRIPTEN_MAJOR:-3.1.56}"
emscripten_version="${MATERIAL_EMSCRIPTEN_VERSION:-10.0.16}"

dotnet_root="$(cd "$(dirname "$(command -v dotnet)")" && pwd)"
packs="$dotnet_root/packs"

case "$(uname -s)" in
  MINGW* | MSYS* | CYGWIN*) rid="win-x64" ;;
  Darwin) rid="osx-$(uname -m | sed 's/x86_64/x64/')" ;;
  *) rid="linux-$(uname -m | sed 's/aarch64/arm64/;s/x86_64/x64/')" ;;
esac

# Prints the newest <version> folder of one Emscripten pack, or nothing.
pack_root() {  # $1 = Sdk, Node or Cache
  local base="$packs/Microsoft.NET.Runtime.Emscripten.$emscripten_major.$1.$rid"
  local newest
  newest="$(ls "$base" 2>/dev/null | sort -V | tail -1 || true)"
  if [ -n "$newest" ]; then echo "$base/$newest"; fi
}

sdk_root="$(pack_root Sdk)"
node_root="$(pack_root Node)"
cache_root="$(pack_root Cache)"

if [ -z "$sdk_root" ] || [ -z "$node_root" ] || [ -z "$cache_root" ]; then
  echo "Emscripten $emscripten_major is not in $packs, so it is restored from NuGet."
  packages_root="$(dotnet nuget locals global-packages --list | sed 's/^[^:]*: //')"
  packages_root="${packages_root%/}"
  # Git Bash on Windows prints a Windows path, which bash cannot test as it is.
  if command -v cygpath > /dev/null; then packages_root="$(cygpath -u "$packages_root")"; fi
  tmp="$(mktemp -d)"
  cat > "$tmp/emsdk.csproj" <<EOF
<Project Sdk="Microsoft.NET.Sdk">
  <PropertyGroup>
    <TargetFramework>net10.0</TargetFramework>
    <EnableDefaultItems>false</EnableDefaultItems>
  </PropertyGroup>
  <ItemGroup>
    <PackageReference Include="Microsoft.NET.Runtime.Emscripten.$emscripten_major.Sdk.$rid" Version="$emscripten_version" ExcludeAssets="all" />
    <PackageReference Include="Microsoft.NET.Runtime.Emscripten.$emscripten_major.Node.$rid" Version="$emscripten_version" ExcludeAssets="all" />
    <PackageReference Include="Microsoft.NET.Runtime.Emscripten.$emscripten_major.Cache.$rid" Version="$emscripten_version" ExcludeAssets="all" />
  </ItemGroup>
</Project>
EOF
  dotnet restore "$tmp/emsdk.csproj" --source https://api.nuget.org/v3/index.json > /dev/null
  rm -rf "$tmp"

  sdk_root="$packages_root/microsoft.net.runtime.emscripten.$emscripten_major.sdk.$rid/$emscripten_version"
  node_root="$packages_root/microsoft.net.runtime.emscripten.$emscripten_major.node.$rid/$emscripten_version"
  cache_root="$packages_root/microsoft.net.runtime.emscripten.$emscripten_major.cache.$rid/$emscripten_version"
fi

sdk_tools="$sdk_root/tools"
node_tools="$node_root/tools/bin"
cache_tools="$cache_root/tools/emscripten/cache"

for dir in "$sdk_tools" "$node_tools" "$cache_tools"; do
  if [ ! -d "$dir" ]; then
    echo "Emscripten $emscripten_major is incomplete: $dir is missing." >&2
    exit 1
  fi
done

node_bin="$node_tools/node"
[ -f "$node_bin" ] || node_bin="$node_tools/node.exe"

export DOTNET_EMSCRIPTEN_LLVM_ROOT="${DOTNET_EMSCRIPTEN_LLVM_ROOT:-$sdk_tools/bin}"
export DOTNET_EMSCRIPTEN_BINARYEN_ROOT="${DOTNET_EMSCRIPTEN_BINARYEN_ROOT:-$sdk_tools}"
export DOTNET_EMSCRIPTEN_NODE_JS="${DOTNET_EMSCRIPTEN_NODE_JS:-$node_bin}"
export EM_CACHE="${EM_CACHE:-$cache_tools}"

# obj holds the link inputs. Without this the JS glue is not relinked.
rm -rf obj bin

echo "emscripten: $DOTNET_EMSCRIPTEN_LLVM_ROOT (version $emscripten_major from $sdk_root)"
# The ILCompiler targets look for EMSDK or EmscriptenSdkToolsPath. Point them at
# the pinned pack, so the build also works on a machine without emsdk.
dotnet publish -c Release -o out -p:EmscriptenSdkToolsPath="$sdk_tools/" > build.log 2>&1 || {
  tail -20 build.log
  echo "publish failed" >&2
  exit 1
}

# Stamp the page with the build time, so the glue and the module are asked for
# with a new query string and a browser cache cannot serve an old module. The
# publish copies index.html with PreserveNewest, so the copy in out/ can be
# older than the source: write the page fresh from the source each time.
# The page also carries the mode. Env.Mode reads it, so a local build says
# development and a deploy that sets MATERIAL_ENV=production says production.
environment="${MATERIAL_ENV:-development}"
base="${MATERIAL_BASE:-/}"
case "$base" in
  /|/*/) ;;
  *) echo "MATERIAL_BASE must start and end with /" >&2; exit 1 ;;
esac
stamp="$(date +%Y%m%d%H%M%S)"
sed -e "s|__MATERIAL_BUILD__|$stamp|g" -e "s|__MATERIAL_ENV__|$environment|g" -e "s|__MATERIAL_BASE__|$base|g" index.html > out/index.html
grep -q "$stamp" out/index.html || {
  echo "the build stamp is missing from out/index.html" >&2
  exit 1
}
if grep -q "__MATERIAL_ENV__\|__MATERIAL_BASE__" out/index.html; then
  echo "the mode or base is missing from out/index.html" >&2
  exit 1
fi
echo "mode: $environment"

# Each page has its own URL path, such as /components/button. Copy the stamped
# page into each route folder, so a shared link loads on a static host.
ids="$(grep -oE 'new Entry\("[a-z0-9-]+"' Site/Catalog.cs | sed -E 's/^new Entry\("([^"]+)"$/\1/' | sort -u)"
if [ -z "$ids" ]; then
  echo "no control ids found in Site/Catalog.cs" >&2
  exit 1
fi
for page in overview components forms data theming; do
  mkdir -p "out/$page"
  cp out/index.html "out/$page/index.html"
done
for id in $ids; do
  mkdir -p "out/components/$id"
  cp out/index.html "out/components/$id/index.html"
done

ls -l out/index.html out/MaterialAOTSite.js out/MaterialAOTSite.wasm out/material.css
