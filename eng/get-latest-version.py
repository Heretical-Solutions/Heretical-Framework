#!/usr/bin/env python3
"""Get the latest published version of a NuGet package from GitHub Packages feed."""
import json
import os
import sys
import urllib.request
import urllib.error

def get_latest_version(owner, package_id):
    """Query GitHub Packages API for the latest version of a package."""
    token = os.environ.get("GITHUB_TOKEN") or os.environ.get("HERETICAL_GITHUB_TOKEN")
    if not token:
        print("error: GITHUB_TOKEN required", file=sys.stderr)
        sys.exit(1)
    
    url = f"https://api.github.com/orgs/{owner}/packages/nuget/{package_id}/versions"
    req = urllib.request.Request(url, headers={
        "Authorization": f"Bearer {token}",
        "Accept": "application/vnd.github+json",
        "X-GitHub-Api-Version": "2022-11-28",
    })
    
    try:
        with urllib.request.urlopen(req, timeout=30) as response:
            versions = json.loads(response.read().decode())
            if not versions:
                return None
            # Return the first version (API returns newest first)
            return versions[0].get("name")
    except urllib.error.HTTPError as e:
        if e.code == 404:
            return None  # Package not found
        print(f"HTTP {e.code} for {package_id}", file=sys.stderr)
        return None
    except Exception as e:
        print(f"error checking {package_id}: {e}", file=sys.stderr)
        return None

if __name__ == "__main__":
    if len(sys.argv) != 2:
        print("Usage: get-latest-version.py <package_id>", file=sys.stderr)
        sys.exit(1)
    
    package_id = sys.argv[1]
    latest = get_latest_version("Heretical-Solutions", package_id)
    print(latest if latest else "null")
