#!/usr/bin/env bash
# Builds the .razor control site on the PageRenderer of MaterialAOTWasm.Base,
# into out. Run from the repo root or from this folder:
#   bash MaterialAotRazorSite/build.sh
# The publish exits non-zero when it fails, so a caller can trust the code.
set -euo pipefail
cd "$(dirname "$0")"

outdir="out"

# obj holds the link inputs. Without this the JS glue is not relinked.
rm -rf obj bin

echo "publishing with NativeAOT-LLVM 11.0.1-llvm.6"
dotnet publish -c Release -o "$outdir" -p:MaterialAOTWasmBrotli=false > build.log 2>&1 || {
  tail -40 build.log
  echo "publish failed" >&2
  exit 1
}

base="${MATERIAL_BASE:-/}"
case "$base" in
  /|/*/) ;;
  *) echo "MATERIAL_BASE must start and end with /" >&2; exit 1 ;;
esac
stamp="$(date +%Y%m%d%H%M%S)"
# The publish copies index.html with PreserveNewest, so the copy in out/ can
# be older than the source: write the page fresh from the source each time.
cp index.html "$outdir/index.html"
sed -e "s|__MATERIAL_BUILD__|$stamp|g" -e "s|__MATERIAL_BASE__|$base|g" "$outdir/index.html" > "$outdir/index.html.stamp"
mv "$outdir/index.html.stamp" "$outdir/index.html"
if grep -q "__MATERIAL_BUILD__\|__MATERIAL_BASE__" "$outdir/index.html"; then
  echo "the build stamp or base is missing from $outdir/index.html" >&2
  exit 1
fi

# Each route gets its own page, with its own title and description, and the
# shared router goes beside it. The helper finds the control cards in the site
# source, so the route list follows the cards.
node ../site-pages.mjs --site razor --out "$outdir"

# The stamp and the route pages came after the publish, so compress the final
# page folder now with the publish target.
dotnet msbuild MaterialAotRazorSite.csproj -t:MaterialAOTWasmBrotliCompress -p:Configuration=Release -p:PublishDir="$outdir/" -nologo -v:q

ls -l "$outdir/index.html" "$outdir/materialaotrazorsite.js" "$outdir/materialaotrazorsite.wasm" "$outdir/material.css" "$outdir/site-router.js" "$outdir/site-routes.js"
