#!/usr/bin/env python3
"""Preview or apply a coordinated SemVer bump to all Framework packages.

This is the public-repository variant. It updates every package project's `<Version>`
and the release manifest together. First-party dependencies use project references, so
their package versions follow the referenced project version and need no separate edit.
No per-module provenance record exists in this repository. No Git commit, package
publication, tag, or external mutation is performed.
"""
import argparse
import json
from pathlib import Path
import re
import subprocess
import sys

ROOT = Path(__file__).resolve().parents[1]
SEMVER = re.compile(
    r"^(0|[1-9]\d*)\.(0|[1-9]\d*)\.(0|[1-9]\d*)"
    r"(?:-(?:0|[1-9]\d*|\d*[A-Za-z-][0-9A-Za-z-]*)"
    r"(?:\.(?:0|[1-9]\d*|\d*[A-Za-z-][0-9A-Za-z-]*))*)?"
    r"(?:\+[0-9A-Za-z-]+(?:\.[0-9A-Za-z-]+)*)?$"
)


def main():
    parser = argparse.ArgumentParser()
    parser.add_argument("version", help="New coordinated SemVer, e.g. 0.1.0-alpha.2")
    parser.add_argument("--write", action="store_true", help="Apply changes; default is preview only")
    args = parser.parse_args()
    if not SEMVER.fullmatch(args.version):
        raise SystemExit(f"Invalid SemVer 2.0 version: {args.version}")

    projects = sorted(ROOT.glob("modules/*/src/*/*.csproj"))
    if not projects:
        raise SystemExit("No package projects found")
    project_versions = {}
    for project in projects:
        text = project.read_text(encoding="utf-8")
        matches = re.findall(r"<Version(?:\s[^>]*)?>([^<]*)</Version>", text)
        if len(matches) != 1:
            raise SystemExit(f"Expected exactly one <Version> in {project}")
        project_versions[project] = matches[0]
    if len(set(project_versions.values())) != 1:
        raise SystemExit("Package projects do not currently share one coordinated version")

    manifest_path = ROOT / "packaging" / "release-manifest.json"
    manifest = json.loads(manifest_path.read_text(encoding="utf-8"))
    current = manifest["version"]
    if current == args.version:
        print(f"Coordinated version is already {current}; no changes needed")
        return
    print(f"Coordinated version: {current} -> {args.version}")
    for project in projects:
        print(f"  {project.relative_to(ROOT)}")
    if not args.write:
        print("Preview only. Re-run with --write after reviewing the intended version.")
        return

    for project, old_version in project_versions.items():
        text = project.read_text(encoding="utf-8")
        updated, count = re.subn(
            rf"(<Version(?:\s[^>]*)?>){re.escape(old_version)}(</Version>)",
            rf"\g<1>{args.version}\g<2>",
            text,
        )
        if count != 1:
            raise SystemExit(f"Failed to update exactly one version in {project}")
        project.write_text(updated, encoding="utf-8")

    for item in manifest["packages"]:
        item["version"] = args.version
    manifest["version"] = args.version
    manifest_path.write_text(
        json.dumps(manifest, indent=2, ensure_ascii=False) + "\n",
        encoding="utf-8",
    )
    subprocess.run(
        [sys.executable, str(ROOT / "eng" / "release-manifest.py"), "--write"],
        cwd=ROOT,
        check=True,
    )
    subprocess.run(
        [sys.executable, str(ROOT / "eng" / "release-manifest.py"), "--verify"],
        cwd=ROOT,
        check=True,
    )
    print(
        f"Updated {len(projects)} projects and the release manifest to {args.version}. "
        "Review the diff, run preflight, then commit before publishing."
    )


if __name__ == "__main__":
    main()
