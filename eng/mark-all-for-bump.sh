#!/usr/bin/env bash
# Entry point: mark manifest packages as needing a SemVer version bump on the next publish
# (writes `packaging/bump-request.json` via isolated branch PR with `--open-pr`, or local file,
# or dry-run preview default — never publishes packages or edits git remotes directly to master).
set -euo pipefail
export PYTHONDONTWRITEBYTECODE=1
ROOT="$(cd -- "$(dirname -- "${BASH_SOURCE[0]}")/.." && pwd -P)"
exec python3 -B "$ROOT/eng/package_maintenance.py" --repo-root "$ROOT" mark "$@"
