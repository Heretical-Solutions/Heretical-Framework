#!/usr/bin/env bash
set -euo pipefail
ROOT="$(cd -- "$(dirname -- "${BASH_SOURCE[0]}")/.." && pwd -P)"
source "$ROOT/eng/git-safe.sh"
cd "$ROOT"
python3 -m unittest discover -s eng/tests -p 'test_unity_dependency_packaging.py' -v
