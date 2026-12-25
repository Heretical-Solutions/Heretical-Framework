#!/usr/bin/env python3
"""Determine the next release version for the coordinated Framework train.

Two modes:
  --if-changed   Only bump if source files changed since the last tag.
                 Prints the next version if changes exist; prints nothing
                 (exit 0) if the tree is unchanged since the last tag.
  (default)      Always print the next version (unconditional bump).

The coordinated train uses a single version for all packages by design:
first-party dependencies use project references, so package versions follow
the referenced project version. Per-package versioning would break the
"one tag = one tested combination" guarantee the coordinated manifest exists
to provide. Unchanged packages are still republished on a bump, but a bump
only happens when something actually changed.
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
        version_tags = [t for t in tags if re.match(r'^v\d+\.\d+\.\d+', t)]
        return version_tags[0] if version_tags else None
    except subprocess.CalledProcessError:
        return None

def has_changes_since_tag(tag):
    """Check whether any tracked source file changed since the given tag."""
    if not tag:
        return True  # no tag yet -> treat as changed
    # Uncommitted changes count
    result = subprocess.run(
        ["git", "status", "--porcelain"],
        capture_output=True, text=True
    )
    if result.stdout.strip():
        return True
    # Committed changes since the tag
    result = subprocess.run(
        ["git", "diff", "--name-only", f"{tag}..HEAD"],
        capture_output=True, text=True
    )
    # Filter out version-only files (manifest + csproj version lines) so a
    # pure version bump doesn't count as a change.
    changed = [f for f in result.stdout.strip().split('\n') if f.strip()]
    meaningful = [
        f for f in changed
        if not (f.endswith('.csproj') or f == 'packaging/release-manifest.json')
    ]
    return bool(meaningful)

def parse_version(tag):
    """Parse a version tag into components."""
    version = tag.lstrip('v')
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
        match = re.match(r'^([a-z]+)\.(\d+)$', version['prerelease'])
        if match:
            label, num = match.groups()
            return f"{version['major']}.{version['minor']}.{version['patch']}-{label}.{int(num) + 1}"
        return f"{version['major']}.{version['minor']}.{version['patch'] + 1}-alpha.1"
    return f"{version['major']}.{version['minor']}.{version['patch'] + 1}"

def main():
    if_changed = "--if-changed" in sys.argv

    latest_tag = get_latest_tag()
    if not latest_tag:
        print("0.1.0-alpha.1")
        return

    if if_changed and not has_changes_since_tag(latest_tag):
        # No meaningful changes since the last tag; signal "nothing to publish"
        # by printing nothing and exiting 0.
        sys.exit(0)

    version = parse_version(latest_tag)
    print(bump_version(version))

if __name__ == "__main__":
    main()
