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

# 3. The page, through the pass, with the real DLL so the pass knows the controls.
echo "pass: the page"
mkdir -p "$APASS"
cp -r "$ROOT/MaterialAOTWasm/buildTransitive/razor-pass/." "$APASS/"
cp "$SPIKE/App/Home.razor" "$APASS/Home.razor"
cat > "$APASS/Ref.props" <<EOF
<Project>
  <ItemGroup>
    <Reference Include="MaterialRazorControls.Real">
      <HintPath>$SPIKE/Lib/bin/real/MaterialRazorControls.Real.dll</HintPath>
    </Reference>
  </ItemGroup>
</Project>
EOF
sed -i 's#</Project>#  <Import Project="Ref.props" />\n</Project>#' "$APASS/RazorPass.csproj"
$DOTNET build "$APASS/RazorPass.csproj" -c Release --nologo -v:q \
  -p:MaterialRazorWork="$SPIKE/App/work" \
  -p:MaterialRazorOutput="$SPIKE/App/gen" \
  -p:MaterialRazorRootNamespace=RazorDllApp
# The app must hold no .razor file, so its own Razor pass has nothing to do.
rm -rf "$APASS"

# 4. The site, as one wasm file.
echo "publish: the site"
$DOTNET publish "$SPIKE/App/RazorDllApp.csproj" -c Release --nologo -v:q -o "$SPIKE/App/out"

ls -l "$SPIKE/App/out/razordll.wasm"
