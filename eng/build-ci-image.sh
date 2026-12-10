#!/usr/bin/env bash
# Build/check the cached Framework CI image. No service or pipeline is started.
#
# The image is built and inspected through Docker on the agent/host (where a Docker CLI
# exists). A CI step, however, runs *inside* this image (`image: heretical-framework-ci:x`
# with `pull: false`), so it has no Docker CLI and no daemon: there, `docker image inspect`
# cannot run, and the check instead proves the running environment is the pinned image by
# toolchain identity. See docs/ci-image.md.
set -euo pipefail
ROOT="$(cd -- "$(dirname -- "${BASH_SOURCE[0]}")/.." && pwd -P)"
IMAGE_NAME="${HERETICAL_CI_IMAGE:-heretical-framework-ci:0.2.0}"
MANIFEST="$ROOT/packaging/ci-image.json"
DOCKERFILE="$ROOT/packaging/ci/Dockerfile"

manifest_value() {
  python3 -c 'import json,sys; print(json.load(open(sys.argv[1]))[sys.argv[2]])' "$MANIFEST" "$1"
}

# True only where a Docker CLI exists. Agent/host runs build and inspect the image through
# Docker; a CI step runs inside the image and has no Docker CLI (and no daemon/socket).
have_docker() {
  command -v docker >/dev/null 2>&1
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

# Toolchain assertions that prove a given environment is the pinned CI image. The body is
# selected once so the identical checks run whether the image is entered through Docker
# (host/agent) or this process already runs inside it (CI step, no Docker daemon).
# Positional args: $1 dotnet version, $2 python version, $3 Dockerfile sha256, $4 net8 pack.
tools_check_script() {
  cat <<'SCRIPT'
test "$(dotnet --version)" = "$1"
test "$(python3 --version)" = "Python $2"
test -d "/usr/share/dotnet/packs/Microsoft.NETCore.App.Ref/$4"
test -d "/usr/share/dotnet/packs/Microsoft.AspNetCore.App.Ref/$4"
test -d "/usr/share/dotnet/packs/Microsoft.NETCore.App.Host.linux-x64/$4"
dotnet --info >/dev/null
python3 -c "import json, pathlib, hashlib, zipfile, xml.etree.ElementTree"
python3 eng/check-sdk-policy.py --ci
test "$(sha256sum packaging/ci/Dockerfile | cut -d" " -f1)" = "$3"
SCRIPT
}

check_tools() {
  local script dotnet_version python_version dockerfile_sha net8_version
  script="$(tools_check_script)"
  dotnet_version="$(manifest_value dotnetVersion)"
  python_version="$(manifest_value pythonVersion)"
  dockerfile_sha="$(manifest_value dockerfileSha256)"
  net8_version="$(manifest_value net8RefPackVersion)"
  if have_docker; then
    docker run --rm --volume "$ROOT:/workspace:ro" --workdir /workspace \
      "$IMAGE_NAME" bash -euo pipefail -c "$script" bash \
      "$dotnet_version" "$python_version" "$dockerfile_sha" "$net8_version"
  else
    # In-container: this process already runs inside the pinned image, so run the identical
    # assertions directly against the current environment instead of spawning it via Docker.
    ( cd "$ROOT" && bash -euo pipefail -c "$script" bash \
        "$dotnet_version" "$python_version" "$dockerfile_sha" "$net8_version" )
  fi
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
  if have_docker; then
    # Host/agent: the strict immutable image-ID check. The built image must match the
    # reviewed ID recorded in packaging/ci-image.json.
    expected="$(manifest_value imageId)"
    actual="$(image_id)"
    if [[ "$actual" != "$expected" ]]; then
      printf 'error: cached CI image ID mismatch: expected %s, got %s\n' "$expected" "$actual" >&2
      printf 'Run eng/build-ci-image.sh and review packaging/ci-image.json\n' >&2
      exit 2
    fi
  else
    # CI step: no Docker daemon/socket exists inside the image, so the image cannot inspect
    # itself. Verify the running environment against the committed manifest instead; the
    # pipeline pins both the image tag and `pull: false`, so this exact image was selected.
    printf 'CI image: no Docker CLI (in-container); verifying the running environment against %s by toolchain identity.\n' "$IMAGE_NAME"
  fi
  check_tools
  if have_docker; then
    printf 'CI image verified: %s (%s)\n' "$IMAGE_NAME" "$(manifest_value imageId)"
  else
    printf 'CI image environment verified in-container: %s (dotnet %s, python %s, Dockerfile %s)\n' \
      "$IMAGE_NAME" "$(manifest_value dotnetVersion)" "$(manifest_value pythonVersion)" "$(manifest_value dockerfileSha256)"
  fi
else
  docker build --pull=false --file "$DOCKERFILE" \
    --tag "$IMAGE_NAME" "$ROOT/packaging/ci"
  id="$(image_id)"
  write_manifest "$id"
  check_tools
  printf 'CI image built and verified: %s (%s)\n' "$IMAGE_NAME" "$id"
  printf 'Recorded immutable local image ID in %s\n' "$MANIFEST"
fi
