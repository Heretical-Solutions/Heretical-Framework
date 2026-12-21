#!/usr/bin/env bash
# Publish packages that changed since the last tag, OR packages that are in the
# manifest but not yet on the feed (initial population).
set -euo pipefail

ROOT="$(cd -- "$(dirname -- "${BASH_SOURCE[0]}")/.." && pwd -P)"
CHANGE_FILE="$ROOT/artifacts/package-changes.json"
MANIFEST="$ROOT/packaging/release-manifest.json"

# Detect changed packages
python3 "$ROOT/eng/per-package-publish.py"

if [[ ! -f "$CHANGE_FILE" ]]; then
  printf 'error: package change detection failed\n' >&2
  exit 1
fi

# Read changed packages and manifest version
CHANGED=$(python3 -c "import json; data=json.load(open('$CHANGE_FILE')); print(' '.join(data['changed']))")
VERSION=$(python3 -c "import json; print(json.load(open('$MANIFEST'))['version'])")

if [[ -z "$CHANGED" ]]; then
  printf 'No source changes since the last tag.\n'
  printf 'Checking if all manifest packages are on the feed...\n'
  
  # Build a list of all packages in the manifest
  ALL_PACKAGES=$(python3 -c "
import json
manifest = json.load(open('$MANIFEST'))
for pkg in manifest['packages']:
    print(pkg['id'])
")
  
  # For each package, check if it's on the feed at the current version
  MISSING=()
  for pkg in $ALL_PACKAGES; do
    # Use feed_versions.py to check if this package/version is published
    if ! python3 "$ROOT/eng/feed_versions.py" \
      --manifest "$MANIFEST" \
      --version "$VERSION" \
      --dry-run 2>&1 | grep -q "would publish.*$pkg\|FAILED.*$pkg"; then
      # Package is already published (would show "would skip" or nothing)
      continue
    fi
    
    # Check if it actually failed (missing from feed)
    if python3 "$ROOT/eng/feed_versions.py" \
      --manifest "$MANIFEST" \
      --version "$VERSION" \
      --dry-run 2>&1 | grep -q "FAILED.*$pkg"; then
      MISSING+=("$pkg")
    fi
  done
  
  if [[ ${#MISSING[@]} -eq 0 ]]; then
    printf 'All %s manifest packages are already on the feed at version %s.\n' \
      "$(python3 -c "import json; print(len(json.load(open('$MANIFEST'))['packages']))")" \
      "$VERSION"
    exit 0
  fi
  
  printf '\nFound %s packages in the manifest that are missing from the feed:\n' "${#MISSING[@]}"
  for pkg in "${MISSING[@]}"; do
    printf '  %s\n' "$pkg"
  done
  CHANGED="${MISSING[*]}"
fi

printf '\nPublishing %s package(s)...\n' "$(echo $CHANGED | wc -w)"
for pkg in $CHANGED; do
  printf '  %s\n' "$pkg"
done

# For each package, bump its version if it changed, or keep manifest version if initial publish
for pkg in $CHANGED; do
  printf '\n=== Processing %s ===\n' "$pkg"
  
  # Find the package's current version from the manifest
  CURRENT_VERSION=$(python3 -c "
import json
manifest = json.load(open('$MANIFEST'))
for pkg_info in manifest['packages']:
    if pkg_info['id'] == '$pkg':
        print(pkg_info.get('version', '$VERSION'))
        break
")
  
  # Determine if we're bumping (source changed) or publishing existing (initial)
  if echo "$CHANGED" | grep -q "^$pkg$"; then
    # Source changed - bump patch version
    IFS='.' read -r MAJOR MINOR PATCH <<< "$CURRENT_VERSION"
    NEW_VERSION="$MAJOR.$MINOR.$((PATCH + 1))"
    printf 'Bumping %s: %s -> %s\n' "$pkg" "$CURRENT_VERSION" "$NEW_VERSION"
    
    # Update the csproj file
    CSPROJ=$(find "$ROOT/modules" -name "*.csproj" -path "*/$pkg/*" | head -1)
    if [[ -z "$CSPROJ" ]]; then
      printf 'error: could not find csproj for %s\n' "$pkg" >&2
      exit 1
    fi
    sed -i "s|<Version>[^<]*</Version>|<Version>$NEW_VERSION</Version>|" "$CSPROJ"
  else
    # Initial publish - use manifest version
    NEW_VERSION="$CURRENT_VERSION"
    printf 'Publishing %s v%s (initial)\n' "$pkg" "$NEW_VERSION"
    CSPROJ=$(find "$ROOT/modules" -name "*.csproj" -path "*/$pkg/*" | head -1)
  fi
  
  # Build and pack
  printf 'Building %s...\n' "$pkg"
  dotnet pack "$CSPROJ" \
    --configuration Release \
    --output "$ROOT/artifacts/packages" \
    -p:RepositoryCommit=$(git -C "$ROOT" rev-parse HEAD) \
    -p:RestoreForceEvaluate=true
  
  # Publish
  printf 'Publishing %s v%s...\n' "$pkg" "$NEW_VERSION"
  dotnet nuget push "$ROOT/artifacts/packages/$pkg.$NEW_VERSION.nupkg" \
    --source "https://nuget.pkg.github.com/Heretical-Solutions/index.json" \
    --api-key "$GITHUB_TOKEN" \
    --skip-duplicate
  
  printf '✓ Published %s v%s\n' "$pkg" "$NEW_VERSION"
done

printf '\n=== Done ===\n'
printf 'Published %s package(s).\n' "$(echo $CHANGED | wc -w)"
