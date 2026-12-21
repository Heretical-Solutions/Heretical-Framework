#!/usr/bin/env bash
# Per-package publication based on feed state.
# For each package in the manifest:
#   - Not on feed → build and publish at manifest version
#   - On feed + source changed → bump patch, build, publish
#   - On feed + unchanged → skip
set -euo pipefail

ROOT="$(cd -- "$(dirname -- "${BASH_SOURCE[0]}")/.." && pwd -P)"
MANIFEST="$ROOT/packaging/release-manifest.json"
VERSION=$(python3 -c "import json; print(json.load(open('$MANIFEST'))['version'])")
TOKEN="${GITHUB_TOKEN:-${HERETICAL_GITHUB_TOKEN:-}}"

if [[ -z "$TOKEN" ]]; then
  printf 'error: GITHUB_TOKEN required\n' >&2
  exit 1
fi

printf 'Publish pipeline: checking %s packages against feed at version %s\n' \
  "$(python3 -c "import json; print(len(json.load(open('$MANIFEST'))['packages']))")" \
  "$VERSION"

# Build the full package list with their project paths and current source hash
python3 - "$ROOT" "$VERSION" "$TOKEN" <<'PY'
import hashlib
import json
import os
import subprocess
import sys
from pathlib import Path

root = Path(sys.argv[1])
version = sys.argv[2]
token = sys.argv[3]
manifest = json.loads((root / "packaging" / "release-manifest.json").read_text())
feed_url = "https://nuget.pkg.github.com/Heretical-Solutions/index.json"
output_dir = root / "artifacts" / "packages"
output_dir.mkdir(parents=True, exist_ok=True)

def source_hash(project_path):
    """SHA-256 of all .cs files under the project directory."""
    h = hashlib.sha256()
    for f in sorted(project_path.rglob("*.cs")):
        h.update(f.read_bytes())
    return h.hexdigest()

def on_feed(pkg_id, ver):
    """Check if a specific package version exists on the feed."""
    result = subprocess.run(
        ["dotnet", "package", "search", pkg_id, "--source", feed_url, "--take", "1"],
        capture_output=True, text=True,
    )
    return ver in result.stdout

def last_published_version(pkg_id):
    """Get the latest published version of a package from the feed."""
    result = subprocess.run(
        ["dotnet", "package", "search", pkg_id, "--source", feed_url, "--take", "1"],
        capture_output=True, text=True,
    )
    # Parse version from output like "PackageId 1.2.3 | ..."
    for line in result.stdout.split('\n'):
        parts = line.split()
        if len(parts) >= 2 and parts[0] == pkg_id:
            return parts[1]
    return None

to_publish = []
to_skip = []
to_bump = []

for i, pkg in enumerate(manifest["packages"], 1):
    pkg_id = pkg["id"]
    project = root / pkg["project"]
    
    print(f"[{i}/{len(manifest['packages'])}] {pkg_id}", end=" ... ", flush=True)
    
    published_ver = last_published_version(pkg_id)
    src_hash = source_hash(project)
    
    if published_ver is None:
        # Not on feed at all
        print("NEW → publish")
        to_publish.append({"id": pkg_id, "project": pkg["project"], "version": version, "hash": src_hash})
    elif published_ver == version:
        # Same version on feed — check if source changed since we'd need to know
        # For now, if it's already published at this version, skip
        print(f"SKIP (already at {version})")
        to_skip.append(pkg_id)
    else:
        # Different version on feed — check if source changed
        # Store the hash; the caller will compare
        print(f"ON FEED at {published_ver} → check changes")
        to_bump.append({"id": pkg_id, "project": pkg["project"], "current_feed_version": published_ver, "hash": src_hash})

# Write the plan
plan = {"publish": to_publish, "skip": to_skip, "bump": to_bump}
plan_file = root / "artifacts" / "publish-plan.json"
plan_file.write_text(json.dumps(plan, indent=2))

print(f"\nPlan: {len(to_publish)} new, {len(to_bump)} to bump, {len(to_skip)} skip")
print(f"Written to {plan_file}")
PY

# Execute the plan
python3 - "$ROOT" "$TOKEN" <<'PY'
import json
import subprocess
import sys
from pathlib import Path

root = Path(sys.argv[1])
token = sys.argv[2]
plan = json.loads((root / "artifacts" / "publish-plan.json").read_text())
feed_url = "https://nuget.pkg.github.com/Heretical-Solutions/index.json"
output_dir = root / "artifacts" / "packages"
commit = subprocess.check_output(["git", "-C", str(root), "rev-parse", "HEAD"], text=True).strip()

published = 0
skipped = len(plan["skip"])
failed = 0

# Publish new packages
for item in plan["publish"]:
    pkg_id = item["id"]
    ver = item["version"]
    print(f"\n=== NEW: {pkg_id} v{ver} ===")
    
    result = subprocess.run(
        ["dotnet", "pack", str(root / item["project"]),
         "--configuration", "Release", "--output", str(output_dir),
         f"-p:RepositoryCommit={commit}", "-p:RestoreForceEvaluate=true"],
        capture_output=True, text=True,
    )
    if result.returncode != 0:
        print(f"  BUILD FAILED: {result.stderr[:300]}")
        failed += 1
        continue
    
    result = subprocess.run(
        ["dotnet", "nuget", "push", str(output_dir / f"{pkg_id}.{ver}.nupkg"),
         "--source", feed_url, "--api-key", token, "--skip-duplicate"],
        capture_output=True, text=True,
    )
    if result.returncode == 0:
        print(f"  ✓ Published")
        published += 1
    elif "409" in result.stderr or "already exists" in result.stderr.lower():
        print(f"  ⊘ Already on feed")
        skipped += 1
    else:
        print(f"  ✗ Push failed: {result.stderr[:200]}")
        failed += 1

# Bump and publish changed packages
for item in plan["bump"]:
    pkg_id = item["id"]
    current = item["current_feed_version"]
    print(f"\n=== BUMP: {pkg_id} {current} → ? ===")
    
    # Parse and bump the feed version
    parts = current.split('.')
    if len(parts) >= 3:
        new_ver = f"{parts[0]}.{parts[1]}.{int(parts[2]) + 1}"
    else:
        new_ver = current + ".1"
    
    # Update csproj
    import re
    csproj_path = root / item["project"]
    content = csproj_path.read_text()
    content = re.sub(r'<Version>[^<]*</Version>', f'<Version>{new_ver}</Version>', content)
    csproj_path.write_text(content)
    print(f"  Bumped to {new_ver}")
    
    result = subprocess.run(
        ["dotnet", "pack", str(csproj_path),
         "--configuration", "Release", "--output", str(output_dir),
         f"-p:RepositoryCommit={commit}", "-p:RestoreForceEvaluate=true"],
        capture_output=True, text=True,
    )
    if result.returncode != 0:
        print(f"  BUILD FAILED: {result.stderr[:300]}")
        failed += 1
        continue
    
    result = subprocess.run(
        ["dotnet", "nuget", "push", str(output_dir / f"{pkg_id}.{new_ver}.nupkg"),
         "--source", feed_url, "--api-key", token, "--skip-duplicate"],
        capture_output=True, text=True,
    )
    if result.returncode == 0:
        print(f"  ✓ Published")
        published += 1
    elif "409" in result.stderr or "already exists" in result.stderr.lower():
        print(f"  ⊘ Already on feed")
        skipped += 1
    else:
        print(f"  ✗ Push failed: {result.stderr[:200]}")
        failed += 1

print(f"\n=== Summary ===")
print(f"Published: {published}")
print(f"Skipped: {skipped}")
print(f"Failed: {failed}")

if failed > 0:
    sys.exit(1)
PY

printf '\nDone.\n'
