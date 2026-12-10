#!/usr/bin/env python3
"""Build the UPM npm-registry test set: projected NuGet dependency packages plus a Unity adapter.

Sibling of pack-unity-dependencies.py, which already projects exact local .nupkg files into
deterministic UPM package folders and npm-layout .tgz tarballs. This tool adds the two pieces
the projection tool does not cover:

- the Unity adapter SOURCE package (package.json + asmdef + Runtime sources + retained .meta
  files), validated and packed to the same deterministic npm .tgz layout;
- registry-level artifacts: a publish-ordered registry manifest (leaf first) and an optional
  clean Unity consumer manifest carrying ONLY the scoped registry block and the single
  adapter dependency, so UPM must resolve the transitive graph itself.

Build-time only: reads the reviewed lock manifest and exact local .nupkg files. No feed
access, no latest-version resolution, no credentials. All generated output must stay inside
the repository's ignored artifacts/ directory; nothing generated is committed.
"""
import argparse
import hashlib
import importlib.util
import json
import re
from pathlib import Path

ROOT = Path(__file__).resolve().parent.parent
SPEC = importlib.util.spec_from_file_location("unity_packaging", ROOT / "eng" / "pack-unity-dependencies.py")
UP = importlib.util.module_from_spec(SPEC)
SPEC.loader.exec_module(UP)

BINARY_SUFFIXES = {".dll", ".so", ".dylib", ".a", ".bundle"}
GUID_PATTERN = re.compile(r"^guid: [0-9a-f]{32}$", re.MULTILINE)


def fail(message):
	raise ValueError(message)


def sha256(data):
	return hashlib.sha256(data).hexdigest()


def load_package_json(path):
	try:
		return json.loads(path.read_text(encoding="utf-8"))
	except json.JSONDecodeError as error:
		fail(f"Invalid package.json at {path}: {error}")


def validate_adapter(adapter_root, dependency_names):
	"""Validate the Unity adapter source package before packing it."""
	if not adapter_root.is_dir():
		fail(f"Adapter package folder not found: {adapter_root}")
	package_json_path = adapter_root / "package.json"
	if not package_json_path.is_file():
		fail("Adapter package.json is required at the package root")
	package_json = load_package_json(package_json_path)
	for key in ("name", "version", "unity", "dependencies"):
		if not isinstance(package_json.get(key), (str, dict)) or not package_json[key]:
			fail(f"Missing adapter package.json field: {key}")
	if not UP.NAME_PATTERN.fullmatch(package_json["name"]):
		fail(f"Invalid adapter UPM package name: {package_json['name']}")
	if not UP.VERSION_PATTERN.fullmatch(package_json["version"]):
		fail(f"Invalid adapter UPM package version: {package_json['version']}")
	dependencies = package_json["dependencies"]
	if not isinstance(dependencies, dict) or not dependencies:
		fail("The adapter must declare its direct dependency so UPM resolves the graph")
	for name, version in dependencies.items():
		if name not in dependency_names:
			fail(f"Adapter dependency is not a projected package in the lock: {name}")
		if not UP.VERSION_PATTERN.fullmatch(str(version)):
			fail(f"Invalid adapter dependency version for {name}: {version}")
	if not (adapter_root / "LICENSE.md").is_file():
		fail("Adapter LICENSE.md is required")
	if not (adapter_root / "README.md").is_file():
		fail("Adapter README.md is required")

	asmdefs = sorted(adapter_root.rglob("*.asmdef"))
	if len(asmdefs) != 1 or asmdefs[0].parent != adapter_root / "Runtime":
		fail("Exactly one asmdef directly under Runtime/ is required")
	asmdef = load_package_json(asmdefs[0])
	if not isinstance(asmdef.get("name"), str) or not asmdef["name"]:
		fail("Adapter asmdef requires a name")

	guid_seen = {}
	for path in sorted(adapter_root.rglob("*")):
		if not path.is_file():
			continue
		relative = path.relative_to(adapter_root).as_posix()
		if path.suffix.lower() in BINARY_SUFFIXES or path.suffix.lower() == ".nupkg":
			fail(f"Adapter packages must be source-only; binary found: {relative}")
		if path.suffix == ".meta":
			match = GUID_PATTERN.search(path.read_text(encoding="utf-8"))
			if not match:
				fail(f"Adapter .meta without a GUID: {relative}")
			guid = match.group(0)[6:]
			if guid in guid_seen:
				fail(f"Duplicate GUID in adapter: {guid} ({guid_seen[guid]} and {relative})")
			guid_seen[guid] = relative
			continue
		if not path.with_name(path.name + ".meta").is_file():
			fail(f"Adapter file without a sibling .meta: {relative}")
	return package_json, asmdefs[0], asmdef


def publish_order(entries):
	"""Topological order: a package is published only after every package it depends on."""
	order = []
	placed = set()
	remaining = list(entries)
	while remaining:
		progress = False
		for entry in list(remaining):
			if all(dep in placed for dep in entry["dependencies"]):
				order.append(entry["name"])
				placed.add(entry["name"])
				remaining.remove(entry)
				progress = True
		if not progress:
			fail("Dependency cycle among registry packages")
	return order


def main():
	parser = argparse.ArgumentParser(description=__doc__)
	parser.add_argument("--lock", type=Path, required=True, help="Reviewed lock manifest (schema 1)")
	parser.add_argument("--nupkg-dir", type=Path, required=True, help="Directory holding the exact local .nupkg files")
	parser.add_argument("--adapter", type=Path,
						default=ROOT / "modules/Logging.Unity/src/com.hereticalsolutions.logging.unity.coreclr",
						help="Unity adapter source package folder (default: the Logging.Unity module's UPM package root)")
	parser.add_argument("--output", type=Path, required=True, help="Output directory inside ignored artifacts/")
	parser.add_argument("--consumer-manifest", type=Path, default=None, help="Optional clean Unity consumer manifest.json to write")
	parser.add_argument("--registry-url", default=None)
	parser.add_argument("--registry-name", default="Heretical Solutions")
	parser.add_argument("--registry-scope", default=None, help="Comma-separated UPM scopes for the consumer manifest")
	args = parser.parse_args()

	lock_path = args.lock.resolve()
	manifest = json.loads(lock_path.read_text(encoding="utf-8"))
	UP.validate_manifest(manifest)
	nupkg_dir = args.nupkg_dir.resolve()
	if not nupkg_dir.is_dir():
		fail(f"NuGet directory not found: {nupkg_dir}")
	output = args.output.resolve()
	artifacts = (ROOT / "artifacts").resolve()
	if artifacts not in output.parents:
		parser.error("--output must be inside the repository's ignored artifacts/ directory")
	output.mkdir(parents=True, exist_ok=True)

	entries = []
	tarballs = []
	for package in manifest["packages"]:
		root = UP.project_package(package, manifest, nupkg_dir, output)
		tarball = UP.pack_tarball(root, output)
		tarballs.append(tarball)
		by_id = {p["id"]: p for p in manifest["packages"]}
		own = {by_id[d]["upmName"]: by_id[d]["upmVersion"] for d in package.get("dependencies", [])}
		entries.append({
			"name": package["upmName"],
			"version": package["upmVersion"],
			"kind": "nuget-projection",
			"nugetId": package["id"],
			"nugetVersion": package["version"],
			"nupkgSha256": package["sha256"],
			"tfm": manifest["tfm"],
			"tgz": tarball.name,
			"tgzSha256": sha256(tarball.read_bytes()),
			"dependencies": own,
		})

	adapter_root = args.adapter.resolve()
	dependency_names = {entry["name"] for entry in entries}
	package_json, asmdef_path, asmdef = validate_adapter(adapter_root, dependency_names)
	adapter_tgz = UP.pack_tarball(adapter_root, output)
	provided_dlls = set()
	for entry in entries:
		managed = output / entry["name"] / "Runtime" / "Plugins" / "Managed"
		if managed.is_dir():
			provided_dlls.update(path.name for path in managed.glob("*.dll"))
	for reference in asmdef.get("precompiledReferences", []):
		if reference not in provided_dlls:
			fail(f"asmdef precompiled reference is not provided by any projected dependency: {reference}")
	entries.append({
		"name": package_json["name"],
		"version": package_json["version"],
		"kind": "unity-adapter",
		"asmdef": asmdef["name"],
		"tgz": adapter_tgz.name,
		"tgzSha256": sha256(adapter_tgz.read_bytes()),
		"dependencies": package_json["dependencies"],
	})

	order = publish_order(entries)
	registry_manifest = {
		"schemaVersion": 1,
		"tfm": manifest["tfm"],
		"unity": manifest.get("unity", "7000.0"),
		"packages": sorted(entries, key=lambda entry: entry["name"]),
		"publishOrder": order,
	}
	(output / "registry-manifest.json").write_text(
		json.dumps(registry_manifest, indent=2) + "\n", encoding="utf-8")

	if args.consumer_manifest is not None:
		if not args.registry_url or not args.registry_scope:
			parser.error("--consumer-manifest requires --registry-url and --registry-scope")
		consumer = {
			"dependencies": {package_json["name"]: package_json["version"]},
			"scopedRegistries": [
				{
					"name": args.registry_name,
					"url": args.registry_url,
					"scopes": [scope.strip() for scope in args.registry_scope.split(",") if scope.strip()],
				}
			],
		}
		consumer_path = args.consumer_manifest.resolve()
		if artifacts not in consumer_path.parents:
			parser.error("--consumer-manifest must be inside the repository's ignored artifacts/ directory")
		consumer_path.parent.mkdir(parents=True, exist_ok=True)
		consumer_path.write_text(json.dumps(consumer, indent=2) + "\n", encoding="utf-8")

	for tarball in tarballs + [adapter_tgz]:
		print(f"UPM registry package: {tarball} ({sha256(tarball.read_bytes())})")
	print(f"Registry manifest: {output / 'registry-manifest.json'}")
	print(f"Publish order (leaf first): {' -> '.join(order)}")


if __name__ == "__main__":
	main()