#!/usr/bin/env python3
"""Per-package versioned publication.

For each package in the release manifest:
1. Detect if its source files changed since the last published version
2. If changed: bump its version, rebuild, publish
3. If unchanged: skip (keep old version on the feed)

This avoids republishing all 248 packages when only a few changed.
"""
import json
import subprocess
import sys
from pathlib import Path

ROOT = Path(__file__).resolve().parents[1]
MANIFEST = ROOT / "packaging" / "release-manifest.json"

def get_latest_tag():
    # Fetch tags first (CI clones may be shallow)
    subprocess.run(["git", "fetch", "--tags"], capture_output=True, text=True, cwd=ROOT)
    
    result = subprocess.run(
        ["git", "tag", "--sort=-v:refname"],
        capture_output=True, text=True
    )
    if result.returncode != 0:
        return None
    tags = [t.strip() for t in result.stdout.strip().split('\n') if t.strip()]
    version_tags = [t for t in tags if t.startswith('v')]
    return version_tags[0] if version_tags else None

def package_has_changes(package_id, tag):
    """Check if this package's files changed since the tag."""
    # Find all files under modules/*/src/*package_id*/
    result = subprocess.run(
        ["git", "diff", "--name-only", f"{tag}..HEAD", "--", f"modules/*/src/*{package_id}*"],
        capture_output=True, text=True, cwd=ROOT
    )
    changed = [f for f in result.stdout.strip().split('\n') if f.strip()]
    
    # Also check uncommitted changes
    result = subprocess.run(
        ["git", "status", "--porcelain", "--", f"modules/*/src/*{package_id}*"],
        capture_output=True, text=True, cwd=ROOT
    )
    changed.extend([f.split()[-1] for f in result.stdout.strip().split('\n') if f.strip()])
    
    # Filter out version-only changes (csproj version lines)
    meaningful = []
    for filepath in changed:
        if filepath.endswith('.csproj'):
            # Check if it's just a version change
            result = subprocess.run(
                ["git", "diff", f"{tag}..HEAD", "--", filepath],
                capture_output=True, text=True, cwd=ROOT
            )
            lines = [l for l in result.stdout.split('\n') if l.startswith('+') or l.startswith('-')]
            lines = [l for l in lines if not l.startswith('+++') and not l.startswith('---')]
            version_only = all('<Version>' in l or '"version"' in l for l in lines)
            if not version_only:
                meaningful.append(filepath)
        else:
            meaningful.append(filepath)
    
    return bool(meaningful)

def bump_package_version(package_id, current_version):
    """Increment the patch version for a single package."""
    parts = current_version.split('.')
    if len(parts) != 3:
        raise ValueError(f"Invalid version: {current_version}")
    major, minor, patch = parts
    new_patch = int(patch) + 1
    return f"{major}.{minor}.{new_patch}"

def main():
    tag = get_latest_tag()
    if not tag:
        print("error: no git tags found", file=sys.stderr)
        sys.exit(1)
    
    manifest = json.loads(MANIFEST.read_text())
    packages = manifest["packages"]
    
    changed = []
    unchanged = []
    
    for pkg in packages:
        pkg_id = pkg["id"]
        if package_has_changes(pkg_id, tag):
            changed.append(pkg_id)
        else:
            unchanged.append(pkg_id)
    
    print(f"Changed packages: {len(changed)}")
    for pkg_id in changed:
        print(f"  {pkg_id}")
    
    print(f"\nUnchanged packages: {len(unchanged)}")
    if len(unchanged) <= 10:
        for pkg_id in unchanged:
            print(f"  {pkg_id}")
    else:
        print(f"  ... and {len(unchanged) - 10} more")
    
    # Output JSON for the publish script
    result = {
        "changed": changed,
        "unchanged": unchanged,
        "tag": tag
    }
    output_dir = ROOT / "artifacts"
    output_dir.mkdir(parents=True, exist_ok=True)
    (output_dir / "package-changes.json").write_text(json.dumps(result, indent=2))

if __name__ == "__main__":
    main()
