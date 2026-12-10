#!/usr/bin/env python3
"""Verify the exact first-party package closure of a clean consumer."""
import json
from pathlib import Path
import sys

assets_path = Path(sys.argv[1])
expected = set(sys.argv[2:])
if not expected:
    raise RuntimeError("Provide the expected package IDs")
assets = json.loads(assets_path.read_text(encoding="utf-8"))
manifest_path = Path(__file__).resolve().parents[1] / "packaging" / "release-manifest.json"
expected_version = json.loads(manifest_path.read_text(encoding="utf-8"))["version"]
actual = {
    name.rsplit("/", 1)[0]
    for name, library in assets["libraries"].items()
    if library["type"] == "package"
}
if actual != expected:
    raise RuntimeError(
        f"Unexpected consumer package closure: {sorted(actual)}; expected {sorted(expected)}"
    )
for name, library in assets["libraries"].items():
    if library["type"] == "package" and name.rsplit("/", 1)[1] != expected_version:
        raise RuntimeError(f"Unexpected package version: {name}")
print(f"Consumer dependency closure verified: {', '.join(sorted(actual))}")
