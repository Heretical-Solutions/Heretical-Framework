#!/usr/bin/env python3
"""Inspect every release manifest entry at its own recorded version.

Supports mixed per-package versions (`item["version"]`) as well as a coordinated
default (`manifest["version"]`).
"""
import json
from pathlib import Path
import subprocess
import sys

ROOT = Path(__file__).resolve().parents[1]
MANIFEST_PATH = ROOT / "packaging" / "release-manifest.json"


def main():
    if not MANIFEST_PATH.exists():
        raise SystemExit(f"Missing release manifest: {MANIFEST_PATH}")
    manifest = json.loads(MANIFEST_PATH.read_text(encoding="utf-8"))
    packages_dir = ROOT / "artifacts" / "packages"
    modules = set()
    for item in manifest["packages"]:
        proj = Path(item["project"])
        if len(proj.parts) < 2 or proj.parts[0] != "modules":
            raise SystemExit(f"Unexpected project path in release manifest: {item['project']}")
        module = ROOT / "modules" / proj.parts[1]
        modules.add(module.name)
        expected_version = item.get("version") or manifest.get("version")
        package = packages_dir / f"{item['id']}.{expected_version}.nupkg"
        if not package.exists():
            raise SystemExit(f"Required package {item['id']} version {expected_version} is missing; pack the manifest first: {package}")
        subprocess.run(
            [sys.executable, str(ROOT / "eng" / "inspect-package.py"), str(package), str(module)],
            check=True,
        )
    print(f"Release package inspection passed: {len(manifest['packages'])} packages across {len(modules)} modules inspected.")


if __name__ == "__main__":
    main()
