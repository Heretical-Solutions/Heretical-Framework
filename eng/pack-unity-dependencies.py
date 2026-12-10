#!/usr/bin/env python3
"""Project exact local NuGet packages into deterministic UPM packages.

This is a build/packaging tool, not a Unity editor downloader or a NuGet resolver.
The lock manifest supplies the already-reviewed, complete dependency graph and hashes.
No package is fetched and no generated DLL/native library belongs in Git.
"""
import argparse
import gzip
import hashlib
import json
import re
import shutil
import tarfile
from pathlib import Path, PurePosixPath
import zipfile

SUPPORTED_TFMS = {"net10.0"}
# Only the RID exercised by the reviewed Linux editor experiment has a defined
# importer profile here. Expand this after actual Unity importer/consumer tests.
NATIVE_RIDS = {"linux-x64"}
NAME_PATTERN = re.compile(r"^com\.hereticalsolutions(\.[a-z0-9][a-z0-9-]*)+$")
PACKAGE_ID_PATTERN = re.compile(r"^[A-Za-z0-9][A-Za-z0-9_.-]*$")
VERSION_PATTERN = re.compile(r"^\d+\.\d+\.\d+(?:-[0-9A-Za-z.-]+)?$")


def fail(message):
    raise ValueError(message)


def sha256(data):
    return hashlib.sha256(data).hexdigest()


def safe_members(archive):
    for info in archive.infolist():
        path = PurePosixPath(info.filename)
        if path.is_absolute() or ".." in path.parts or "\\" in info.filename:
            fail(f"Unsafe package path: {info.filename}")
        if info.is_dir():
            continue
        yield info, path


def guid(upm_name, path):
    return sha256(f"HereticalSolutions.UPM:{upm_name}:{path}".encode())[:32]


def plugin_meta(upm_name, path, native=False):
    if native:
        # Explicit Linux x64 editor/player selection avoids Any-platform fallback.
        lines = [
            "    Any:", "      enabled: 0", "      settings: {}",
            "    Editor:", "      enabled: 1", "      settings:",
            "        DefaultValueInitialized: true", "        CPU: x86_64", "        OS: Linux",
            "    Linux64:", "      enabled: 1", "      settings:", "        CPU: x86_64",
        ]
    else:
        # Match the reviewed net10.0 editor experiment: Any-player enabled, no
        # duplicate editor assembly import. A real consumer must validate this.
        lines = [
            "    Any:", "      enabled: 1", "      settings: {}",
            "    Editor:", "      enabled: 0", "      settings:",
            "        DefaultValueInitialized: true",
        ]
    return "\n".join([
        "fileFormatVersion: 2", f"guid: {guid(upm_name, path)}", "PluginImporter:",
        "  externalObjects: {}", "  serializedVersion: 3", "  iconMap: {}",
        "  executionOrder: {}", "  defineConstraints: []", "  isPreloaded: 0",
        "  isOverridable: 0", "  isExplicitlyReferenced: 0", "  validateReferences: 1",
        "  platformData:", *lines,
        "  userData:", "  assetBundleName:", "  assetBundleVariant:", "",
    ])


def folder_meta(upm_name, path):
    return "\n".join([
        "fileFormatVersion: 2", f"guid: {guid(upm_name, path)}", "folderAsset: yes",
        "DefaultImporter:", "  externalObjects: {}", "  userData:",
        "  assetBundleName:", "  assetBundleVariant:", "",
    ])


def default_meta(upm_name, path):
    return "\n".join([
        "fileFormatVersion: 2", f"guid: {guid(upm_name, path)}",
        "DefaultImporter:", "  externalObjects: {}", "  userData:",
        "  assetBundleName:", "  assetBundleVariant:", "",
    ])


def validate_manifest(manifest):
    if manifest.get("schemaVersion") != 1:
        fail("Unsupported Unity dependency manifest schema")
    if manifest.get("tfm") not in SUPPORTED_TFMS:
        fail(f"TFM must be explicitly selected from {sorted(SUPPORTED_TFMS)}")
    packages = manifest.get("packages")
    if not isinstance(packages, list) or not packages:
        fail("A complete non-empty packages lock is required")
    ids = set()
    names = set()
    for package in packages:
        for key in ("id", "version", "sha256", "nupkg", "upmName", "upmVersion"):
            if not isinstance(package.get(key), str) or not package[key]:
                fail(f"Missing package lock field: {key}")
        if not PACKAGE_ID_PATTERN.fullmatch(package["id"]):
            fail(f"Unsafe NuGet package ID: {package['id']}")
        if package["id"] in ids or package["upmName"] in names:
            fail(f"Duplicate package lock entry: {package['id']}")
        ids.add(package["id"])
        names.add(package["upmName"])
        if not NAME_PATTERN.fullmatch(package["upmName"]):
            fail(f"Invalid UPM package name: {package['upmName']}")
        if not VERSION_PATTERN.fullmatch(package["upmVersion"]):
            fail(f"Invalid UPM package version: {package['upmVersion']}")
        if not re.fullmatch(r"[0-9a-f]{64}", package["sha256"]):
            fail(f"Invalid SHA-256 for {package['id']}")
        if len(package.get("rids", [])) != len(set(package.get("rids", []))):
            fail(f"Duplicate RID for {package['id']}")
        for rid in package.get("rids", []):
            if rid not in NATIVE_RIDS:
                fail(f"Unsupported native RID without a verified Unity importer profile: {rid}")
        for dependency in package.get("dependencies", []):
            if dependency == package["id"]:
                fail(f"Self-dependency: {dependency}")
    for package in packages:
        for dependency in package.get("dependencies", []):
            if dependency not in ids:
                fail(f"Missing locked dependency: {dependency}")
    state = {}
    def visit(package_id):
        if state.get(package_id) == 1:
            fail(f"Dependency cycle at {package_id}")
        if state.get(package_id) == 2:
            return
        state[package_id] = 1
        package = next(p for p in packages if p["id"] == package_id)
        for dependency in package.get("dependencies", []):
            visit(dependency)
        state[package_id] = 2
    for package in packages:
        visit(package["id"])


def write_file(package_root, relative, content, upm_name, native=False):
    relative = PurePosixPath(relative)
    if relative.is_absolute() or ".." in relative.parts or "\\" in str(relative):
        fail(f"Unsafe output path: {relative}")
    target = package_root.joinpath(*relative.parts).resolve()
    if package_root.resolve() not in target.parents:
        fail(f"Output escapes package root: {relative}")
    target.parent.mkdir(parents=True, exist_ok=True)
    target.write_bytes(content)
    if target.suffix == ".meta":
        return
    meta = target.with_name(target.name + ".meta")
    if target.suffix in {".dll", ".so", ".dylib"}:
        meta.write_text(plugin_meta(upm_name, str(relative), native), encoding="utf-8")
    else:
        meta.write_text(default_meta(upm_name, str(relative)), encoding="utf-8")
    current = target.parent
    while current != package_root:
        folder = current.with_name(current.name + ".meta")
        if not folder.exists():
            folder.write_text(folder_meta(upm_name, current.relative_to(package_root).as_posix()), encoding="utf-8")
        current = current.parent


def project_package(package, manifest, manifest_root, output_root):
    nupkg = (manifest_root / package["nupkg"]).resolve()
    if manifest_root not in nupkg.parents:
        fail(f"NuGet path escapes manifest directory: {package['nupkg']}")
    if not nupkg.is_file():
        fail(f"NuGet package not found: {nupkg}")
    nupkg_bytes = nupkg.read_bytes()
    if sha256(nupkg_bytes) != package["sha256"]:
        fail(f"NuGet SHA-256 mismatch: {package['id']}")
    upm_root = output_root / package["upmName"]
    if upm_root.exists():
        shutil.rmtree(upm_root)
    upm_root.mkdir(parents=True)
    provenance = []
    with zipfile.ZipFile(nupkg) as archive:
        members = list(safe_members(archive))
        nuspecs = [item for item in members if item[1].name.endswith(".nuspec") and len(item[1].parts) == 1]
        if len(nuspecs) != 1:
            fail(f"Expected one root nuspec for {package['id']}")
        nuspec_path = f"Runtime/NuGet/{package['id']}.nuspec"
        nuspec_content = archive.read(nuspecs[0][0])
        write_file(upm_root, nuspec_path, nuspec_content, package["upmName"])
        provenance.append({"path": nuspec_path, "sha256": sha256(nuspec_content)})
        managed = [item for item in members if len(item[1].parts) == 3 and item[1].parts[0].lower() == "lib"
                   and item[1].parts[1].lower() == manifest["tfm"].lower() and item[1].suffix == ".dll"]
        for info, path in managed:
            content = archive.read(info)
            relative = f"Runtime/Plugins/Managed/{path.name}"
            write_file(upm_root, relative, content, package["upmName"])
            provenance.append({"path": relative, "sha256": sha256(content)})
        available_tfms = sorted({p.parts[1] for _, p in members if len(p.parts) == 3 and p.parts[0].lower() == "lib"})
        has_managed_dll = any(len(p.parts) == 3 and p.parts[0].lower() == "lib" and p.suffix == ".dll" for _, p in members)
        if not managed and has_managed_dll:
            fail(f"No lib/{manifest['tfm']} asset for {package['id']}; available: {available_tfms}")
        for rid in package.get("rids", []):
            if rid not in NATIVE_RIDS:
                fail(f"Unsupported native RID without a verified Unity importer profile: {rid}")
            prefix = f"runtimes/{rid}/native/"
            natives = [item for item in members if item[1].as_posix().startswith(prefix)]
            if not natives:
                fail(f"No native assets for {package['id']} {rid}")
            for info, path in natives:
                if len(path.parts) != 4 or path.suffix not in {".so", ".dll", ".dylib"}:
                    fail(f"Unsupported native layout: {path}")
                content = archive.read(info)
                relative = f"Runtime/Plugins/Native/{rid}/{path.name}"
                write_file(upm_root, relative, content, package["upmName"], native=True)
                provenance.append({"path": relative, "sha256": sha256(content)})
        for info, path in members:
            if len(path.parts) == 1 and (path.name.upper().startswith(("LICENSE", "NOTICE")) or path.name.lower().startswith("readme")):
                content = archive.read(info)
                relative = f"Runtime/NuGet/{path.name}"
                write_file(upm_root, relative, content, package["upmName"])
                provenance.append({"path": relative, "sha256": sha256(content)})
    dependencies = {}
    for dependency_id in package.get("dependencies", []):
        dependency = next(p for p in manifest["packages"] if p["id"] == dependency_id)
        dependencies[dependency["upmName"]] = dependency["upmVersion"]
    package_json = {
        "name": package["upmName"], "version": package["upmVersion"],
        "displayName": package.get("displayName", package["id"]),
        "description": f"Exact NuGet projection of {package['id']} {package['version']}",
        "unity": manifest.get("unity", "7000.0"), "dependencies": dependencies,
    }
    write_file(upm_root, "package.json", (json.dumps(package_json, indent=2) + "\n").encode(), package["upmName"])
    evidence = {
        "schemaVersion": 1, "id": package["id"], "version": package["version"],
        "nupkgSha256": package["sha256"], "tfm": manifest["tfm"],
        "upmName": package["upmName"], "upmVersion": package["upmVersion"],
        "files": sorted(provenance, key=lambda item: item["path"]),
    }
    write_file(upm_root, "Runtime/NuGet/provenance.json", (json.dumps(evidence, indent=2) + "\n").encode(), package["upmName"])
    return upm_root


def pack_tarball(package_root, output_root):
    result = output_root / f"{package_root.name}-{json.loads((package_root / 'package.json').read_text())['version']}.tgz"
    with result.open("wb") as raw:
        with gzip.GzipFile(filename="", mode="wb", fileobj=raw, mtime=0) as compressed:
            with tarfile.open(fileobj=compressed, mode="w", format=tarfile.USTAR_FORMAT) as archive:
                for path in sorted(package_root.rglob("*")):
                    relative = path.relative_to(package_root).as_posix()
                    info = archive.gettarinfo(str(path), arcname=f"package/{relative}")
                    info.uid = info.gid = 0
                    info.uname = info.gname = ""
                    info.mtime = 0
                    info.mode = 0o755 if path.is_dir() else 0o644
                    if path.is_dir():
                        archive.addfile(info)
                    else:
                        with path.open("rb") as stream:
                            archive.addfile(info, stream)
    return result


def main():
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument("manifest", type=Path)
    parser.add_argument("--output", type=Path, required=True)
    args = parser.parse_args()
    manifest_path = args.manifest.resolve()
    manifest = json.loads(manifest_path.read_text(encoding="utf-8"))
    validate_manifest(manifest)
    output = args.output.resolve()
    artifacts = (Path(__file__).resolve().parent.parent / "artifacts").resolve()
    if artifacts not in output.parents:
        parser.error("--output must be inside the repository's ignored artifacts/ directory")
    output.mkdir(parents=True, exist_ok=True)
    tarballs = []
    for package in manifest["packages"]:
        root = project_package(package, manifest, manifest_path.parent, output)
        tarballs.append(pack_tarball(root, output))
    for tarball in tarballs:
        print(f"UPM package: {tarball} ({sha256(tarball.read_bytes())})")


if __name__ == "__main__":
    main()
