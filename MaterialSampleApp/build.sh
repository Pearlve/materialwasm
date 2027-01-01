#!/usr/bin/env bash
# Builds the sample app into MaterialSampleApp/out as one WebAssembly module.
# Run from the repo root or from this folder:
#   bash MaterialSampleApp/build.sh
set -euo pipefail
cd "$(dirname "$0")"

outdir="out"
rm -rf obj bin "$outdir"
echo "publishing with NativeAOT-LLVM 11.0.1-llvm.6"
dotnet publish -c Release -o "$outdir" > build.log 2>&1 || {
  tail -40 build.log
  echo "publish failed" >&2
  exit 1
}

ls -l "$outdir/index.html" "$outdir/MaterialSampleApp.js" "$outdir/MaterialSampleApp.wasm" "$outdir/material.css" "$outdir/appsettings.json"
