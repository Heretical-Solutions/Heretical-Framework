#!/usr/bin/env python3
"""Check whether an exact NuGet package version exists on GitHub Packages.

Exit codes: 0 = found; 1 = confirmed absent for this package; 2 = API/auth/usage error.
Usage: check-feed-version.py <owner> <package_id> <version>
"""
import os
import sys
from pathlib import Path

sys.dont_write_bytecode = True
sys.path.insert(0, str(Path(__file__).resolve().parent))
import release_semver as rs


def main() -> int:
    args = sys.argv[1:]
    if len(args) != 3:
        print("Usage: check-feed-version.py <owner> <package_id> <version>", file=sys.stderr)
        return 2
    owner, pkg_id, version = args
    try:
        token = rs.load_token(required=True)
        feed = rs.GitHubPackagesFeed(owner=owner, token=token)
        if not feed.versions_for(pkg_id):
            print(f"{pkg_id} is NOT on feed (no published versions)")
            return 1
        if feed.is_version_published(pkg_id, version):
            print(f"{pkg_id} {version} is on feed")
            return 0
        print(f"{pkg_id} {version} is NOT on feed (package exists at other versions)")
        return 1
    except rs.ReleaseError as error:
        print(f"error: {rs.redact(error, [os.environ.get('GITHUB_TOKEN')])}", file=sys.stderr)
        return 2


if __name__ == "__main__":
    sys.exit(main())
