#!/usr/bin/env python3
"""Version-aware, idempotent publication support for the GitHub Packages feed.

GitHub Packages versions are immutable, so re-pushing an already-published
version is a conflict rather than an update. This helper reads the versions that
are already published for each package in the coordinated release manifest and
decides, per package, whether the requested version must be published or can be
skipped. That makes a re-run idempotent and lets one manual run publish only the
versions that are genuinely new.

The decision is an explicit pre-check against the real feed (the GitHub
Packages REST API), not a reaction to a push error. Publication and ``--dry-run``
use the same decision function, so a dry run shows exactly which packages would
be published versus skipped.

The REST endpoint is ``GET https://api.github.com/orgs/{owner}/packages/nuget/
{package_name}/versions``. A package that has never been published returns HTTP
404 and is treated as "no published versions". A 401/403 means the credential is
missing, invalid, or lacks ``read:packages``; a real publication run fails closed
in that case rather than risk a duplicate push.

A credential is never printed. For offline and unit testing, set
``HERETICAL_FEED_STATE_FILE`` (or pass ``--feed-state-file``) to a JSON object
mapping package id (case-insensitive) to a list of published versions; a missing
id means "never published", and the optional ``"*"`` key supplies a default.
"""
import argparse
import json
import os
from pathlib import Path
import re
import subprocess
import sys
import urllib.error
import urllib.parse
import urllib.request

ROOT = Path(__file__).resolve().parents[1]
DEFAULT_MANIFEST = ROOT / "packaging" / "release-manifest.json"
DEFAULT_API_BASE = "https://api.github.com"
FEED_URL_TEMPLATE = "https://nuget.pkg.github.com/{owner}/index.json"
API_VERSION = "2022-11-28"

# GitHub Packages reports an immutable-version conflict variously as a 409, an
# HTTP conflict, or an "already exists" message; any of these is a benign skip.
_DUPLICATE_PATTERNS = re.compile(r"\b409\b|already exists|conflict", re.IGNORECASE)


class FeedError(RuntimeError):
    """A non-recoverable feed or push failure."""


class FeedAuthError(FeedError):
    """The feed rejected the credential (missing/invalid/insufficient scope)."""


def load_manifest(path):
    data = json.loads(Path(path).read_text(encoding="utf-8"))
    if "packages" not in data or "version" not in data:
        raise FeedError(f"Malformed release manifest: {path}")
    return data


def normalize_version(version):
    return str(version).strip().lower()


def decide(target_version, published_versions):
    """Return ``"skip"`` when the exact target version is already published."""
    published = {normalize_version(item) for item in published_versions or ()}
    return "skip" if normalize_version(target_version) in published else "publish"


def published_from_mock(mock, package_id, default_key="*"):
    """Look up a package's published versions in a mock feed mapping."""
    lowered = {str(key).lower(): value for key, value in (mock or {}).items()}
    versions = lowered.get(str(package_id).lower())
    if versions is None:
        versions = lowered.get(default_key, [])
    return {str(item) for item in (versions or [])}


def _next_link(link_header):
    if not link_header:
        return None
    for part in link_header.split(","):
        sections = part.split(";")
        if len(sections) >= 2 and 'rel="next"' in sections[1]:
            return sections[0].strip().strip("<>")
    return None


def versions_url(api_base, owner, package_id):
    quoted = urllib.parse.quote(package_id, safe="")
    base = api_base.rstrip("/")
    return f"{base}/orgs/{owner}/packages/nuget/{quoted}/versions?state=active&per_page=100"


def _http_get_json(url, token, timeout=45):
    headers = {
        "Authorization": f"Bearer {token}",
        "Accept": "application/vnd.github+json",
        "X-GitHub-Api-Version": API_VERSION,
        "User-Agent": "Heretical-Framework-Release",
    }
    request = urllib.request.Request(url, headers=headers, method="GET")
    try:
        with urllib.request.urlopen(request, timeout=timeout) as response:
            return json.load(response), response.headers.get("Link")
    except urllib.error.HTTPError as error:
        if error.code == 404:
            return None, None
        if error.code in (401, 403):
            raise FeedAuthError(
                "GitHub Packages API denied feed access (HTTP "
                f"{error.code}); use a classic PAT with read:packages "
                "(write:packages includes read)"
            )
        raise FeedError(f"GitHub Packages API error HTTP {error.code}")
    except urllib.error.URLError as error:
        raise FeedError(f"GitHub Packages API unreachable: {error.reason}")


def collect_versions(first_url, fetch):
    """Follow pagination from ``first_url`` using ``fetch(url)->(items, link)``."""
    versions = set()
    url = first_url
    while url:
        items, link = fetch(url)
        if items is None:
            return versions
        if not isinstance(items, list):
            raise FeedError("Unexpected GitHub Packages API response shape")
        for item in items:
            name = item.get("name") if isinstance(item, dict) else None
            if name:
                versions.add(str(name))
        url = _next_link(link)
    return versions


def query_published_versions(package_id, owner, token, api_base=DEFAULT_API_BASE):
    url = versions_url(api_base, owner, package_id)
    return collect_versions(url, lambda target: _http_get_json(target, token))


def is_duplicate_conflict(output):
    return bool(_DUPLICATE_PATTERNS.search(output or ""))


def _redact(text, token):
    if token and text:
        return text.replace(token, "[redacted]")
    return text


def push_package(nupkg, feed_url, token, runner=subprocess.run):
    command = [
        "dotnet", "nuget", "push", str(nupkg),
        # GitHub Packages requires the classic PAT as the API key.
        # Never print the token or put it in a URL.
        "--source", feed_url,
        "--api-key", token,
        "--skip-duplicate",
    ]
    result = runner(command, capture_output=True, text=True)
    combined = (result.stdout or "") + (result.stderr or "")
    if result.returncode == 0:
        return "published", combined
    # A duplicate immutable version can still race a concurrent publish; treat
    # only a positively identified conflict as a skip, never a generic error.
    if is_duplicate_conflict(combined):
        return "skipped", combined
    raise FeedError(f"dotnet nuget push failed: {_redact(combined.strip(), token)}")


def _token_from_env():
    return os.environ.get("GITHUB_TOKEN") or os.environ.get("HERETICAL_GITHUB_TOKEN") or ""


def _resolve_query(owner, token, api_base, feed_state_file, dry_run, probe_id):
    """Return (published_fn, unverified, warning). published_fn(id)->set or None."""
    if feed_state_file:
        mock = json.loads(Path(feed_state_file).read_text(encoding="utf-8"))
        return (lambda package_id: published_from_mock(mock, package_id)), False, None
    if token:
        def query(package_id):
            return query_published_versions(package_id, owner, token, api_base)
        if dry_run and probe_id is not None:
            # Probe once so a bad credential degrades to a warning, not a crash.
            try:
                query(probe_id)
            except FeedAuthError as error:
                return (lambda package_id: None), True, str(error)
            except FeedError as error:
                return (lambda package_id: None), True, str(error)
        return query, False, None
    if dry_run:
        return (lambda package_id: None), True, (
            "no read:packages credential available; feed state not queried "
            "(set GITHUB_TOKEN or HERETICAL_FEED_STATE_FILE for an exact preview)"
        )
    raise FeedAuthError(
        "publication requires GITHUB_TOKEN (classic PAT with write:packages) "
        "to pre-check the feed"
    )


def main(argv=None):
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument("--manifest", default=str(DEFAULT_MANIFEST))
    parser.add_argument("--version", required=True)
    parser.add_argument("--owner")
    parser.add_argument("--feed-url")
    parser.add_argument("--api-base", default=os.environ.get("GITHUB_PACKAGES_API", DEFAULT_API_BASE))
    parser.add_argument("--feed-state-file", default=os.environ.get("HERETICAL_FEED_STATE_FILE"))
    parser.add_argument("--packages-dir")
    mode = parser.add_mutually_exclusive_group()
    mode.add_argument("--dry-run", action="store_true", help="Preview only; never push")
    mode.add_argument("--publish", action="store_true", help="Push the versions not yet published")
    args = parser.parse_args(argv)

    if not (args.dry_run or args.publish):
        parser.error("one of --dry-run or --publish is required")

    manifest = load_manifest(args.manifest)
    owner = args.owner or manifest.get("owner", "Heretical-Solutions")
    feed_url = args.feed_url or FEED_URL_TEMPLATE.format(owner=owner)
    packages_dir = Path(args.packages_dir) if args.packages_dir else ROOT / "artifacts" / "packages"
    version = args.version
    if version != manifest["version"]:
        raise FeedError(
            f"requested version {version} does not match manifest version "
            f"{manifest['version']}"
        )
    token = _token_from_env()

    probe_id = manifest["packages"][0]["id"] if manifest["packages"] else None
    published_fn, unverified, warning = _resolve_query(
        owner, token, args.api_base, args.feed_state_file, args.dry_run, probe_id
    )
    if warning:
        sys.stderr.write(f"warning: {warning}\n")

    counts = {"publish": 0, "skip": 0, "failed": 0}
    for item in manifest["packages"]:
        package_id = item["id"]
        nupkg = packages_dir / f"{package_id}.{version}.nupkg"
        try:
            if not nupkg.exists():
                raise FeedError(f"required package is missing: {nupkg}")
            published = published_fn(package_id)
            if unverified:
                decision = "publish"
            else:
                decision = decide(version, published)
        except FeedError as error:
            counts["failed"] += 1
            print(f"FAILED  {package_id} {version}: {error}")
            continue

        if decision == "skip":
            counts["skip"] += 1
            label = "would skip" if args.dry_run else "skipping"
            print(f"{label:>10}  {package_id} {version} (already published)")
            continue

        if args.dry_run:
            counts["publish"] += 1
            print(f"{'would publish':>10}  {package_id} {version}")
            continue

        try:
            outcome, output = push_package(nupkg, feed_url, token)
        except FeedError as error:
            counts["failed"] += 1
            print(f"FAILED  {package_id} {version}: {error}")
            continue
        if outcome == "skipped":
            counts["skip"] += 1
            print(f"{'skipping':>10}  {package_id} {version} (already published)")
        else:
            counts["publish"] += 1
            print(f"{'publishing':>10}  {package_id} {version}")

    if args.dry_run:
        summary = (
            f"Dry run (no upload): would-publish={counts['publish']} "
            f"would-skip={counts['skip']} failed={counts['failed']}"
        )
    else:
        summary = (
            f"Publish summary: publishing={counts['publish']} "
            f"skipping={counts['skip']} failed={counts['failed']}"
        )
    if unverified:
        summary += " (feed state unverified)"
    print(summary)
    return 1 if counts["failed"] else 0


if __name__ == "__main__":
    try:
        sys.exit(main())
    except FeedError as error:
        sys.stderr.write(f"error: {error}\n")
        sys.exit(2)
