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

# The Woodpecker CLI lint is a host/agent-side convenience, not a tool present in the CI
# image. On the host/agent the matching CLI exists (WOODPECKER_CLI, PATH, or the workspace
# fallback) and the lint runs and gates. Inside a publish/validate step the process *is*
# the CI image, which installs only .NET and Python: there is no Woodpecker CLI, and the
# workspace fallback host path is unreachable. In that case the CLI lint is skipped with a
# loud message (never a silent skip) because check-workflow.py has already validated the
# step structure and dependency-graph acyclicity in-container. The CLI lint is a superset:
# it additionally validates Woodpecker's own workflow schema and semantics, which
# check-workflow.py does NOT cover, so the in-container path validates less. Any other
# preflight failure still fails closed.
LINTER=''
if [[ -n "${WOODPECKER_CLI:-}" ]]; then
  LINTER="$WOODPECKER_CLI"
elif command -v woodpecker-cli >/dev/null 2>&1; then
  LINTER="$(command -v woodpecker-cli)"
elif [[ -x "$ROOT/../../infrastructure/woodpecker/artifacts/bin/woodpecker-cli" ]]; then
  LINTER="$ROOT/../../infrastructure/woodpecker/artifacts/bin/woodpecker-cli"
fi

CLI_LINT='ran'
if [[ -n "$LINTER" ]]; then
  # A configured CLI that is not executable is an operator error, not an absent tool.
  if [[ ! -x "$LINTER" ]]; then
    printf 'error: WOODPECKER_CLI is set but not executable: %s\n' "$LINTER" >&2
    exit 2
  fi
  "$LINTER" lint "$ROOT/.woodpecker/publish.yaml"
  "$LINTER" lint "$ROOT/.woodpecker/consumer.yaml"
else
  CLI_LINT='skipped'
  printf 'WARNING: Woodpecker CLI not found (no WOODPECKER_CLI, none on PATH, no reachable workspace fallback); SKIPPING the Woodpecker CLI lint of publish.yaml and consumer.yaml.\n' >&2
  printf '  Reason: the CI image installs only .NET and Python and has no Woodpecker CLI; the fallback host path %s is unreachable inside a step container. This is the expected host/agent-side tool being unavailable in-container.\n' "$ROOT/../../infrastructure/woodpecker/artifacts/bin/woodpecker-cli" >&2
  printf '  Coverage: eng/check-workflow.py already validated the step structure and dependency-graph acyclicity in-container (missing/duplicate steps, install-prerequisites ordering, cycles). The skipped CLI lint additionally validates Woodpecker-specific workflow schema and semantics that check-workflow.py does NOT cover, so the in-container path validates less; run the CLI lint on the host/agent before an authorized publication.\n' >&2
  printf '  All other preflight checks are unaffected and still fail closed.\n' >&2
fi

if [[ "$CLI_LINT" == 'ran' ]]; then
  printf 'Public release preflight passed. Publication remains separately authorized.\n'
else
  printf 'Public release preflight passed with the Woodpecker CLI lint SKIPPED (see warning above). Publication remains separately authorized.\n'
fi
