#!/usr/bin/env bash
# Builds the ahead-of-time demo. Run from Git Bash: bash spike/demo-aot/build.sh
set -o pipefail
cd "$(dirname "$0")"

export DOTNET_EMSCRIPTEN_LLVM_ROOT="C:/Program Files/dotnet/packs/Microsoft.NET.Runtime.Emscripten.3.1.56.Sdk.win-x64/10.0.16/tools/bin"
export DOTNET_EMSCRIPTEN_NODE_JS="C:/Program Files/dotnet/packs/Microsoft.NET.Runtime.Emscripten.3.1.56.Node.win-x64/10.0.16/tools/bin/node.exe"
export DOTNET_EMSCRIPTEN_BINARYEN_ROOT="C:/Program Files/dotnet/packs/Microsoft.NET.Runtime.Emscripten.3.1.56.Sdk.win-x64/10.0.16/tools"
export EM_CACHE="C:/Program Files/dotnet/packs/Microsoft.NET.Runtime.Emscripten.3.1.56.Cache.win-x64/10.0.16/tools/emscripten/cache"

# obj holds the link inputs. Without this the JS glue is not relinked.
rm -rf obj bin

dotnet publish -c Release -o out > build.log 2>&1
echo "publish exit: $?"
tail -5 build.log

cp wwwroot/index.html out/index.html
cp wwwroot/material.css out/material.css
ls -l out/index.html out/MaterialSite.js out/MaterialSite.wasm out/material.css
