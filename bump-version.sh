#!/usr/bin/env bash
# Bump the release version in all release places. Fail if the old version stays.
# Use: bash bump-version.sh OLD NEW
set -euo pipefail

OLD="${1:-}"
NEW="${2:-}"
[ -n "$OLD" ] && [ -n "$NEW" ] || { echo "Use: bash bump-version.sh OLD NEW" >&2; exit 2; }
[ "$OLD" != "$NEW" ] || { echo "OLD and NEW are the same." >&2; exit 2; }

# Files that hold the current version in the marker form.
MARKER_FILES=(
  Directory.Build.props
  README.md
  MaterialAOTWasm/README.md
)

# Files that hold only the current version number.
PLAIN_FILES=(
  MaterialAOTSite/Site/InstallSection.cs
  MaterialAotRazorSite/Sections/InstallSection.razor
  MaterialFileApp/MaterialFileApp.cs
)

for f in "${MARKER_FILES[@]}" "${PLAIN_FILES[@]}" CHANGELOG.md; do
  [ -f "$f" ] || { echo "Missing file: $f" >&2; exit 1; }
done

# Build props.
sed -i "s|<Version>$OLD</Version>|<Version>$NEW</Version>|" Directory.Build.props

# README files.
sed -i "s|\*\*Version:\*\* $OLD|**Version:** $NEW|" README.md MaterialAOTWasm/README.md

# Install docs and the file app.
for f in "${PLAIN_FILES[@]}"; do
  sed -i "s|$OLD|$NEW|g" "$f"
done

# Template package references.
for f in MaterialAOTWasm.Templates/templates/*/*.csproj; do
  sed -i "s|Version=\"$OLD\"|Version=\"$NEW\"|g" "$f"
done

# Add a new changelog section above the old one.
if ! grep -Fq "## $NEW" CHANGELOG.md; then
  if ! awk -v old="## $OLD" -v new="## $NEW" '
    !done && $0 == old { print new; print ""; print "- "; print ""; done = 1 }
    { print }
    END { if (!done) exit 3 }
  ' CHANGELOG.md > CHANGELOG.md.tmp; then
    rm -f CHANGELOG.md.tmp
    echo "No '## $OLD' line in CHANGELOG.md" >&2
    exit 1
  fi
  mv CHANGELOG.md.tmp CHANGELOG.md
fi

fail=0

# Fail if the new version is missing in a release place.
for f in "${MARKER_FILES[@]}" "${PLAIN_FILES[@]}" MaterialAOTWasm.Templates/templates/*/*.csproj; do
  grep -Fq "$NEW" "$f" || { echo "No $NEW in $f"; fail=1; }
done

# Fail if the old version stays in any tracked file except the changelog.
# Lock files (Cargo.lock and so on) hold other projects' versions, so skip them.
while IFS= read -r f; do
  case "$f" in
    CHANGELOG.md|*.lock|*/obj/*|*/bin/*) continue ;;
  esac
  [ -f "$f" ] || continue
  if grep -Fq -- "$OLD" "$f"; then
    echo "Old version $OLD stays in $f:"
    grep -Fn -- "$OLD" "$f" | sed 's/^/  /'
    fail=1
  fi
done < <(git ls-files)

if [ "$fail" != 0 ]; then
  echo "Version bump to $NEW failed. Fix the files above." >&2
  exit 1
fi

echo "Version is now $NEW. Edit the new changelog section, then commit and tag v$NEW."
