#!/usr/bin/env bash
# Builds the ahead-of-time demo. Run from the repo root or from this folder:
#   bash spike/demo-aot/build.sh
# The publish exits non-zero when it fails, so a caller can trust the code.
set -euo pipefail
cd "$(dirname "$0")"

# Emscripten ships inside the .NET SDK, in the packs that the wasm-tools
# workload installs. Find them instead of writing a path that only fits one
# machine. An exported value always wins.
dotnet_root="$(cd "$(dirname "$(command -v dotnet)")" && pwd)"
packs="$dotnet_root/packs"

# A glob that matches nothing makes ls fail, and set -e would stop the script
# with a bare exit code. Each lookup below ends with "|| true" for that reason.
tools_of() {  # $1 = pack folder; prints the newest <version>/tools inside it
  local versions
  versions="$(ls "$1" 2>/dev/null | sort -V | tail -1 || true)"
  echo "$1/$versions/tools"
}

sdk_pack="$(ls -d "$packs"/Microsoft.NET.Runtime.Emscripten.3.1.56.Sdk.* 2>/dev/null | head -1 || true)"
if [ -z "$sdk_pack" ]; then
  sdk_pack="$(ls -d "$packs"/Microsoft.NET.Runtime.Emscripten.*.Sdk.* 2>/dev/null | sort -V | tail -1 || true)"
fi
if [ -z "$sdk_pack" ]; then
  echo "Emscripten not found in $packs." >&2
  echo "Run: dotnet workload install wasm-tools" >&2
  exit 1
fi

sdk_tools="$(tools_of "$sdk_pack")"
node_tools="$(tools_of "${sdk_pack/.Sdk./.Node.}")/bin"
cache_tools="$(tools_of "${sdk_pack/.Sdk./.Cache.}")/emscripten/cache"

node_bin="$node_tools/node"
[ -f "$node_bin" ] || node_bin="$node_tools/node.exe"

export DOTNET_EMSCRIPTEN_LLVM_ROOT="${DOTNET_EMSCRIPTEN_LLVM_ROOT:-$sdk_tools/bin}"
export DOTNET_EMSCRIPTEN_BINARYEN_ROOT="${DOTNET_EMSCRIPTEN_BINARYEN_ROOT:-$sdk_tools}"
export DOTNET_EMSCRIPTEN_NODE_JS="${DOTNET_EMSCRIPTEN_NODE_JS:-$node_bin}"
export EM_CACHE="${EM_CACHE:-$cache_tools}"

# obj holds the link inputs. Without this the JS glue is not relinked.
rm -rf obj bin

echo "emscripten: $DOTNET_EMSCRIPTEN_LLVM_ROOT (from $sdk_pack)"
# The ILCompiler targets look for EMSDK or EmscriptenSdkToolsPath. Point them at
# the pack we found, so the build also works on a machine without emsdk.
dotnet publish -c Release -o out -p:EmscriptenSdkToolsPath="$sdk_tools/" > build.log 2>&1 || {
  tail -20 build.log
  echo "publish failed" >&2
  exit 1
}

cp wwwroot/index.html out/index.html
cp wwwroot/material.css out/material.css
ls -l out/index.html out/MaterialSite.js out/MaterialSite.wasm out/material.css
