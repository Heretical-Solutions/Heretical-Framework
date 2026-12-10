#!/usr/bin/env bash
# Install the small set of host tools required by Framework verification.
# CI images are pinned by the workflow; the host package manager may evolve.
set -euo pipefail
if command -v python3 >/dev/null 2>&1; then
  printf 'Python 3 is already available: '
  python3 --version
  exit 0
fi
if ! command -v apt-get >/dev/null 2>&1; then
  printf 'error: Python 3 is required and apt-get is unavailable; install Python 3 manually\n' >&2
  exit 2
fi
if [[ "$(id -u)" -eq 0 ]]; then
  APT=(apt-get)
elif command -v sudo >/dev/null 2>&1; then
  APT=(sudo apt-get)
else
  printf 'error: installing Python 3 requires root or sudo\n' >&2
  exit 2
fi
export DEBIAN_FRONTEND=noninteractive
"${APT[@]}" update -qq
"${APT[@]}" install -y --no-install-recommends python3
python3 --version
