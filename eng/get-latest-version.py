#!/usr/bin/env python3
"""Print the highest SEMVER version of a NuGet package on GitHub Packages (null when absent).

Fail closed on HTTP 401/403/500/network errors (never APPEARANCE as 'not on feed').
Usage: get-latest-version.py <package_id>
"""
import json
import os
import sys
from pathlib import Path

sys.dont_write_bytecode = True
sys.path.insert(0, str(Path(__file__).resolve().parent))
import release_semver as rs


def main() -> int:
    args = sys.argv[1:]
    if len(args) != 1 or args[0] in ("-h", "--help"):
        print("Usage: get-latest-version.py <package_id>", file=sys.stderr)
        return 0 if args and args[0].startswith("-h") else 2
    owner = os.environ.get("GITHUB_PACKAGES_OWNER", rs.DEFAULT_OWNER)
    try:
        token = rs.load_token(required=True)
        feed = rs.GitHubPackagesFeed(owner=owner, token=token)
        latest = feed.latest_version(args[0])
        print(json.dumps(latest))
        return 0
    except rs.ReleaseError as error:
        print(f"error: {rs.redact(error, [os.environ.get('GITHUB_TOKEN')])}", file=sys.stderr)
        return 2


if __name__ == "__main__":
    sys.exit(main())
