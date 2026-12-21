#!/usr/bin/env bash
# Publish only packages that changed since the last tag.
# Each changed package gets its own version bump; unchanged packages stay at their old version.
set -euo pipefail

ROOT="$(cd -- "$(dirname -- "${BASH_SOURCE[0]}")/.." && pwd -P)"
CHANGE_FILE="$ROOT/artifacts/package-changes.json"

# Detect changed packages
python3 "$ROOT/eng/per-package-publish.py"

if [[ ! -f "$CHANGE_FILE" ]]; then
  printf 'error: package change detection failed\n' >&2
  exit 1
fi

# Read changed packages
CHANGED=$(python3 -c "import json; data=json.load(open('$CHANGE_FILE')); print(' '.join(data['changed']))")

if [[ -z "$CHANGED" ]]; then
  printf 'No packages changed since the last tag; nothing to publish.\n'
  exit 0
fi

printf 'Publishing changed packages:\n'
for pkg in $CHANGED; do
  printf '  %s\n' "$pkg"
done

# For each changed package, bump its version and publish
for pkg in $CHANGED; do
  printf '\n=== Processing %s ===\n' "$pkg"
  
  # Find the package's current version from the manifest
  CURRENT_VERSION=$(python3 -c "
import json
manifest = json.load(open('$ROOT/packaging/release-manifest.json'))
for pkg_info in manifest['packages']:
    if pkg_info['id'] == '$pkg':
        print(pkg_info.get('version', '0.1.0'))
        break
")
  
  # Bump patch version
  IFS='.' read -r MAJOR MINOR PATCH <<< "$CURRENT_VERSION"
  NEW_VERSION="$MAJOR.$MINOR.$((PATCH + 1))"
  printf 'Bumping %s: %s -> %s\n' "$pkg" "$CURRENT_VERSION" "$NEW_VERSION"
  
  # Update the csproj file
  CSPROJ=$(find "$ROOT/modules" -name "*.csproj" -path "*/$pkg/*" | head -1)
  if [[ -z "$CSPROJ" ]]; then
    printf 'error: could not find csproj for %s\n' "$pkg" >&2
    exit 1
  fi
  
  # Use sed to update the version
  sed -i "s|<Version>[^<]*</Version>|<Version>$NEW_VERSION</Version>|" "$CSPROJ"
  
  # Build and pack
  printf 'Building %s...\n' "$pkg"
  dotnet pack "$CSPROJ" \
    --configuration Release \
    --output "$ROOT/artifacts/packages" \
    -p:RepositoryCommit=$(git -C "$ROOT" rev-parse HEAD)
  
  # Publish
  printf 'Publishing %s v%s...\n' "$pkg" "$NEW_VERSION"
  dotnet nuget push "$ROOT/artifacts/packages/$pkg.$NEW_VERSION.nupkg" \
    --source "https://nuget.pkg.github.com/Heretical-Solutions/index.json" \
    --api-key "$GITHUB_TOKEN" \
    --skip-duplicate
  
  printf '✓ Published %s v%s\n' "$pkg" "$NEW_VERSION"
done

printf '\n=== Done ===\n'
printf 'Changed packages published with individual version bumps.\n'
printf 'Unchanged packages remain at their previous versions.\n'
