#!/usr/bin/env python3
"""Check if a package version exists on the GitHub Packages feed.

Uses the same REST API endpoint as feed_versions.py:
  GET https://api.github.com/orgs/{owner}/packages/nuget/{package_name}/versions

This is the authoritative source. A package that has never been published
returns HTTP 404 and is treated as "no published versions".

Usage: check-feed-version.py <owner> <package_id> <version>
Prints one of: exists | missing | error
Exit code: 0 if exists, 1 if missing, 2 on error.
"""
import json
import os
import sys
import urllib.error
import urllib.parse
import urllib.request

API_VERSION = "2022-11-28"


def list_versions(owner, package_id, token):
    """List all versions of a package via the GitHub REST API."""
    quoted = urllib.parse.quote(package_id, safe="")
    url = f"https://api.github.com/orgs/{owner}/packages/nuget/{quoted}/versions?state=active&per_page=100"
    req = urllib.request.Request(url, headers={
        "Authorization": f"Bearer {token}",
        "Accept": "application/vnd.github+json",
        "X-GitHub-Api-Version": API_VERSION,
        "User-Agent": "Heretical-Framework-Publish",
    })
    with urllib.request.urlopen(req, timeout=30) as response:
        return json.loads(response.read().decode())


def check(owner, package_id, version, token):
    try:
        versions = list_versions(owner, package_id, token)
        for v in versions:
            if isinstance(v, dict) and v.get("name") == version:
                return "exists"
        return "missing"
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
