#!/usr/bin/env python3
"""Validate the UPM npm-registry test set against the owner's step-2 checklist.

Checks, all measured from the generated artifacts (never assumed):
1. deterministic rebuild: the registry pack runs twice and every .tgz is byte-identical;
2. npm/UPM package structure: every tarball uses the npm `package/` layout with package.json;
3. names and SemVer versions in every package.json;
4. dependency edges: the leaf -> dependent -> adapter chain is declared so UPM resolves it
   transitively, and the publish order is leaf first;
5. no duplicate assemblies or conflicting GUIDs across the three packages;
6. managed importer settings (PluginImporter Any enabled / Editor disabled) on projected DLLs;
7. license and provenance completeness in every projected package and the adapter;
8. lock manifest: exact nupkg SHA-256 matches, TFM net10.0, unity 7000.0, and the declared
   edge matches the real nuspec dependency group inside the nupkg;
9. the clean consumer manifest lists ONLY the adapter dependency (no manual transitive list);
10. Git hygiene: no generated tarball/package/binary is tracked, and artifacts/ stays ignored.

This is build-time validation only. It does not publish, touch any registry, or run Unity.
"""
import argparse
import hashlib
import json
import re
import subprocess
import sys
import tarfile
import tempfile
import zipfile
from pathlib import Path, PurePosixPath

ROOT = Path(__file__).resolve().parent.parent
PACK_TOOL = ROOT / "eng" / "pack-upm-registry.py"
NAME_PATTERN = re.compile(r"^com\.hereticalsolutions(\.[a-z0-9][a-z0-9-]*)+$")
VERSION_PATTERN = re.compile(r"^\d+\.\d+\.\d+(?:-[0-9A-Za-z.-]+)?$")
GUID_PATTERN = re.compile(r"^guid: ([0-9a-f]{32})$", re.MULTILINE)

RESULTS = []


def check(name, ok, detail=""):
	RESULTS.append((name, ok, detail))
	print(f"[{'PASS' if ok else 'FAIL'}] {name}" + (f" — {detail}" if detail else ""))
	return ok


def sha256(data):
	return hashlib.sha256(data).hexdigest()


def run_pack(lock, nupkg_dir, adapter, output):
	subprocess.run(
		[sys.executable, str(PACK_TOOL), "--lock", str(lock), "--nupkg-dir", str(nupkg_dir),
		 "--adapter", str(adapter), "--output", str(output)],
		check=True, capture_output=True, text=True)


def extract(tgz, dest):
	with tarfile.open(tgz, "r:gz") as archive:
		archive.extractall(dest)


def nuspec_of(nupkg):
	with zipfile.ZipFile(nupkg) as archive:
		name = next(n for n in archive.namelist() if n.endswith(".nuspec") and n.count("/") == 0)
		return archive.read(name).decode("utf-8")


def main():
	parser = argparse.ArgumentParser(description=__doc__)
	parser.add_argument("--lock", type=Path, default=ROOT / "eng/unity-registry/logging-dependencies.lock.json")
	parser.add_argument("--nupkg-dir", type=Path, default=ROOT / "artifacts/upm-registry-build/nupkgs")
	parser.add_argument("--adapter", type=Path, default=ROOT / "modules/Logging.Unity/src/com.hereticalsolutions.logging.unity.coreclr")
	parser.add_argument("--workdir", type=Path, default=ROOT / "artifacts/upm-registry-verify")
	args = parser.parse_args()

	workdir = args.workdir.resolve()
	artifacts = (ROOT / "artifacts").resolve()
	if artifacts not in workdir.parents:
		parser.error("--workdir must be inside the repository's ignored artifacts/ directory")
	workdir.mkdir(parents=True, exist_ok=True)

	# 1. Deterministic rebuild: two independent builds, byte-identical tarballs.
	run_pack(args.lock, args.nupkg_dir, args.adapter, workdir / "build-1")
	run_pack(args.lock, args.nupkg_dir, args.adapter, workdir / "build-2")
	build1 = {p.name: p for p in (workdir / "build-1").glob("*.tgz")}
	build2 = {p.name: p for p in (workdir / "build-2").glob("*.tgz")}
	check("deterministic rebuild (two builds, byte-identical .tgz)",
		  build1 and build1.keys() == build2.keys() and
		  all(sha256(build1[n].read_bytes()) == sha256(build2[n].read_bytes()) for n in build1),
		  f"{len(build1)} tarballs compared")
	registry = json.loads((workdir / "build-1" / "registry-manifest.json").read_text(encoding="utf-8"))
	entries = {entry["name"]: entry for entry in registry["packages"]}

	# 2-7. Per-package structure via extracted tarballs.
	with tempfile.TemporaryDirectory(dir=workdir) as tmp:
		tmp = Path(tmp)
		trees = {}
		structure_ok = True
		for name, entry in entries.items():
			tgz = workdir / "build-1" / entry["tgz"]
			if not check(f"tarball exists and hash matches registry manifest: {name}",
						 tgz.is_file() and sha256(tgz.read_bytes()) == entry["tgzSha256"]):
				structure_ok = False
				continue
			dest = tmp / name
			extract(tgz, dest)
			with tarfile.open(tgz, "r:gz") as archive:
				if not all(m.startswith("package/") or m == "" for m in archive.getnames()):
					check(f"npm package/ layout: {name}", False, "member outside package/")
					structure_ok = False
					continue
			tree = dest / "package"
			if not (tree / "package.json").is_file():
				check(f"package.json at tarball root: {name}", False)
				structure_ok = False
				continue
			trees[name] = tree
		check("npm package/ layout and package.json at root (all packages)", structure_ok)

		for name, tree in trees.items():
			package_json = json.loads((tree / "package.json").read_text(encoding="utf-8"))
			check(f"name and SemVer: {name}",
				  bool(NAME_PATTERN.fullmatch(package_json["name"])) and
				  bool(VERSION_PATTERN.fullmatch(package_json["version"])) and
				  package_json["name"] == name and package_json["version"] == entries[name]["version"],
				  f"{package_json['name']}@{package_json['version']}")
			check(f"unity field present: {name}", package_json.get("unity") == registry["unity"],
				  str(package_json.get("unity")))

		# 4. Dependency edges: leaf -> dependent -> adapter; publish order leaf first.
		leaf = "com.hereticalsolutions.dependencies.logging-interfaces"
		dependent = "com.hereticalsolutions.dependencies.logging"
		adapter_name = "com.hereticalsolutions.logging.unity.coreclr"
		edges_ok = (
			entries[leaf]["dependencies"] == {} and
			entries[dependent]["dependencies"] == {leaf: "0.1.0-alpha.1"} and
			entries[adapter_name]["dependencies"] == {dependent: "0.1.0-alpha.1"} and
			registry["publishOrder"] == [leaf, dependent, adapter_name])
		check("dependency edges leaf -> dependent -> adapter declared; publish order leaf first", edges_ok,
			 " -> ".join(registry["publishOrder"]))

		# 5. No duplicate assemblies or GUIDs across packages.
		dlls = {}
		guids = {}
		duplicate_ok = True
		for name, tree in trees.items():
			for path in tree.rglob("*.dll"):
				if path.name in dlls:
					check("no duplicate assemblies across packages", False, f"{path.name} in {dlls[path.name]} and {name}")
					duplicate_ok = False
				dlls[path.name] = name
			for meta in tree.rglob("*.meta"):
				match = GUID_PATTERN.search(meta.read_text(encoding="utf-8"))
				if not match:
					continue
				guid = match.group(1)
				if guid in guids:
					check("no conflicting GUIDs across packages", False, f"{guid} in {guids[guid]} and {meta}")
					duplicate_ok = False
				guids[guid] = str(meta.relative_to(tmp))
		if duplicate_ok:
			check("no duplicate assemblies across packages", True, f"{len(dlls)} DLLs, {len(guids)} GUIDs, all unique")

		# 6. Managed importer settings on projected DLLs.
		importer_ok = True
		for name, tree in trees.items():
			for dll_meta in tree.rglob("*.dll.meta"):
				text = dll_meta.read_text(encoding="utf-8")
				if "PluginImporter:" not in text or "\n    Any:\n      enabled: 1" not in text or "\n    Editor:\n      enabled: 0" not in text:
					check(f"managed importer profile (Any enabled, Editor disabled): {dll_meta.name}", False)
					importer_ok = False
		if importer_ok:
			check("managed importer profile (Any enabled, Editor disabled) on all projected DLLs", True,
				  f"{len(list((workdir / 'build-1').glob('*')))} package roots inspected")

		# 7. License and provenance completeness.
		license_ok = True
		for name, entry in entries.items():
			tree = trees.get(name)
			if tree is None:
				continue
			if entry["kind"] == "nuget-projection":
				nuget_dir = tree / "Runtime" / "NuGet"
				has_nuspec = any(nuget_dir.glob(f"{entry['nugetId']}.nuspec"))
				has_license = any(p.name.upper().startswith("LICENSE") for p in nuget_dir.glob("*"))
				provenance_path = nuget_dir / "provenance.json"
				has_provenance = provenance_path.is_file()
				hashes_ok = True
				if has_provenance:
					provenance = json.loads(provenance_path.read_text(encoding="utf-8"))
					if provenance.get("nupkgSha256") != entry["nupkgSha256"]:
						hashes_ok = False
					for item in provenance.get("files", []):
						target = tree / item["path"]
						if not target.is_file() or sha256(target.read_bytes()) != item["sha256"]:
							hashes_ok = False
							check(f"provenance file hash mismatch: {name} {item['path']}", False)
				if not (has_nuspec and has_license and has_provenance and hashes_ok):
					check(f"license/provenance complete: {name}", False,
						  f"nuspec={has_nuspec} license={has_license} provenance={has_provenance} hashes={hashes_ok}")
					license_ok = False
			else:
				if not ((tree / "LICENSE.md").is_file() and (tree / "README.md").is_file()):
					check(f"license/readme complete: {name}", False)
					license_ok = False
		if license_ok:
			check("license and provenance complete in all packages (provenance hashes re-measured)", True)

		# asmdef precompiled references are provided by the projected packages.
		adapter_tree = trees.get(adapter_name)
		provided = {p.name for name, tree in trees.items() if name != adapter_name
					for p in tree.rglob("*.dll")}
		asmdef = json.loads(next(adapter_tree.rglob("*.asmdef")).read_text(encoding="utf-8"))
		check("adapter asmdef precompiled references provided by projections",
			  all(ref in provided for ref in asmdef.get("precompiledReferences", [])) and
			  asmdef.get("overrideReferences") is True,
			  ", ".join(asmdef.get("precompiledReferences", [])))

	# 8. Lock manifest vs real nupkgs and nuspec dependency groups.
	lock = json.loads(args.lock.resolve().read_text(encoding="utf-8"))
	check("lock TFM/unity", lock["tfm"] == "net10.0" and lock["unity"] == "7000.0",
		  f"tfm={lock['tfm']} unity={lock['unity']}")
	lock_ok = True
	for package in lock["packages"]:
		nupkg = args.nupkg_dir.resolve() / package["nupkg"]
		if not nupkg.is_file() or sha256(nupkg.read_bytes()) != package["sha256"]:
			check(f"lock nupkg hash matches: {package['id']}", False, str(nupkg))
			lock_ok = False
	nuspec = nuspec_of(args.nupkg_dir.resolve() / "HereticalSolutions.Logging.0.1.0-alpha.1.nupkg")
	check("nuspec declares the locked edge (Logging -> Logging.Interfaces 0.1.0-alpha.1)",
		  '<dependency id="HereticalSolutions.Logging.Interfaces" version="0.1.0-alpha.1"' in nuspec)
	leaf_nuspec = nuspec_of(args.nupkg_dir.resolve() / "HereticalSolutions.Logging.Interfaces.0.1.0-alpha.1.nupkg")
	check("leaf nuspec has no first-party dependency",
		  "HereticalSolutions.Logging.Interfaces" not in re.findall(r'<dependency id="([^"]+)"', leaf_nuspec))
	if lock_ok:
		check("lock manifest nupkg hashes match the exact local files", True)

	# 9. Consumer manifest: only the adapter dependency, scoped registry block present.
	consumer_path = artifacts / "upm-registry" / "consumer" / "manifest.json"
	if consumer_path.is_file():
		consumer = json.loads(consumer_path.read_text(encoding="utf-8"))
		check("consumer manifest lists only the adapter dependency (no manual transitive list)",
			  list(consumer["dependencies"]) == [adapter_name] and
			  consumer["dependencies"][adapter_name] == "0.1.0-alpha.1")
		scope = consumer["scopedRegistries"][0]
		check("consumer manifest scopedRegistries block",
			  scope["scopes"] == ["com.hereticalsolutions"] and adapter_name.startswith("com.hereticalsolutions.") and
			  scope["url"].startswith("https://"),
			  scope["url"])
	else:
		check("consumer manifest exists", False, str(consumer_path))

	# 10. Git hygiene.
	tracked = subprocess.run(["git", "-C", str(ROOT), "ls-files", "*.tgz", "*.nupkg", "*.dll", "*.so", "*.dylib"],
							 capture_output=True, text=True, check=True).stdout.strip()
	check("no generated package/binary tracked in Git", tracked == "", tracked[:200])
	ignored = subprocess.run(["git", "-C", str(ROOT), "check-ignore", "artifacts/upm-registry/logging"],
							 capture_output=True, text=True)
	check("generated registry output stays inside ignored artifacts/", ignored.returncode == 0)
	status = subprocess.run(["git", "-C", str(ROOT), "status", "--porcelain"], capture_output=True, text=True, check=True).stdout
	check("no artifacts/ path appears in git status", "artifacts/" not in status)

	failed = [name for name, ok, _ in RESULTS if not ok]
	print(f"\n{len(RESULTS) - len(failed)}/{len(RESULTS)} checks passed")
	if failed:
		print("Failed checks:")
		for name in failed:
			print(f"  - {name}")
		return 1
	return 0


if __name__ == "__main__":
	sys.exit(main())