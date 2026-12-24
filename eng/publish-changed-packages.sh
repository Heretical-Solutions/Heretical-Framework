#!/usr/bin/env bash
# Git-based per-package publication.
#
# For each package in the manifest:
#   - Not on feed                          -> publish at manifest version
#   - On feed, no commit record            -> establish baseline (skip)
#   - On feed, git diff shows changes      -> bump patch, publish
#   - On feed, git diff shows no changes   -> skip
#
# Change detection uses `git diff --name-only <last_published_commit>..HEAD -- <module_path>`
# so it only triggers when actual source files changed.
set -euo pipefail

ROOT="$(cd -- "$(dirname -- "${BASH_SOURCE[0]}")/.." && pwd -P)"
MANIFEST="$ROOT/packaging/release-manifest.json"
FEED_STATE="$ROOT/packaging/feed-state.json"
VERSION=$(python3 -c "import json; print(json.load(open('$MANIFEST'))['version'])")
TOKEN="${GITHUB_TOKEN:-${HERETICAL_GITHUB_TOKEN:-}}"

if [[ -z "$TOKEN" ]]; then
  printf 'error: GITHUB_TOKEN required\n' >&2
  exit 1
fi

export GITHUB_TOKEN="$TOKEN"

printf 'Publish pipeline: %s packages, manifest version %s\n' \
  "$(python3 -c "import json; print(len(json.load(open('$MANIFEST'))['packages']))")" \
  "$VERSION"

# --- Plan phase ---
python3 - "$ROOT" "$VERSION" <<'PY'
import hashlib
import json
import os
import subprocess
import sys
from pathlib import Path

root = Path(sys.argv[1])
version = sys.argv[2]
manifest = json.loads((root / "packaging" / "release-manifest.json").read_text())
state_file = root / "packaging" / "feed-state.json"
state = json.loads(state_file.read_text()) if state_file.exists() else {}
check = root / "eng" / "check-feed-version.py"
get_ver = root / "eng" / "get-latest-version.py"

def git_diff_changed(module_path, since_commit):
    """Check if any files under module_path changed since since_commit."""
    if not since_commit:
        return True  # no record -> assume changed
    result = subprocess.run(
        ["git", "diff", "--name-only", f"{since_commit}..HEAD", "--", module_path],
        capture_output=True, text=True, cwd=root
    )
    return bool(result.stdout.strip())

def on_feed(pkg_id, ver):
    r = subprocess.run(
        ["python3", str(check), "Heretical-Solutions", pkg_id, ver],
        capture_output=True, text=True, env=os.environ,
    )
    return r.stdout.strip() == "exists"

def get_latest(pkg_id):
    r = subprocess.run(
        ["python3", str(get_ver), pkg_id],
        capture_output=True, text=True, env=os.environ,
    )
    v = r.stdout.strip()
    return v if v and v != "null" else None

plan = {"publish": [], "skip": [], "bump": [], "state": {}}
current_commit = subprocess.check_output(["git", "rev-parse", "HEAD"], text=True, cwd=root).strip()

for i, pkg in enumerate(manifest["packages"], 1):
    pkg_id = pkg["id"]
    project_dir = str(Path(pkg["project"]).parent)  # e.g. modules/Foo/src/HereticalSolutions.Foo
    
    rec = state.get(pkg_id, {})
    rec_ver = rec.get("version")
    rec_commit = rec.get("commit")
    
    latest_feed_ver = get_latest(pkg_id)
    
    print(f"[{i}/{len(manifest['packages'])}] {pkg_id}", end=" ... ", flush=True)
    
    if not latest_feed_ver:
        # Not on feed at all -> publish at manifest version
        print(f"NEW (publish at {version})")
        plan["publish"].append({"id": pkg_id, "project": pkg["project"], "version": version})
        plan["state"][pkg_id] = {"version": version, "commit": current_commit}
    elif rec_ver and rec_ver == latest_feed_ver:
        # We have a record matching the feed. Check git diff.
        if git_diff_changed(project_dir, rec_commit):
            # Source changed -> bump
            parts = latest_feed_ver.split(".")
            new_ver = ".".join(parts[:2]) + "." + str(int(parts[2]) + 1) if len(parts) >= 3 and parts[2].isdigit() else latest_feed_ver + ".1"
            print(f"BUMP ({latest_feed_ver} -> {new_ver}, source changed)")
            plan["bump"].append({"id": pkg_id, "project": pkg["project"], "from": latest_feed_ver, "to": new_ver})
            plan["state"][pkg_id] = {"version": new_ver, "commit": current_commit}
        else:
            print(f"SKIP (unchanged, at {latest_feed_ver})")
            plan["skip"].append(pkg_id)
            plan["state"][pkg_id] = {"version": latest_feed_ver, "commit": rec_commit}
    else:
        # On feed but no matching record -> establish baseline without rebuilding
        changed = git_diff_changed(project_dir, rec_commit) if rec_commit else True
        if changed:
            # Source changed since unknown commit -> bump from latest feed version
            parts = latest_feed_ver.split(".")
            new_ver = ".".join(parts[:2]) + "." + str(int(parts[2]) + 1) if len(parts) >= 3 and parts[2].isdigit() else latest_feed_ver + ".1"
            print(f"BUMP ({latest_feed_ver} -> {new_ver}, source changed, no baseline)")
            plan["bump"].append({"id": pkg_id, "project": pkg["project"], "from": latest_feed_ver, "to": new_ver})
            plan["state"][pkg_id] = {"version": new_ver, "commit": current_commit}
        else:
            print(f"SKIP (baseline established at {latest_feed_ver})")
            plan["skip"].append(pkg_id)
            plan["state"][pkg_id] = {"version": latest_feed_ver, "commit": current_commit}

plan_file = root / "artifacts" / "publish-plan.json"
plan_file.parent.mkdir(parents=True, exist_ok=True)
plan_file.write_text(json.dumps(plan, indent=2))

print(f"\nPlan: {len(plan['publish'])} new, {len(plan['bump'])} bump, {len(plan['skip'])} skip")
PY

# --- Execute phase ---
python3 - "$ROOT" "$TOKEN" <<'PY'
import json
import re
import subprocess
import sys
from pathlib import Path

root = Path(sys.argv[1])
token = sys.argv[2]
plan = json.loads((root / "artifacts" / "publish-plan.json").read_text())
feed_url = "https://nuget.pkg.github.com/Heretical-Solutions/index.json"
output_dir = root / "artifacts" / "packages"
output_dir.mkdir(parents=True, exist_ok=True)
commit = subprocess.check_output(["git", "-C", str(root), "rev-parse", "HEAD"], text=True).strip()

published = failed = 0

def build_and_push(pkg_id, project_rel, ver):
    global published, failed
    csproj = root / project_rel
    r = subprocess.run(
        ["dotnet", "pack", str(csproj), "--configuration", "Release",
         "--output", str(output_dir), f"-p:RepositoryCommit={commit}",
         "-p:RestoreForceEvaluate=true"],
        capture_output=True, text=True,
    )
    if r.returncode != 0:
        print(f"  BUILD FAILED {pkg_id}: {r.stderr[:300]}")
        failed += 1
        return
    r = subprocess.run(
        ["dotnet", "nuget", "push", str(output_dir / f"{pkg_id}.{ver}.nupkg"),
         "--source", feed_url, "--api-key", token, "--skip-duplicate"],
        capture_output=True, text=True,
    )
    if r.returncode == 0:
        print(f"  ✓ published {pkg_id} v{ver}")
        published += 1
    elif "409" in r.stderr or "already exists" in r.stderr.lower():
        print(f"  ⊘ already on feed {pkg_id} v{ver}")
        published += 1
    else:
        print(f"  ✗ push failed {pkg_id}: {r.stderr[:200]}")
        failed += 1

for item in plan["publish"]:
    print(f"\n=== NEW: {item['id']} v{item['version']} ===")
    build_and_push(item["id"], item["project"], item["version"])

for item in plan["bump"]:
    print(f"\n=== BUMP: {item['id']} {item['from']} -> {item['to']} ===")
    csproj = root / item["project"]
    content = csproj.read_text()
    content = re.sub(r"<Version>[^<]*</Version>", f"<Version>{item['to']}</Version>", content)
    csproj.write_text(content)
    build_and_push(item["id"], item["project"], item["to"])

# Update feed-state with commit SHAs
state_file = root / "packaging" / "feed-state.json"
state_file.write_text(json.dumps(plan["state"], indent=2) + "\n")

print(f"\n=== Summary ===")
print(f"Published: {published}")
print(f"Skipped:   {len(plan['skip'])}")
print(f"Failed:    {failed}")
print(f"feed-state.json updated ({len(plan['state'])} packages with commit SHAs)")

if failed > 0:
    sys.exit(1)
PY

printf '\nDone.\n'
