#!/usr/bin/env bash
# Verify the cached image used by all validation/publication steps.
set -euo pipefail
ROOT="$(cd -- "$(dirname -- "${BASH_SOURCE[0]}")/.." && pwd -P)"
"$ROOT/eng/build-ci-image.sh" --check
