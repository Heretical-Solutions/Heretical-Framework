#!/usr/bin/env bash
# One-time initial publish of all packages in the manifest.
# Use this when the feed is missing packages that are in the manifest.
set -euo pipefail

ROOT="$(cd -- "$(dirname -- "${BASH_SOURCE[0]}")/.." && pwd -P)"
MANIFEST="$ROOT/packaging/release-manifest.json"
VERSION=$(python3 -c "import json; print(json.load(open('$MANIFEST'))['version'])")

printf 'Initial publish: %s packages at version %s\n' \
  "$(python3 -c "import json; print(len(json.load(open('$MANIFEST'))['packages']))")" \
  "$VERSION"

# Build all packages
printf '\nBuilding all packages...\n'
python3 - "$ROOT" "$VERSION" <<'PY'
import json
from pathlib import Path
import subprocess
import sys

root = Path(sys.argv[1])
version = sys.argv[2]
manifest = json.loads((root / "packaging/release-manifest.json").read_text(encoding="utf-8"))
commit = subprocess.check_output(["git", "-C", str(root), "rev-parse", "HEAD"], text=True).strip()
output = root / "artifacts" / "packages"
output.mkdir(parents=True, exist_ok=True)

for i, item in enumerate(manifest["packages"], 1):
    print(f"[{i}/{len(manifest['packages'])}] Packing {item['id']}...")
    subprocess.run(
        [
            "dotnet", "pack", str(root / item["project"]),
            "--configuration", "Release", "--output", str(output),
            f"-p:RepositoryCommit={commit}",
            "-p:RestoreForceEvaluate=true",
        ],
        check=True,
        capture_output=True,
    )

print(f"Built {len(manifest['packages'])} packages at {version}")
PY

# Publish all packages
printf '\nPublishing all packages...\n'
python3 - "$ROOT" "$VERSION" <<'PY'
import json
import os
from pathlib import Path
import subprocess
import sys

root = Path(sys.argv[1])
version = sys.argv[2]
manifest = json.loads((root / "packaging/release-manifest.json").read_text(encoding="utf-8"))
token = os.environ.get("GITHUB_TOKEN") or os.environ.get("HERETICAL_GITHUB_TOKEN") or ""
if not token:
    print("error: GITHUB_TOKEN required", file=sys.stderr)
    sys.exit(1)

feed_url = "https://nuget.pkg.github.com/Heretical-Solutions/index.json"
output = root / "artifacts" / "packages"

published = 0
skipped = 0
failed = 0

for i, item in enumerate(manifest["packages"], 1):
    pkg_id = item["id"]
    nupkg = output / f"{pkg_id}.{version}.nupkg"
    
    if not nupkg.exists():
        print(f"[{i}/{len(manifest['packages'])}] ERROR: {pkg_id} - package not found")
        failed += 1
        continue
    
    print(f"[{i}/{len(manifest['packages'])}] Publishing {pkg_id} v{version}...")
    result = subprocess.run(
        [
            "dotnet", "nuget", "push", str(nupkg),
            "--source", feed_url,
            "--api-key", token,
            "--skip-duplicate",
        ],
        capture_output=True,
        text=True,
    )
    
    if result.returncode == 0:
        published += 1
        print(f"  ✓ Published")
    elif "409" in result.stderr or "already exists" in result.stderr.lower():
        skipped += 1
        print(f"  ⊘ Skipped (already published)")
    else:
        failed += 1
        print(f"  ✗ Failed: {result.stderr[:200]}")

print(f"\n=== Summary ===")
print(f"Published: {published}")
print(f"Skipped: {skipped}")
print(f"Failed: {failed}")
print(f"Total: {len(manifest['packages'])}")

if failed > 0:
    sys.exit(1)
PY

printf '\n✓ Initial publish complete\n'
