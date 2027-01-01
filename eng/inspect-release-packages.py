#!/usr/bin/env python3
"""Inspect every package in the coordinated release manifest before publication.

This is the public-repository variant. It reuses eng/inspect-package.py (the
self-contained per-package inspector) for each manifest package and fails closed if
a manifest package is missing or fails inspection. Source/target hash provenance is
verified in the private development repository, not here.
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
    version = manifest["version"]
    packages_dir = ROOT / "artifacts" / "packages"
    modules = {}
    for item in manifest["packages"]:
        project = Path(item["project"])
        if len(project.parts) < 2 or project.parts[0] != "modules":
            raise SystemExit(f"Unexpected project path in release manifest: {item['project']}")
        module = ROOT / "modules" / project.parts[1]
        if not module.is_dir():
            raise SystemExit(f"Manifest package has no module directory: {item['project']}")
        modules[module] = None
        package = packages_dir / f"{item['id']}.{version}.nupkg"
        if not package.exists():
            raise SystemExit(f"Required package is missing; pack the full manifest first: {package}")
        subprocess.run(
            [sys.executable, str(ROOT / "eng" / "inspect-package.py"), str(package), str(module)],
            check=True,
        )
    print(
        f"Release package inspection passed: {len(manifest['packages'])} packages across "
        f"{len(modules)} modules inspected."
    )


if __name__ == "__main__":
    main()
