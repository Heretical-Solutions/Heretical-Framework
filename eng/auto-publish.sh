#!/usr/bin/env bash
# DEPRECATED compatibility wrapper — delegates per-package publishing to
# eng/publish-changed-packages.sh (unified Python SemVer engine). Never commits,
# tags, or pushes directly to `master`, and defaults to `--dry-run` unless the
# caller explicitly passes `--confirm-publish`.
set -euo pipefail
ROOT="$(cd -- "$(dirname -- "${BASH_SOURCE[0]}")/.." && pwd -P)"
echo "note: $(basename "${BASH_SOURCE[0]}") delegates to eng/publish-changed-packages.sh (SemVer/changelog policy)." >&2
if [[ "$(basename "${BASH_SOURCE[0]}")" == "publish-all-initial.sh" ]]; then
  set -- --force-all "$@"
fi
exec "$ROOT/eng/publish-changed-packages.sh" "$@"
