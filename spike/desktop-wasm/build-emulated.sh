#!/usr/bin/env bash
# Builds MaterialAotRazorSite's .wasm with the emulated exception model, so the
# module has no wasm `try` instructions and Wasmtime can compile it.
# Uses the repo's own build.sh; the result is copied beside this script.
#
# Notes:
# - WasmEnableExceptionHandling=false alone makes the SDK ask for the
#   wasm-tools workload; UsingBrowserRuntimeWorkload=false stops that check.
# - build.sh's last step (site pages) reports that out/index.html lacks the
#   title/description placeholders with this build; the .wasm is already built.
set -euo pipefail
cd "$(dirname "$0")/../.."

UsingBrowserRuntimeWorkload=false \
WasmEnableExceptionHandling=false \
IlcLlvmExceptionHandlingModel=emulated \
  bash MaterialAotRazorSite/build.sh || echo "build.sh stopped after the publish"

here="$(cd "$(dirname "$0")" && pwd)"
[ -f MaterialAotRazorSite/out/materialaotrazorsite.wasm ] || { echo "no wasm built" >&2; exit 1; }
cp MaterialAotRazorSite/out/materialaotrazorsite.wasm "$here/emulated.wasm"
ls -l "$here/emulated.wasm"
