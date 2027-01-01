#!/usr/bin/env bash
# Builds the ahead-of-time page. Run from the repo root or from this folder:
#   bash MaterialAOTSite/build.sh
# The publish exits non-zero when it fails, so a caller can trust the code.
set -euo pipefail
cd "$(dirname "$0")"

# obj holds the link inputs. Without this the JS glue is not relinked.
rm -rf obj bin

echo "publishing with NativeAOT-LLVM 11.0.1-llvm.6"
dotnet publish -c Release -o out -p:MaterialAOTWasmBrotli=false > build.log 2>&1 || {
  tail -20 build.log
  echo "publish failed" >&2
  exit 1
}

# Stamp the page with the build time, so the glue and the module are asked for
# with a new query string and a browser cache cannot serve an old module. The
# publish copies index.html with PreserveNewest, so the copy in out/ can be
# older than the source: write the page fresh from the source each time.
base="${MATERIAL_BASE:-/}"
case "$base" in
  /|/*/) ;;
  *) echo "MATERIAL_BASE must start and end with /" >&2; exit 1 ;;
esac
stamp="$(date +%Y%m%d%H%M%S)"
sed -e "s|__MATERIAL_BUILD__|$stamp|g" -e "s|__MATERIAL_BASE__|$base|g" index.html > out/index.html
grep -q "$stamp" out/index.html || {
  echo "the build stamp is missing from out/index.html" >&2
  exit 1
}
if grep -q "__MATERIAL_BASE__" out/index.html; then
  echo "the base is missing from out/index.html" >&2
  exit 1
fi

# Each route gets its own page, with its own title and description, and the
# shared router goes beside it. The helper finds the control cards in the site
# source, so the route list follows the cards.
node ../site-pages.mjs --site aot --out out

# The stamp and the route pages came after the publish, so compress the final
# page folder now with the publish target.
dotnet msbuild MaterialAOTSite.csproj -t:MaterialAOTWasmBrotliCompress -p:Configuration=Release -p:PublishDir=out/ -nologo -v:q

ls -l out/index.html out/MaterialAOTSite.js out/MaterialAOTSite.wasm out/material.css out/site-router.js out/site-routes.js
