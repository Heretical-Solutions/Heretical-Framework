#!/usr/bin/env python3
"""Automatically bump the release version based on the latest git tag.

Finds the latest v* tag, increments the patch (or prerelease if it's an alpha/beta),
and outputs the new version. Used by CI to avoid manual version entry.
"""
import re
import subprocess
import sys

def get_latest_tag():
    """Get the latest semantic version tag."""
    try:
        result = subprocess.run(
            ["git", "tag", "--sort=-v:refname"],
            capture_output=True, text=True, check=True
        )
        tags = [t.strip() for t in result.stdout.strip().split('\n') if t.strip()]
        # Filter for v* tags
        version_tags = [t for t in tags if re.match(r'^v\d+\.\d+\.\d+', t)]
        return version_tags[0] if version_tags else None
    except subprocess.CalledProcessError:
        return None

def parse_version(tag):
    """Parse a version tag into components."""
    # Remove 'v' prefix
    version = tag.lstrip('v')
    # Split into base and prerelease
    if '-' in version:
        base, prerelease = version.split('-', 1)
    else:
        base, prerelease = version, None
    
    parts = base.split('.')
    if len(parts) != 3:
        raise ValueError(f"Invalid version format: {tag}")
    
    return {
        'major': int(parts[0]),
        'minor': int(parts[1]),
        'patch': int(parts[2]),
        'prerelease': prerelease
    }

def bump_version(version):
    """Increment the version appropriately."""
    if version['prerelease']:
        # If it's a prerelease like "alpha.1", increment the number
        match = re.match(r'^([a-z]+)\.(\d+)$', version['prerelease'])
        if match:
            label, num = match.groups()
            return f"{version['major']}.{version['minor']}.{version['patch']}-{label}.{int(num) + 1}"
        else:
            # Just increment patch if we can't parse prerelease
            return f"{version['major']}.{version['minor']}.{version['patch'] + 1}-alpha.1"
    else:
        # Regular version, increment patch
        return f"{version['major']}.{version['minor']}.{version['patch'] + 1}"

def main():
    latest_tag = get_latest_tag()
    if not latest_tag:
        # No tags yet, start at 0.1.0-alpha.1
        print("0.1.0-alpha.1")
        return
    
    version = parse_version(latest_tag)
    new_version = bump_version(version)
    print(new_version)

if __name__ == "__main__":
    main()
