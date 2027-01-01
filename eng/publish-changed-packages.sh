#!/usr/bin/env bash
# Semantic Version per-package publish entry point (patch/minor/major + --suffix + linux logs).
# Thin shell bridge only: all logic lives in eng/per_package_publish.py and its
# stdlib helpers so CI never runs diverging shell heredocs.
#
# Defaults to --dry-run unless caller passes --confirm-publish explicitly.
# Examples:
#   eng/publish-changed-packages.sh --dry-run
#   eng/publish-changed-packages.sh --minor --suffix alpha --dry-run
#   eng/publish-changed-packages.sh --confirm-publish                # patch bump of changed pkgs
#   eng/publish-changed-packages.sh --confirm-publish --minor --suffix rc1
#   PUBLISH_DRY_RUN=1 eng/publish-changed-packages.sh --confirm-publish # CI safe-preview override
set -euo pipefail
export PYTHONDONTWRITEBYTECODE=1
ROOT="$(cd -- "$(dirname -- "${BASH_SOURCE[0]}")/.." && pwd -P)"
exec python3 "$ROOT/eng/per_package_publish.py" --repo-root "$ROOT" "$@"
