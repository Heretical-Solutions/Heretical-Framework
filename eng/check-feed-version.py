#!/usr/bin/env python3
"""Check if a package version exists on the GitHub Packages feed.

Uses the flat-container download endpoint, which is the most reliable
existence check: HTTP 200 = exists, 404 = missing, 401/403 = auth problem.

Usage: check-feed-version.py <owner> <package_id> <version>
Prints one of: exists | missing | error
Exit code: 0 if exists, 1 if missing, 2 on error.
"""
import os
import sys
import urllib.request
import urllib.error


def check(owner, package_id, version, token):
    url = (
        f"https://nuget.pkg.github.com/{owner}/download/"
        f"{package_id.lower()}/{version}/{package_id.lower()}.{version}.nupkg"
    )
    req = urllib.request.Request(url, headers={"Authorization": f"Bearer {token}"})
    try:
        with urllib.request.urlopen(req, timeout=15) as response:
            return "exists" if response.status == 200 else "missing"
    except urllib.error.HTTPError as e:
        if e.code == 404:
            return "missing"
        if e.code in (401, 403):
            print(f"auth error ({e.code}) for {package_id}", file=sys.stderr)
            return "error"
        print(f"HTTP {e.code} for {package_id}", file=sys.stderr)
        return "error"
    except Exception as e:
        print(f"error checking {package_id}: {e}", file=sys.stderr)
        return "error"


def main():
    if len(sys.argv) != 4:
        print("Usage: check-feed-version.py <owner> <package_id> <version>", file=sys.stderr)
        sys.exit(2)

    owner, package_id, version = sys.argv[1], sys.argv[2], sys.argv[3]
    token = os.environ.get("GITHUB_TOKEN") or os.environ.get("HERETICAL_GITHUB_TOKEN")
    if not token:
        print("error: GITHUB_TOKEN required", file=sys.stderr)
        sys.exit(2)

    result = check(owner, package_id, version, token)
    print(result)
    sys.exit(0 if result == "exists" else (1 if result == "missing" else 2))


if __name__ == "__main__":
    main()
