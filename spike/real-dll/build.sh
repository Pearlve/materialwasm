#!/usr/bin/env bash
# Builds the real-DLL spike: the real Microsoft.AspNetCore.Components assembly,
# our renderer, one wasm module, no Mono.
#   bash spike/real-dll/build.sh
set -euo pipefail
here="$(cd "$(dirname "$0")" && pwd)"
cd "$here/App"

emscripten_major="${MATERIAL_EMSCRIPTEN_MAJOR:-3.1.56}"
emscripten_version="${MATERIAL_EMSCRIPTEN_VERSION:-10.0.16}"

dotnet_root="$(cd "$(dirname "$(command -v dotnet)")" && pwd)"
packs="$dotnet_root/packs"

case "$(uname -s)" in
  MINGW* | MSYS* | CYGWIN*) rid="win-x64" ;;
  Darwin) rid="osx-$(uname -m | sed 's/x86_64/x64/')" ;;
  *) rid="linux-$(uname -m | sed 's/aarch64/arm64/;s/x86_64/x64/')" ;;
esac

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

rm -rf obj bin out

dom_js="$here/../../MaterialAOTWasm/Dom/dom.js"

echo "emscripten: $DOTNET_EMSCRIPTEN_LLVM_ROOT (version $emscripten_major from $sdk_root)"
dotnet publish -c Release -o out -p:EmscriptenSdkToolsPath="$sdk_tools/" -p:MaterialDomJs="$dom_js" > build.log 2>&1 || {
  tail -30 build.log
  echo "publish failed" >&2
  exit 1
}

ls -l out/index.html out/realdll.js out/realdll.wasm
