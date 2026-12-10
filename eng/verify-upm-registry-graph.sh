#!/usr/bin/env bash
set -euo pipefail
ROOT="$(cd -- "$(dirname -- "${BASH_SOURCE[0]}")/.." && pwd -P)"
source "$ROOT/eng/git-safe.sh"
cd "$ROOT"
python3 eng/verify-upm-registry.py "$@"