#!/usr/bin/env bash
# Publish packages that changed since the last tag, OR publish all manifest
# packages if the feed is missing them (initial population).
set -euo pipefail

ROOT="$(cd -- "$(dirname -- "${BASH_SOURCE[0]}")/.." && pwd -P)"
CHANGE_FILE="$ROOT/artifacts/package-changes.json"
MANIFEST="$ROOT/packaging/release-manifest.json"
VERSION=$(python3 -c "import json; print(json.load(open('$MANIFEST'))['version'])")

# Detect changed packages
python3 "$ROOT/eng/per-package-publish.py"

if [[ ! -f "$CHANGE_FILE" ]]; then
  printf 'error: package change detection failed\n' >&2
  exit 1
fi

CHANGED=$(python3 -c "import json; data=json.load(open('$CHANGE_FILE')); print(' '.join(data['changed']))")

if [[ -n "$CHANGED" ]]; then
  printf 'Source changes detected since last tag.\n'
  printf 'Publishing %s changed package(s)...\n' "$(echo $CHANGED | wc -w)"
  for pkg in $CHANGED; do
    printf '  %s\n' "$pkg"
  done
  
  # Bump and publish each changed package
  for pkg in $CHANGED; do
    printf '\n=== Processing %s ===\n' "$pkg"
    
    CURRENT_VERSION=$(python3 -c "
import json
manifest = json.load(open('$MANIFEST'))
for pkg_info in manifest['packages']:
    if pkg_info['id'] == '$pkg':
        print(pkg_info.get('version', '$VERSION'))
        break
")
    
    IFS='.' read -r MAJOR MINOR PATCH <<< "$CURRENT_VERSION"
    NEW_VERSION="$MAJOR.$MINOR.$((PATCH + 1))"
    printf 'Bumping %s: %s -> %s\n' "$pkg" "$CURRENT_VERSION" "$NEW_VERSION"
    
    CSPROJ=$(find "$ROOT/modules" -name "*.csproj" -path "*/$pkg/*" | head -1)
    if [[ -z "$CSPROJ" ]]; then
      printf 'error: could not find csproj for %s\n' "$pkg" >&2
      exit 1
    fi
    sed -i "s|<Version>[^<]*</Version>|<Version>$NEW_VERSION</Version>|" "$CSPROJ"
    
    printf 'Building %s...\n' "$pkg"
    dotnet pack "$CSPROJ" \
      --configuration Release \
      --output "$ROOT/artifacts/packages" \
      -p:RepositoryCommit=$(git -C "$ROOT" rev-parse HEAD) \
      -p:RestoreForceEvaluate=true
    
    printf 'Publishing %s v%s...\n' "$pkg" "$NEW_VERSION"
    dotnet nuget push "$ROOT/artifacts/packages/$pkg.$NEW_VERSION.nupkg" \
      --source "https://nuget.pkg.github.com/Heretical-Solutions/index.json" \
      --api-key "$GITHUB_TOKEN" \
      --skip-duplicate
    
    printf '✓ Published %s v%s\n' "$pkg" "$NEW_VERSION"
  done
  
  printf '\n=== Done ===\n'
  printf 'Published %s changed package(s).\n' "$(echo $CHANGED | wc -w)"
  exit 0
fi

printf 'No source changes since the last tag.\n'
printf 'Checking feed for missing packages...\n'

# Check what's on the feed vs what's in the manifest
# Use feed_versions.py to query the actual feed
python3 - "$ROOT" "$VERSION" <<'PY'
import json
import os
import subprocess
import sys
from pathlib import Path

root = Path(sys.argv[1])
version = sys.argv[2]
manifest = json.loads((root / "packaging/release-manifest.json").read_text())
token = os.environ.get("GITHUB_TOKEN") or os.environ.get("HERETICAL_GITHUB_TOKEN") or ""

if not token:
    print("error: GITHUB_TOKEN required to check feed state", file=sys.stderr)
    sys.exit(1)

# Query the feed for each package
feed_url = "https://nuget.pkg.github.com/Heretical-Solutions/index.json"
missing = []
present = []

for i, pkg in enumerate(manifest["packages"], 1):
    pkg_id = pkg["id"]
    print(f"[{i}/{len(manifest['packages'])}] Checking {pkg_id}...", file=sys.stderr)
    
    # Use dotnet nuget to check if version exists
    result = subprocess.run(
        ["dotnet", "package", "search", pkg_id, "--source", feed_url, "--take", "1"],
        capture_output=True,
        text=True,
    )
    
    # Check if the specific version is in the output
    if version in result.stdout:
        present.append(pkg_id)
    else:
        missing.append(pkg_id)

print(f"\nFeed state: {len(present)} present, {len(missing)} missing", file=sys.stderr)

if not missing:
    print("All manifest packages are on the feed.", file=sys.stderr)
    sys.exit(0)

# Output missing packages for the shell script to process
output_file = root / "artifacts" / "missing-packages.json"
output_file.parent.mkdir(parents=True, exist_ok=True)
output_file.write_text(json.dumps(missing, indent=2))
print(f"\n{len(missing)} packages missing from feed. Writing to {output_file}", file=sys.stderr)
PY

MISSING_FILE="$ROOT/artifacts/missing-packages.json"
if [[ ! -f "$MISSING_FILE" ]]; then
  printf 'All packages are on the feed. Nothing to publish.\n'
  exit 0
fi

MISSING=$(python3 -c "import json; print(' '.join(json.load(open('$MISSING_FILE'))))")
printf '\nPublishing %s missing package(s) at version %s...\n' "$(echo $MISSING | wc -w)" "$VERSION"

for pkg in $MISSING; do
  printf '\n=== Publishing %s ===\n' "$pkg"
  
  CSPROJ=$(find "$ROOT/modules" -name "*.csproj" -path "*/$pkg/*" | head -1)
  if [[ -z "$CSPROJ" ]]; then
    printf 'error: could not find csproj for %s\n' "$pkg" >&2
    exit 1
  fi
  
  printf 'Building %s...\n' "$pkg"
  dotnet pack "$CSPROJ" \
    --configuration Release \
    --output "$ROOT/artifacts/packages" \
    -p:RepositoryCommit=$(git -C "$ROOT" rev-parse HEAD) \
    -p:RestoreForceEvaluate=true
  
  printf 'Publishing %s v%s...\n' "$pkg" "$VERSION"
  dotnet nuget push "$ROOT/artifacts/packages/$pkg.$VERSION.nupkg" \
    --source "https://nuget.pkg.github.com/Heretical-Solutions/index.json" \
    --api-key "$GITHUB_TOKEN" \
    --skip-duplicate
  
  printf '✓ Published %s v%s\n' "$pkg" "$VERSION"
done

printf '\n=== Done ===\n'
printf 'Published %s missing package(s).\n' "$(echo $MISSING | wc -w)"
