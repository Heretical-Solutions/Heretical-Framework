#!/usr/bin/env python3
"""Discover and validate the Framework's coordinated package release manifest.

This is the public-repository variant. The public release manifest **default-includes
every module**: `--write` records every package project found under `modules/*/src/`.
A module is excluded from publication only **explicitly**, by listing its module
directory (one per line, `#` comments allowed) in `packaging/excluded-modules.txt`;
the promotion step writes that file when it is asked to exclude modules, and the
manifest is generated as every discovered package minus the recorded exclusions.
`--verify` fails if the manifest does not exactly match every discovered package
minus the recorded exclusions, so a module can never be dropped silently.
"""
import argparse
import json
from pathlib import Path
import xml.etree.ElementTree as ET

ROOT = Path(__file__).resolve().parents[1]
MANIFEST_PATH = ROOT / "packaging" / "release-manifest.json"
EXCLUSIONS_PATH = ROOT / "packaging" / "excluded-modules.txt"
EXPECTED_REPOSITORY = "https://github.com/Heretical-Solutions/Heretical-Framework"


def property_value(project, name):
    values = [
        element.text
        for element in project.getroot().iter()
        if element.tag.rsplit("}", 1)[-1] == name and element.text
    ]
    if len(values) != 1:
        raise RuntimeError(f"Expected one {name} in {project}")
    return values[0]


def load_exclusions():
    if not EXCLUSIONS_PATH.exists():
        return set()
    excluded = set()
    for line in EXCLUSIONS_PATH.read_text(encoding="utf-8").splitlines():
        line = line.split("#", 1)[0].strip()
        if line:
            excluded.add(line)
    return excluded


def discover(exclusions):
    entries = []
    for project in sorted(ROOT.glob("modules/*/src/*/*.csproj")):
        module_dir = project.relative_to(ROOT).parts[1]
        if module_dir in exclusions:
            continue
        document = ET.parse(project)
        entries.append(
            {
                "id": property_value(document, "PackageId"),
                "version": property_value(document, "Version"),
                "project": project.relative_to(ROOT).as_posix(),
            }
        )
    entries.sort(key=lambda item: item["id"].lower())
    if not entries:
        raise RuntimeError("No Framework package projects found")
    versions = sorted({item["version"] for item in entries})
    if len(versions) != 1:
        raise RuntimeError(f"Coordinated release requires one version: {versions}")
    return {
        "schemaVersion": 1,
        "version": versions[0],
        "owner": "Heretical-Solutions",
        "repository": EXPECTED_REPOSITORY,
        "packages": entries,
    }


def main():
    parser = argparse.ArgumentParser()
    parser.add_argument("--write", action="store_true")
    parser.add_argument("--verify", action="store_true")
    args = parser.parse_args()
    exclusions = load_exclusions()
    manifest = discover(exclusions)
    text = json.dumps(manifest, indent=2, ensure_ascii=False) + "\n"
    if args.verify:
        if not MANIFEST_PATH.exists() or MANIFEST_PATH.read_text(encoding="utf-8") != text:
            raise RuntimeError(
                "Release manifest is stale or inconsistent with the recorded exclusions. "
                f"Run {ROOT / 'eng' / 'release-manifest.py'} --write and review it."
            )
        scope = f" (excluding {len(exclusions)} module(s))" if exclusions else ""
        print(
            f"Release manifest verified: {len(manifest['packages'])} packages "
            f"at {manifest['version']}{scope}"
        )
    elif args.write:
        MANIFEST_PATH.parent.mkdir(parents=True, exist_ok=True)
        MANIFEST_PATH.write_text(text, encoding="utf-8")
        print(f"Wrote {MANIFEST_PATH}: {len(manifest['packages'])} packages at {manifest['version']}")
    else:
        print(text, end="")


if __name__ == "__main__":
    main()
