#!/usr/bin/env python3
"""Validate that a GitHub Packages consumer restored Framework packages from GitHub."""
import json
from pathlib import Path
import sys

if len(sys.argv) < 4:
    raise SystemExit("Usage: verify-feed-consumer.py <assets.json> <source-uri> <expected-owner> [expected-package-id ...]")

assets_path, source_uri, owner, *expected_package_ids = sys.argv[1:]
assets = json.loads(Path(assets_path).read_text(encoding="utf-8"))
expected_source = f"https://nuget.pkg.github.com/{owner}/index.json"
if source_uri.rstrip("/").lower() != expected_source.lower():
    raise RuntimeError(f"Consumer did not use the expected GitHub owner: {source_uri}")
manifest = json.loads((Path(__file__).resolve().parents[1] / "packaging" / "release-manifest.json").read_text())
manifest_expected = {item["id"].lower(): item["version"] for item in manifest["packages"]}
expected = manifest_expected
if expected_package_ids:
    selected = {package_id.lower() for package_id in expected_package_ids}
    unknown = sorted(selected - manifest_expected.keys())
    if unknown:
        raise RuntimeError(f"Unknown expected package IDs: {', '.join(unknown)}")
    expected = {package_id: manifest_expected[package_id] for package_id in selected}
libraries = assets.get("libraries", {})
restored = {}
for name, library in libraries.items():
    if library.get("type") == "package":
        package_id, version = name.rsplit("/", 1)
        restored[package_id.lower()] = version
if restored != expected:
    raise RuntimeError(
        f"Restored package set/version mismatch. Expected {len(expected)} packages at the manifest version; got {restored}"
    )
for package_id in sorted(restored):
    if package_id not in expected:
        raise RuntimeError(f"Unexpected package: {package_id}")
print(f"GitHub consumer verified: {len(restored)} Framework packages restored from {source_uri}")
