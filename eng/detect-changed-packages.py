#!/usr/bin/env python3
"""Detect which packages have changed since the last release tag.

Returns a JSON mapping of package_id -> "changed" for packages whose source
files (excluding version-only edits) differ from the latest v* tag.
Unchanged packages are omitted entirely.
"""
import json
import subprocess
import sys
from pathlib import Path

ROOT = Path(__file__).resolve().parents[1]

def get_latest_tag():
    result = subprocess.run(
        ["git", "tag", "--sort=-v:refname"],
        capture_output=True, text=True
    )
    if result.returncode != 0:
        return None
    tags = [t.strip() for t in result.stdout.strip().split('\n') if t.strip()]
    version_tags = [t for t in tags if t.startswith('v') and len(t.split('.')) >= 3]
    return version_tags[0] if version_tags else None

def get_changed_files(tag):
    """Get all files changed since the tag, plus uncommitted changes."""
    files = set()
    
    # Uncommitted changes
    result = subprocess.run(
        ["git", "status", "--porcelain"],
        capture_output=True, text=True, cwd=ROOT
    )
    for line in result.stdout.strip().split('\n'):
        if line.strip():
            # Format: XY filename
            parts = line.split(maxsplit=1)
            if len(parts) >= 2:
                files.add(parts[1].strip())
    
    # Committed changes since tag
    if tag:
        result = subprocess.run(
            ["git", "diff", "--name-only", f"{tag}..HEAD"],
            capture_output=True, text=True, cwd=ROOT
        )
        for line in result.stdout.strip().split('\n'):
            if line.strip():
                files.add(line.strip())
    
    return files

def is_version_only_change(filepath):
    """Check if this file only contains version number changes."""
    # Skip .csproj and manifest files that only changed version numbers
    if filepath.endswith('.csproj') or filepath == 'packaging/release-manifest.json':
        # Read the diff to check if it's version-only
        result = subprocess.run(
            ["git", "diff", "HEAD", "--", filepath],
            capture_output=True, text=True, cwd=ROOT
        )
        # If no diff against HEAD, it's already committed; check against tag
        if not result.stdout.strip() and get_latest_tag():
            result = subprocess.run(
                ["git", "diff", f"{get_latest_tag()}..HEAD", "--", filepath],
                capture_output=True, text=True, cwd=ROOT
            )
        
        # Check if all changed lines are version-related
        for line in result.stdout.split('\n'):
            if line.startswith('+') or line.startswith('-'):
                # Skip diff headers
                if line.startswith('+++') or line.startswith('---'):
                    continue
                # Check if it's a version change
                if '<Version>' in line or '"version"' in line:
                    continue
                # Otherwise it's a real change
                return False
        return True
    return False

def file_to_package(filepath):
    """Map a file path to its package ID."""
    # modules/Name/src/Package/Package.csproj -> Package
    # modules/Name/tests/Package.Tests/Package.Tests.csproj -> Package.Tests
    parts = filepath.split('/')
    if len(parts) >= 3 and parts[0] == 'modules':
        # Find the .csproj file
        for part in parts:
            if part.endswith('.csproj'):
                return part[:-7]  # Remove .csproj
    return None

def main():
    tag = get_latest_tag()
    changed_files = get_changed_files(tag)
    
    # Filter out version-only changes
    meaningful_files = [f for f in changed_files if not is_version_only_change(f)]
    
    # Map to packages
    changed_packages = set()
    for filepath in meaningful_files:
        pkg = file_to_package(filepath)
        if pkg:
            changed_packages.add(pkg)
    
    # Output JSON mapping
    result = {pkg: "changed" for pkg in sorted(changed_packages)}
    print(json.dumps(result, indent=2))

if __name__ == "__main__":
    main()
