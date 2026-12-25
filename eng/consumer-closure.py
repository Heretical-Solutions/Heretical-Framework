#!/usr/bin/env python3
"""Derive the first-party package closure of a consumer project.

The consumer's expected dependency closure is computed from the real dependency
graph instead of a hand-maintained list, so it cannot drift when the graph
changes. It reads the consumer project's direct ``PackageReference`` IDs, maps
each to its package project through ``packaging/release-manifest.json``, and then
walks the modules' ``ProjectReference`` edges transitively. A ``ProjectReference``
is a package dependency of the packed parent (unless it carries ``PrivateAssets``
that includes ``all``), so this is exactly the first-party NuGet closure of the
consumer.

Emits one package ID per line, sorted, for use as the ``check-consumer.py``
expected set. Exits non-zero if a directly referenced package is not in the
manifest, or if a reachable package-shaped project is missing from it, so a
drifted manifest fails loudly instead of silently shrinking the closure.
"""
import argparse
import json
from pathlib import Path
import xml.etree.ElementTree as ET

ROOT = Path(__file__).resolve().parents[1]
MANIFEST_PATH = ROOT / "packaging" / "release-manifest.json"


def _localname(tag):
    return tag.rsplit("}", 1)[-1]


def _private_assets_all(element):
    for child in element:
        if _localname(child.tag) == "PrivateAssets":
            return "all" in (child.text or "").lower()
    return False


def _project_references(project_path):
    root = ET.parse(project_path).getroot()
    references = []
    for element in root.iter():
        if _localname(element.tag) != "ProjectReference":
            continue
        include = element.get("Include")
        if include and not _private_assets_all(element):
            references.append(include)
    return references


def direct_package_ids(consumer_path):
    root = ET.parse(consumer_path).getroot()
    ids = []
    for element in root.iter():
        if _localname(element.tag) == "PackageReference":
            include = element.get("Include")
            if include:
                ids.append(include)
    if not ids:
        raise RuntimeError(f"No PackageReference entries found in {consumer_path}")
    return ids


def derive_closure(direct_ids, root=ROOT, manifest_path=MANIFEST_PATH):
    manifest = json.loads(Path(manifest_path).read_text(encoding="utf-8"))
    id_to_project = {
        entry["id"]: (Path(root) / entry["project"]).resolve()
        for entry in manifest["packages"]
    }
    project_to_id = {project: package_id for package_id, project in id_to_project.items()}
    closure = set()
    stack = []
    for package_id in direct_ids:
        if package_id not in id_to_project:
            raise RuntimeError(
                f"Directly referenced package {package_id} is not in the release manifest"
            )
        stack.append(package_id)
    while stack:
        package_id = stack.pop()
        if package_id in closure:
            continue
        project_path = id_to_project[package_id]
        closure.add(package_id)
        for reference in _project_references(project_path):
            target = (project_path.parent / reference).resolve()
            target_id = project_to_id.get(target)
            if target_id is not None:
                if target_id not in closure:
                    stack.append(target_id)
                continue
            try:
                relative = target.relative_to(Path(root)).as_posix()
            except ValueError:
                continue
            parts = relative.split("/")
            if len(parts) == 5 and parts[0] == "modules" and parts[2] == "src":
                raise RuntimeError(
                    f"Package project {relative} referenced by {package_id} is not in the "
                    "release manifest (module excluded?)"
                )
    return sorted(closure)


def main():
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument("consumer_project", help="Path to the consumer .csproj")
    parser.add_argument("--manifest", default=str(MANIFEST_PATH))
    args = parser.parse_args()
    closure = derive_closure(
        direct_package_ids(Path(args.consumer_project).resolve()),
        root=ROOT,
        manifest_path=Path(args.manifest),
    )
    for package_id in closure:
        print(package_id)


if __name__ == "__main__":
    main()
