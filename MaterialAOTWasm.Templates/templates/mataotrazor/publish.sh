#!/usr/bin/env bash
# Publishes this app to WebAssembly. Run it in Git Bash on Windows, or in bash
# on Linux. The publish exits non-zero when it fails.
set -euo pipefail
cd "$(dirname "$0")"

# emscripten ships inside the .NET SDK, in the packs that the wasm-tools
# workload installs. Find them instead of writing a path for one machine.
dotnet_root="$(cd "$(dirname "$(command -v dotnet)")" && pwd)"
packs="$dotnet_root/packs"

# A glob that matches nothing makes ls fail, so each lookup ends with "|| true".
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

# emcc reads these four values from its config file. An exported value wins.
export DOTNET_EMSCRIPTEN_LLVM_ROOT="${DOTNET_EMSCRIPTEN_LLVM_ROOT:-$sdk_tools/bin}"
export DOTNET_EMSCRIPTEN_BINARYEN_ROOT="${DOTNET_EMSCRIPTEN_BINARYEN_ROOT:-$sdk_tools}"
export DOTNET_EMSCRIPTEN_NODE_JS="${DOTNET_EMSCRIPTEN_NODE_JS:-$node_bin}"
export EM_CACHE="${EM_CACHE:-$cache_tools}"

# Clear the old link inputs: the linker skips the JavaScript glue when only a
# .js file changed.
rm -rf obj bin out

dotnet publish -c Release -o out -p:EmscriptenSdkToolsPath="$sdk_tools/"
ls -l out/

echo
echo "Serve the page:  python serve.py   then open http://127.0.0.1:8123/"
