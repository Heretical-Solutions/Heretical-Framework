#!/usr/bin/env bash
# Entry point: trim old published versions of packages owned in this repo's release manifest
# (keeps the top `--keep N` SemVer version(s) per package, default N=1 — only the latest version).
# Default CLI behaviour is --dry-run (zero DELETE network calls); destructive run requires
# explicit `--confirm-delete-versions` (with GITHUB_TOKEN carrying read:packages + delete:packages).
set -euo pipefail
export PYTHONDONTWRITEBYTECODE=1
ROOT="$(cd -- "$(dirname -- "${BASH_SOURCE[0]}")/.." && pwd -P)"
exec python3 -B "$ROOT/eng/package_maintenance.py" --repo-root "$ROOT" trim "$@"
