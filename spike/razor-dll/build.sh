#!/usr/bin/env bash
# The controls as a DLL, then a site that uses that DLL and publishes one wasm.
set -e

ROOT="H:/Github/netwasm"
SPIKE="$ROOT/spike/razor-dll"
PASS="$SPIKE/Lib/pass"
APASS="$SPIKE/App/pass"
DOTNET=dotnet

rm -rf "$PASS" "$APASS" "$SPIKE/Lib/gen" "$SPIKE/Lib/bin" "$SPIKE/Lib/obj" \
       "$SPIKE/App/gen" "$SPIKE/App/out" "$SPIKE/App/obj" "$SPIKE/App/bin" "$SPIKE/App/work"

# 1. The control files, through the Razor pass: .razor to C#.
mkdir -p "$PASS/Components/Material"
cp -r "$ROOT/MaterialAOTWasm/buildTransitive/razor-pass/." "$PASS/"
# Every control, so the DLL holds the same set the library holds as source.
cp "$ROOT/MaterialAOTWasm.Web/Razor/"*.razor "$PASS/Components/Material/"
# The controls count on the app's imports, so the library brings its own.
cp "$SPIKE/Lib/_Imports.razor" "$PASS/_Imports.razor"

echo "pass: controls"
$DOTNET build "$PASS/RazorPass.csproj" -c Release --nologo -v:q \
  -p:MaterialRazorWork="$SPIKE/Lib/work" \
  -p:MaterialRazorOutput="$SPIKE/Lib/gen" \
  -p:MaterialRazorRootNamespace=MaterialRazorControls

# 2. The DLL, made twice from the same C#.
echo "dll: real Blazor, for the pass that reads the page"
$DOTNET build "$SPIKE/Lib/MaterialRazorControls.csproj" -c Release --nologo -v:q -p:RealBlazor=true

echo "dll: MaterialWasm types, for the app and the wasm"
$DOTNET build "$SPIKE/Lib/MaterialRazorControls.csproj" -c Release --nologo -v:q

# 3. The site, as one wasm file. The app's own pass runs here, and it reads the
#    control DLL through MaterialRazorRefs, so no step of this script is a
#    special case of the pass.
echo "publish: the site"
$DOTNET publish "$SPIKE/App/RazorDllApp.csproj" -c Release --nologo -v:q -o "$SPIKE/App/out"

ls -l "$SPIKE/App/out/razordll.wasm"
