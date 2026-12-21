#!/usr/bin/env bash
# Automatically bump version, update manifest, commit, and publish.
# This is the recommended way to publish from CI.
set -euo pipefail

ROOT="$(cd -- "$(dirname -- "${BASH_SOURCE[0]}")/.." && pwd -P)"

# Determine the new version
NEW_VERSION=$(python3 "$ROOT/eng/auto-bump-version.py")
printf 'Auto-bumping version to %s\n' "$NEW_VERSION"

# Update all project files and manifest
python3 "$ROOT/eng/set-release-version.py" "$NEW_VERSION" --write

# Check if there are changes to commit
if [[ -n "$(git -C "$ROOT" status --porcelain)" ]]; then
  printf 'Committing version bump\n'
  git -C "$ROOT" add -A
  git -C "$ROOT" commit -m "chore: bump version to $NEW_VERSION for coordinated release"
  
  # Create and push tag
  git -C "$ROOT" tag -a "v$NEW_VERSION" -m "Release $NEW_VERSION"
  git -C "$ROOT" push origin master
  git -C "$ROOT" push origin "v$NEW_VERSION"
else
  printf 'No version changes detected\n'
fi

# Now publish with the new version
"$ROOT/eng/publish-github-packages.sh" "$NEW_VERSION" --confirm-publish
