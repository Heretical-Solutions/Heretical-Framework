#!/usr/bin/env bash
# Preflight for a coordinated Framework package release in the public repository.
# Never publishes, pushes a Git tag, or modifies a Woodpecker repository.
#
# The public repository is the package-publication home. Its gate verifies the release
# manifest, a clean origin-synchronized master, credential/artifact hygiene, the pinned
# SDK/CI image, and the publish/consumer workflow definitions. The full module test and
# consumer suites run in the private development repository before a revision is promoted
# here; the per-package content inspection runs in eng/publish-github-packages.sh.
set -euo pipefail
ROOT="$(cd -- "$(dirname -- "${BASH_SOURCE[0]}")/.." && pwd -P)"
ARTIFACTS="$ROOT/artifacts"
export NUGET_PACKAGES="${NUGET_PACKAGES:-$ARTIFACTS/nuget-packages}"
export DOTNET_CLI_TELEMETRY_OPTOUT=1
export DOTNET_NOLOGO=1
source "$ROOT/eng/git-safe.sh"

if ! command -v python3 >/dev/null 2>&1; then
  printf 'error: Python 3 is required. Run eng/install-prerequisites.sh or install Python 3 manually\n' >&2
  exit 2
fi

# Refuse accidental publication of a non-master or dirty/untracked tree.
BRANCH="$(git -C "$ROOT" branch --show-current)"
# A CI checkout can be detached; prefer the pipeline branch when git reports none.
if [[ -z "$BRANCH" && -n "${CI_COMMIT_BRANCH:-}" ]]; then
  BRANCH="$CI_COMMIT_BRANCH"
fi
if [[ "$BRANCH" != "master" ]]; then
  printf 'error: coordinated publication must run from master, found %s\n' "${BRANCH:-<detached>}" >&2
  exit 2
fi
if [[ -n "$(git -C "$ROOT" status --porcelain)" ]]; then
  printf 'error: coordinated publication requires a clean committed working tree\n' >&2
  exit 2
fi
git -C "$ROOT" fetch --quiet origin master
EXPECTED_HEAD="$(git -C "$ROOT" rev-parse HEAD)"
if git -C "$ROOT" rev-parse --verify --quiet origin/master >/dev/null; then
  ACTUAL_HEAD="$(git -C "$ROOT" rev-parse origin/master)"
  if [[ "$EXPECTED_HEAD" != "$ACTUAL_HEAD" ]]; then
    printf 'error: master is not synchronized with origin/master\n' >&2
    exit 2
  fi
else
  printf 'error: origin/master is unavailable; fetch and verify the reviewed revision\n' >&2
  exit 2
fi

python3 "$ROOT/eng/release-manifest.py" --verify
python3 -c 'import pathlib, re, sys; root=pathlib.Path("'"$ROOT"'"); secret=re.compile(rb"gh[pousr]_[A-Za-z0-9]{20,}|github_pat_[A-Za-z0-9_]+|-----BEGIN [A-Z ]*PRIVATE KEY-----|https://[^\s/]+:[^\s/@]+@"); files=[p for p in root.rglob("*") if p.is_file() and ".git" not in p.parts and "artifacts" not in p.parts and not any(part in ("bin", "obj") for part in p.parts)]; matches=[]
for p in files:
 try: data=p.read_bytes()
 except OSError: continue
 if secret.search(data): matches.append(str(p.relative_to(root)))
print("Credential pattern files:", matches); sys.exit(bool(matches))'
if ! git -C "$ROOT" ls-files | python3 -c 'import sys; forbidden=[p.strip() for p in sys.stdin if p.strip() and (any(part in p.split("/") for part in ("bin", "obj", "artifacts")) or p.endswith((".nupkg", ".snupkg", ".trx")))]; print("Tracked generated files:", forbidden); sys.exit(bool(forbidden))'; then
  exit 1
fi

python3 "$ROOT/eng/check-sdk-policy.py"
"$ROOT/eng/check-ci-image.sh"
python3 "$ROOT/eng/check-workflow.py" "$ROOT/.woodpecker/publish.yaml" "$ROOT/.woodpecker/consumer.yaml"

if [[ -n "${WOODPECKER_CLI:-}" ]]; then
  LINTER="$WOODPECKER_CLI"
elif command -v woodpecker-cli >/dev/null 2>&1; then
  LINTER="$(command -v woodpecker-cli)"
else
  LINTER="$ROOT/../../infrastructure/woodpecker/artifacts/bin/woodpecker-cli"
fi
if [[ ! -x "$LINTER" ]]; then
  printf 'error: Woodpecker CLI not found; set WOODPECKER_CLI or install woodpecker-cli on PATH\n' >&2
  exit 2
fi
"$LINTER" lint "$ROOT/.woodpecker/publish.yaml"
"$LINTER" lint "$ROOT/.woodpecker/consumer.yaml"

printf 'Public release preflight passed. Publication remains separately authorized.\n'
