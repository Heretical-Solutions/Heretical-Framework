#!/usr/bin/env python3
"""Rebuild feed-state.json by downloading published packages via curl and computing source hashes."""
import hashlib
import io
import json
import os
import subprocess
import sys
import tempfile
import urllib.request
import zipfile
from pathlib import Path

ROOT = Path(__file__).resolve().parents[1]
MANIFEST = ROOT / "packaging" / "release-manifest.json"
FEED_STATE = ROOT / "packaging" / "feed-state.json"

def get_latest_version(owner, package_id):
    token = os.environ.get("GITHUB_TOKEN") or os.environ.get("HERETICAL_GITHUB_TOKEN")
    if not token:
        return None
    url = f"https://api.github.com/orgs/{owner}/packages/nuget/{package_id}/versions"
    req = urllib.request.Request(url, headers={"Authorization": f"Bearer {token}", "Accept": "application/vnd.github+json"})
    try:
        with urllib.request.urlopen(req, timeout=30) as response:
            versions = json.loads(response.read().decode())
            if versions:
                return versions[0].get("name")
    except Exception:
        pass
    return None

def download_package_curl(owner, package_id, version):
    """Download .nupkg using curl (more reliable than urllib for GitHub Packages)."""
    token = os.environ.get("GITHUB_TOKEN") or os.environ.get("HERETICAL_GITHUB_TOKEN")
    if not token:
        return None
    
    pkg_lower = package_id.lower()
    url = f"https://nuget.pkg.github.com/{owner}/download/{pkg_lower}/{version}/{pkg_lower}.{version}.nupkg"
    
    with tempfile.NamedTemporaryFile(delete=False, suffix='.nupkg') as tmp:
        result = subprocess.run(
            ["curl", "-sL", "-o", tmp.name, "-H", f"Authorization: Bearer {token}", url],
            capture_output=True, text=True
        )
        
        if result.returncode != 0:
            os.unlink(tmp.name)
            return None
        
        # Check if file was actually downloaded (not an error page)
        size = os.path.getsize(tmp.name)
        if size < 100:  # Too small to be a real nupkg
            os.unlink(tmp.name)
            return None
        
        with open(tmp.name, 'rb') as f:
            data = f.read()
        os.unlink(tmp.name)
        return data

def compute_source_hash(nupkg_bytes):
    h = hashlib.sha256()
    with zipfile.ZipFile(io.BytesIO(nupkg_bytes)) as zf:
        for name in sorted(zf.namelist()):
            if any(name.endswith(ext) for ext in ['.cs', '.asmdef', '.json', '.props', '.targets', '.md']):
                h.update(zf.read(name))
    return h.hexdigest()

def main():
    manifest = json.loads(MANIFEST.read_text())
    packages = manifest["packages"]
    print(f"Rebuilding feed-state for {len(packages)} packages...")
    
    state = {}
    for i, pkg in enumerate(packages, 1):
        pkg_id = pkg["id"]
        print(f"[{i}/{len(packages)}] {pkg_id}...", end=" ", flush=True)
        
        latest_ver = get_latest_version("Heretical-Solutions", pkg_id)
        if not latest_ver:
            print("not on feed")
            continue
        
        nupkg_bytes = download_package_curl("Heretical-Solutions", pkg_id, latest_ver)
        if not nupkg_bytes:
            print(f"download failed for {latest_ver}")
            continue
        
        src_hash = compute_source_hash(nupkg_bytes)
        state[pkg_id] = {"version": latest_ver, "hash": src_hash}
        print(f"{latest_ver} OK")
    
    FEED_STATE.write_text(json.dumps(state, indent=2) + "\n")
    print(f"\nWrote {len(state)} entries to {FEED_STATE}")

if __name__ == "__main__":
    main()
