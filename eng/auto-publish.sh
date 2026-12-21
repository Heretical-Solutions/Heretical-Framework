#!/usr/bin/env bash
# Automatically bump version, update manifest, commit, tag, and publish.
# Only publishes when source files actually changed since the last tag.
set -euo pipefail

ROOT="$(cd -- "$(dirname -- "${BASH_SOURCE[0]}")/.." && pwd -P)"

# Determine the new version; --if-changed prints nothing if nothing changed.
NEW_VERSION=$(python3 "$ROOT/eng/auto-bump-version.py" --if-changed)

if [[ -z "$NEW_VERSION" ]]; then
  printf 'No source changes since the last release tag; nothing to publish.\n'
  exit 0
fi

printf 'Auto-bumping version to %s\n' "$NEW_VERSION"

# Update all project files and manifest
python3 "$ROOT/eng/set-release-version.py" "$NEW_VERSION" --write

# Commit the version bump and tag the release
git -C "$ROOT" add -A
git -C "$ROOT" commit -m "chore: bump version to $NEW_VERSION for coordinated release"
git -C "$ROOT" tag -a "v$NEW_VERSION" -m "Release $NEW_VERSION"
git -C "$ROOT" push origin master
git -C "$ROOT" push origin "v$NEW_VERSION"

# Publish with the new version
"$ROOT/eng/publish-github-packages.sh" "$NEW_VERSION" --confirm-publish
