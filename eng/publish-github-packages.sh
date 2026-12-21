#!/usr/bin/env bash
# Manually publish the coordinated Framework package train to GitHub Packages.
# Requires an explicit version, --confirm-publish, and an authorized token; never interactive.
# Every package is built fresh from the exact approved commit and inspected before publication.
set -euo pipefail
ROOT="$(cd -- "$(dirname -- "${BASH_SOURCE[0]}")/.." && pwd -P)"
VERSION="${1:-}"
DRY_RUN=0
ALLOW_DIRTY=0
CONFIRMED=0
for argument in "${@:2}"; do
  case "$argument" in
    --dry-run) DRY_RUN=1 ;;
    --allow-dirty) ALLOW_DIRTY=1 ;;
    --confirm-publish) CONFIRMED=1 ;;
    *) printf 'error: unknown argument: %s\n' "$argument" >&2; exit 2 ;;
  esac
done
if [[ -z "$VERSION" || ! "$VERSION" =~ ^[0-9]+\.[0-9]+\.[0-9]+(-[0-9A-Za-z.-]+)?$ ]]; then
  printf 'error: explicit SemVer required (e.g. 0.1.0-alpha.1)\n' >&2
  exit 2
fi
MANIFEST_VERSION="$(python3 -c 'import json,sys; print(json.load(open(sys.argv[1],encoding="utf-8"))["version"])' "$ROOT/packaging/release-manifest.json")"
if [[ "$VERSION" != "$MANIFEST_VERSION" ]]; then
  printf 'error: requested version %s does not match coordinated manifest version %s; update and validate the release first\n' "$VERSION" "$MANIFEST_VERSION" >&2
  exit 2
fi
export NUGET_PACKAGES="${NUGET_PACKAGES:-$ROOT/artifacts/nuget-packages}"
export DOTNET_CLI_TELEMETRY_OPTOUT=1
export DOTNET_NOLOGO=1
source "$ROOT/eng/git-safe.sh"
CONFIG="${GITHUB_NUGET_CONFIG:-${NUGET_CONFIG_FILE:-${HOME:-/root}/.nuget/NuGet/NuGet.Config}}"
if [[ "$DRY_RUN" == 0 && "$CONFIRMED" != 1 ]]; then
  printf 'error: publication requires --confirm-publish; use --dry-run to inspect the upload set without publishing\n' >&2
  exit 2
fi
if [[ "$DRY_RUN" == 0 && -z "${GITHUB_TOKEN:-}" && ! -f "$CONFIG" ]]; then
  printf 'error: local GitHub NuGet credentials missing. Run eng/configure-github-nuget.sh first\n' >&2
  exit 2
fi
if [[ "$DRY_RUN" == 0 && -z "${GITHUB_TOKEN:-}" ]]; then
  printf 'error: publication requires a GitHub classic PAT in GITHUB_TOKEN with write:packages scope\n' >&2
  exit 2
fi
# Emit a visible banner so a publish run can never look like a bare clone, and
# enforce the master branch guard loudly (CI provides CI_COMMIT_BRANCH; a local
# checkout reports its branch) instead of silently skipping the only step.
BRANCH="${CI_COMMIT_BRANCH:-$(git -C "$ROOT" branch --show-current)}"
printf 'Publish run: version=%s branch=%s commit=%s dry-run=%s\n' \
  "$VERSION" "${BRANCH:-<detached>}" "$(git -C "$ROOT" rev-parse --short HEAD 2>/dev/null || printf 'unknown')" "$DRY_RUN"
if [[ "$DRY_RUN" == 0 && "$BRANCH" != "master" ]]; then
  printf 'error: coordinated publication must run from master, found %s\n' "${BRANCH:-<detached>}" >&2
  exit 2
fi
if [[ "$DRY_RUN" == 0 ]]; then
  # Publication is always gated on the full coordinated preflight, including every module
  # suite and the full-manifest package inspection. There is no bypass.
  "$ROOT/eng/release-preflight.sh"
fi
if [[ "$ALLOW_DIRTY" == 1 && "$DRY_RUN" == 0 ]]; then
  printf 'error: --allow-dirty is permitted only with --dry-run\n' >&2
  exit 2
fi
if [[ "$DRY_RUN" == 0 && "$ALLOW_DIRTY" == 0 && -n "$(git -C "$ROOT" status --porcelain)" ]]; then
  printf 'error: refusing to publish a dirty working tree; commit/review the release first\n' >&2
  exit 2
fi
if [[ "$ALLOW_DIRTY" == 1 ]]; then
  printf 'warning: --allow-dirty is for a dry run only; production pushes require a clean committed tree\n' >&2
fi

# Build EVERY intended package fresh from the exact approved commit. Delete any existing
# package for this version first so a stale .nupkg can never be reused merely because it exists.
python3 - "$ROOT" "$VERSION" <<'PY'
import json
from pathlib import Path
import subprocess
import sys

root = Path(sys.argv[1])
version = sys.argv[2]
manifest = json.loads((root / "packaging/release-manifest.json").read_text(encoding="utf-8"))
commit = subprocess.check_output(["git", "-C", str(root), "rev-parse", "HEAD"], text=True).strip()
output = root / "artifacts/packages"
output.mkdir(parents=True, exist_ok=True)
for item in manifest["packages"]:
    stale = output / f"{item['id']}.{version}.nupkg"
    if stale.exists():
        stale.unlink()
for item in manifest["packages"]:
    subprocess.run(
        [
            "dotnet", "pack", str(root / item["project"]),
            "--configuration", "Release", "--output", str(output),
            f"-p:RepositoryCommit={commit}",
        ],
        check=True,
    )
print(f"Fresh-packed {len(manifest['packages'])} packages at {version} from {commit}")
PY
python3 "$ROOT/eng/release-manifest.py" --verify
# Inspect every package before any upload: contents, dependency metadata, license/notices,
# payload hygiene, and provenance. Fails closed.
python3 "$ROOT/eng/inspect-release-packages.py"

# Feed-aware, idempotent publication: publish only versions not already on the
# feed, and skip versions that are already published (GitHub Packages versions
# are immutable). A dry run prints exactly which packages would be published
# versus skipped against the current feed state without uploading anything.
if [[ "$DRY_RUN" == 1 ]]; then
  python3 "$ROOT/eng/feed_versions.py" \
    --manifest "$ROOT/packaging/release-manifest.json" \
    --version "$VERSION" --dry-run
else
  python3 "$ROOT/eng/feed_versions.py" \
    --manifest "$ROOT/packaging/release-manifest.json" \
    --version "$VERSION" --publish
fi
if [[ "$DRY_RUN" == 1 ]]; then
  printf 'Dry run only: no package was pushed.\n'
else
  printf 'Publication completed; verify the actual GitHub feed with eng/verify-github-consumer.sh.\n'
fi
