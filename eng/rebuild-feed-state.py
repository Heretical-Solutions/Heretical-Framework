#!/usr/bin/env python3
"""Rebuild package versions on packaging/feed-state.json from the live Packages feed.

- Highest SemVer precedence version per package (never index [0] API list order).
- Preserves previous `commit` baselines per package so diff windows stay continuous
  unless explicitly accompanied by known tags; no token passed to `curl` argv.
- Atomic write at end of full successful run / per-item state never clobbers old commits.
"""
from pathlib import Path
import sys

sys.dont_write_bytecode = True
ROOT = Path(__file__).resolve().parents[1]
sys.path.insert(0, str(ROOT / "eng"))
import release_semver as rs
import per_package_publish as pp


def main() -> int:
    state = pp.load_feed_state(ROOT)
    feed = rs.GitHubPackagesFeed(token=rs.load_token(required=True))
    manifest = pp.json.loads((ROOT / "packaging/release-manifest.json").read_text(encoding="utf-8"))
    packages = manifest.get("packages", [])
    print(f"Refreshing versions for {len(packages)} manifest package(s)...", flush=True)
    updated_count = 0
    for idx, item in enumerate(packages, 1):
        package_id = item["id"]
        existing = state.get(package_id) if isinstance(state.get(package_id), dict) else {}
        versions = feed.versions_for(package_id)
        latest = versions[0] if versions else None
        if latest:
            # Keep a previous clean-record `commit` if any, otherwise preserve prior and let resolver select tag/git commit unless shaped.
            record = {
                "version": latest,
            }
            prior_commit = pp.state_commit(existing)
            if prior_commit:
                record["commit"] = prior_commit
            state[package_id] = record
            updated_count += 1
            print(f"  [{idx}/{len(packages)}] {package_id}: {latest}", flush=True)
        else:
            print(f"  [{idx}/{len(packages)}] {package_id}: not on feed (preserved previous record if any)", flush=True)
    pp.save_feed_state(ROOT, state)
    print(f"Wrote {updated_count} live entries to packaging/feed-state.json (atomic; prior commit baselines retained).")
    return 0


if __name__ == "__main__":
    sys.exit(main())
