#!/usr/bin/env bash
# Per-package publication driven by feed state + source hashes. No git tags.
#
# For each package in the manifest:
#   - Not published on the feed            -> publish at the manifest version (alpha.1)
#   - Published and source unchanged       -> skip
#   - Published and source changed         -> bump its version, publish
#
# "Published" is verified against the actual feed (flat-container download
# endpoint). "Source changed" is decided by comparing the project's current
# source hash against packaging/feed-state.json, a committed record of the
# source hash at each package's last publish. The script updates that record.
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

printf 'Publish pipeline: %s packages, manifest version %s\n' \
  "$(python3 -c "import json; print(len(json.load(open('$MANIFEST'))['packages']))")" \
  "$VERSION"

# --- Plan phase: decide publish / skip / bump for every package ---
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

def source_hash(project_path):
    """Hash all source files that affect the package (cs, asmdef, json, etc)."""
    h = hashlib.sha256()
    # Hash all code and config files, excluding build output
    exclude_dirs = {'.git', 'bin', 'obj', 'artifacts'}
    for f in sorted(project_path.rglob("*")):
        if f.is_file() and not any(part in exclude_dirs for part in f.parts):
            # Only hash text files that affect compilation/packaging
            if f.suffix in {'.cs', '.asmdef', '.json', '.props', '.targets', '.rsp', '.md', '.txt'}:
                h.update(f.read_bytes())
    return h.hexdigest()

def on_feed(pkg_id, ver):
    r = subprocess.run(
        ["python3", str(check), "Heretical-Solutions", pkg_id, ver],
        capture_output=True, text=True, env=os.environ,
    )
    return r.stdout.strip() == "exists"

def get_latest_version(pkg_id):
    """Get the latest published version of a package from the feed."""
    r = subprocess.run(
        ["python3", str(root / "eng" / "get-latest-version.py"), pkg_id],
        capture_output=True, text=True, env=os.environ,
    )
    ver = r.stdout.strip()
    return ver if ver and ver != "null" else None

plan = {"publish": [], "skip": [], "bump": [], "state": {}}

for i, pkg in enumerate(manifest["packages"], 1):
    pkg_id = pkg["id"]
    project = root / pkg["project"]
    cur_hash = source_hash(project)
    rec = state.get(pkg_id, {})
    rec_ver = rec.get("version")
    rec_hash = rec.get("hash")

    print(f"[{i}/{len(manifest['packages'])}] {pkg_id}", end=" ... ", flush=True)

    # Get the latest published version from the feed (not from our record)
    latest_feed_ver = get_latest_version(pkg_id)
    
    if latest_feed_ver:
        # Package exists on feed. Check if source changed since that version.
        # We don't have the old source hash, so we must assume it changed if
        # we have no record, or compare against our record if we do.
        if rec_ver and rec_hash == cur_hash and rec_ver == latest_feed_ver:
            print(f"SKIP (unchanged, at {latest_feed_ver})")
            plan["skip"].append(pkg_id)
            plan["state"][pkg_id] = {"version": latest_feed_ver, "hash": cur_hash}
        else:
            # Source changed or no record -> bump from the latest feed version
            parts = latest_feed_ver.split(".")
            new_ver = ".".join(parts[:2]) + "." + str(int(parts[2]) + 1) if len(parts) >= 3 and parts[2].isdigit() else latest_feed_ver + ".1"
            reason = "source changed" if rec_hash and rec_hash != cur_hash else "no record or version mismatch"
            print(f"BUMP ({latest_feed_ver} -> {new_ver}, {reason})")
            plan["bump"].append({"id": pkg_id, "project": pkg["project"], "from": latest_feed_ver, "to": new_ver})
            plan["state"][pkg_id] = {"version": new_ver, "hash": cur_hash}
    else:
        # Not published at all -> publish at the manifest version.
        print(f"NEW (publish at {version})")
        plan["publish"].append({"id": pkg_id, "project": pkg["project"], "version": version})
        plan["state"][pkg_id] = {"version": version, "hash": cur_hash}

plan_file = root / "artifacts" / "publish-plan.json"
plan_file.parent.mkdir(parents=True, exist_ok=True)
plan_file.write_text(json.dumps(plan, indent=2))

print(f"\nPlan: {len(plan['publish'])} new, {len(plan['bump'])} bump, {len(plan['skip'])} skip")
PY

# --- Execute phase: build + push per the plan, then update feed-state.json ---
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

# Update the committed feed-state record.
state_file = root / "packaging" / "feed-state.json"
state_file.write_text(json.dumps(plan["state"], indent=2) + "\n")

print(f"\n=== Summary ===")
print(f"Published: {published}")
print(f"Skipped:   {len(plan['skip'])}")
print(f"Failed:    {failed}")
print(f"feed-state.json updated ({len(plan['state'])} packages)")

if failed > 0:
    sys.exit(1)
PY

# Commit the updated feed-state record so the next run sees it.
if [[ -n "$(git -C "$ROOT" status --porcelain packaging/feed-state.json modules)" ]]; then
  git -C "$ROOT" add packaging/feed-state.json modules
  git -C "$ROOT" -c user.name="Heretical Framework CI" -c user.email="ci@heretical-solutions.com" \
    commit -m "chore: update feed-state.json after publication" || true
  
  # Configure git credentials for pushing (CI containers don't have them by default).
  if [[ -n "${GITHUB_TOKEN:-}" && -n "${GITHUB_ACTOR:-}" ]]; then
    git -C "$ROOT" remote set-url origin "https://${GITHUB_ACTOR}:${GITHUB_TOKEN}@github.com/Heretical-Solutions/Heretical-Framework.git"
  fi
  
  git -C "$ROOT" push origin "HEAD:${CI_COMMIT_BRANCH:-master}" || true
fi

printf '\nDone.\n'
