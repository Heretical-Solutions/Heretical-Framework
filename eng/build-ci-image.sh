#!/usr/bin/env bash
# Build/check the cached Framework CI image. No service or pipeline is started.
set -euo pipefail
ROOT="$(cd -- "$(dirname -- "${BASH_SOURCE[0]}")/.." && pwd -P)"
IMAGE_NAME="${HERETICAL_CI_IMAGE:-heretical-framework-ci:0.2.0}"
MANIFEST="$ROOT/packaging/ci-image.json"
DOCKERFILE="$ROOT/packaging/ci/Dockerfile"

manifest_value() {
  python3 -c 'import json,sys; print(json.load(open(sys.argv[1]))[sys.argv[2]])' "$MANIFEST" "$1"
}

image_id() {
  docker image inspect "$IMAGE_NAME" --format '{{.Id}}'
}

write_manifest() {
  local id="$1"
  python3 - "$MANIFEST" "$IMAGE_NAME" "$id" "$DOCKERFILE" <<'PY'
import hashlib
import json
from pathlib import Path
import re
import sys

manifest_path, image, image_id, dockerfile_path = sys.argv[1:]
dockerfile = Path(dockerfile_path).read_text(encoding="utf-8")
base = re.search(r"^FROM\s+(\S+)$", dockerfile, re.MULTILINE).group(1)
dotnet_version = re.search(r'heretical\.ci\.dotnet-version="([^"]+)"', dockerfile).group(1)
python_version = re.search(r'heretical\.ci\.python-version="([^"]+)"', dockerfile).group(1)
net8_ref_pack = re.search(r'heretical\.ci\.net8-ref-pack-version="([^"]+)"', dockerfile)
manifest = {
    "schemaVersion": 1,
    "image": image,
    "imageId": image_id,
    "base": base,
    "dotnetVersion": dotnet_version,
    "pythonVersion": python_version,
    "net8RefPackVersion": net8_ref_pack.group(1) if net8_ref_pack else "",
    "dockerfileSha256": hashlib.sha256(dockerfile.encode("utf-8")).hexdigest(),
    "pull": False,
}
Path(manifest_path).write_text(json.dumps(manifest, indent=2) + "\n", encoding="utf-8")
PY
}

check_tools() {
  # Inside a CI container, we're already running in the image; run checks directly.
  if ! command -v docker >/dev/null 2>&1; then
    test "$(dotnet --version)" = "$(manifest_value dotnetVersion)"
    test "$(python3 --version)" = "Python $(manifest_value pythonVersion)"
    local net8_ref="/usr/share/dotnet/packs/Microsoft.NETCore.App.Ref/$(manifest_value net8RefPackVersion)"
    test -d "$net8_ref"
    test -d "/usr/share/dotnet/packs/Microsoft.AspNetCore.App.Ref/$(manifest_value net8RefPackVersion)"
    test -d "/usr/share/dotnet/packs/Microsoft.NETCore.App.Host.linux-x64/$(manifest_value net8RefPackVersion)"
    dotnet --info >/dev/null
    python3 -c "import json, pathlib, hashlib, zipfile, xml.etree.ElementTree"
    python3 eng/check-sdk-policy.py --ci
    test "$(sha256sum packaging/ci/Dockerfile | cut -d" " -f1)" = "$(manifest_value dockerfileSha256)"
    return
  fi
  docker run --rm --volume "$ROOT:/workspace:ro" --workdir /workspace \
    "$IMAGE_NAME" bash -euo pipefail -c '
    test "$(dotnet --version)" = "$1"
    test "$(python3 --version)" = "Python $2"
    test -d "/usr/share/dotnet/packs/Microsoft.NETCore.App.Ref/$4"
    test -d "/usr/share/dotnet/packs/Microsoft.AspNetCore.App.Ref/$4"
    test -d "/usr/share/dotnet/packs/Microsoft.NETCore.App.Host.linux-x64/$4"
    dotnet --info >/dev/null
    python3 -c "import json, pathlib, hashlib, zipfile, xml.etree.ElementTree"
    python3 eng/check-sdk-policy.py --ci
    test "$(sha256sum packaging/ci/Dockerfile | cut -d" " -f1)" = "$3"
  ' bash "$(manifest_value dotnetVersion)" "$(manifest_value pythonVersion)" "$(manifest_value dockerfileSha256)" "$(manifest_value net8RefPackVersion)"
}

if [[ "${1:-}" == "--check" ]]; then
  if [[ ! -f "$MANIFEST" ]]; then
    printf 'error: %s is missing; run eng/build-ci-image.sh first\n' "$MANIFEST" >&2
    exit 2
  fi
  if [[ "$(manifest_value image)" != "$IMAGE_NAME" ]]; then
    printf 'error: cached CI image tag mismatch: expected %s, selected %s\n' "$(manifest_value image)" "$IMAGE_NAME" >&2
    exit 2
  fi
  # Inside a CI container, docker is not available; skip the image ID check
  # (the pipeline is already running in the correct image, selected by Woodpecker).
  if ! command -v docker >/dev/null 2>&1; then
    printf 'CI image check skipped (docker not available; running inside CI container)\n'
    check_tools
    printf 'CI image verified (in-container): %s\n' "$IMAGE_NAME"
    exit 0
  fi
  expected="$(manifest_value imageId)"
  actual="$(image_id)"
  if [[ "$actual" != "$expected" ]]; then
    printf 'error: cached CI image ID mismatch: expected %s, got %s\n' "$(manifest_value imageId)" "$actual" >&2
    printf 'Run eng/build-ci-image.sh and review packaging/ci-image.json\n' >&2
    exit 2
  fi
  check_tools
  printf 'CI image verified: %s (%s)\n' "$IMAGE_NAME" "$actual"
else
  docker build --pull=false --file "$DOCKERFILE" \
    --tag "$IMAGE_NAME" "$ROOT/packaging/ci"
  id="$(image_id)"
  write_manifest "$id"
  check_tools
  printf 'CI image built and verified: %s (%s)\n' "$IMAGE_NAME" "$id"
  printf 'Recorded immutable local image ID in %s\n' "$MANIFEST"
fi
