#!/usr/bin/env python3
"""Discover and validate the Framework's package release manifest.

Per-package SemVer model:
- Each package entry stores its project's own `<Version>`. Pure per-package bumps
  may produce diverged versions across projects; one global uniform-version check is
  NOT imposed on them.
- Coordinated runs (`set-release-version.py`) unify all `<Version>`s to one version
  (still satisfies the exact entry `version` mirror).
- The top-level `"version"` summary is the shared version when uniform, otherwise
  the highest SemVer precedence version in the set.
"""
import argparse
import sys
sys.dont_write_bytecode = True

import json
from pathlib import Path
import xml.etree.ElementTree as ET

ROOT = Path(__file__).resolve().parents[1]
sys.path.insert(0, str(Path(__file__).resolve().parent))

import release_semver

MANIFEST_PATH = ROOT / "packaging" / "release-manifest.json"
EXCLUSIONS_PATH = ROOT / "packaging" / "excluded-modules.txt"

def load_exclusions():
    if not EXCLUSIONS_PATH.exists():
        return set()
    excluded = set()
    for line in EXCLUSIONS_PATH.read_text(encoding="utf-8").splitlines():
        line = line.split("#", 1)[0].strip()
        if line:
            excluded.add(line)
    return excluded

EXPECTED_REPOSITORY = 'https://github.com/Heretical-Solutions/Heretical-Framework'


def property_value(project, name):
    values = [
        element.text
        for element in project.getroot().iter()
        if isinstance(element.tag, str) and element.tag.rsplit("}", 1)[-1] == name and element.text
    ]
    if len(values) != 1:
        raise RuntimeError(f"Expected one {name} in {project}, found {len(values)}")
    return values[0].strip()

def discover(exclusions=None):
    excluded_set = set(exclusions or ())
    entries = []
    for project in sorted(ROOT.glob("modules/*/src/*/*.csproj")):
        module_dir = project.relative_to(ROOT).parts[1]
        if module_dir in excluded_set:
            continue
        document = ET.parse(project)
        entries.append(
            {
                "id": property_value(document, "PackageId"),
                "version": str(property_value(document, "Version")).strip(),
                "project": project.relative_to(ROOT).as_posix(),
            }
        )
    entries.sort(key=lambda item: item["id"].lower())
    if not entries:
        raise RuntimeError("No package projects found for release manifest")
    for entry in entries:
        release_semver.parse_semver_core(entry["version"])
    versions = [item["version"] for item in entries]
    # Per-package pipelines may leave mixed <Version>s across projects. Every item
    # still carries its exact project version; each `<PackageReference>` closure is
    # locked project-version precision, while the summary "version" keeps the
    # highest SemVer precedence version of the recorded train.
    top_version = versions[0] if len(set(versions)) == 1 else release_semver.clean_summary_version(versions)
    return {
        "schemaVersion": 1,
        "version": top_version,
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
    # Render exclusions variable for message
    exclusions_scope_count = len(exclusions)
    scope = f" (excluding {exclusions_scope_count} module(s))" if exclusions_scope_count else ""
    if args.verify:
        if not MANIFEST_PATH.exists() or MANIFEST_PATH.read_text(encoding="utf-8") != text:
            raise RuntimeError(
                "Release manifest is stale or inconsistent with project <Version>s. "
                f"Run {ROOT / 'eng' / 'release-manifest.py'} --write and review it."
            )
        print(
            f"Release manifest verified: {len(manifest['packages'])} packages "
            f"(summary version {manifest['version']}){scope}"
        )
    elif args.write:
        MANIFEST_PATH.parent.mkdir(parents=True, exist_ok=True)
        MANIFEST_PATH.write_text(text, encoding="utf-8")
        print(f"Wrote {MANIFEST_PATH}: {len(manifest['packages'])} packages (summary version {manifest['version']}){scope}")
    else:
        print(text, end="")


if __name__ == "__main__":
    main()
