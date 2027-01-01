#!/usr/bin/env python3
"""Inspect a Framework package's contents and nuspec without any provenance record.

This is the public-repository variant of the per-module inspector. The package's id,
version, and target frameworks are derived from the matching module `.csproj`, and the
nuspec is validated against them. Source/target hash provenance lives in the private
development repository and is intentionally not checked here.

Analyzer and MSBuild build-file payloads are declared by the module tree instead of a
migration manifest: an analyzer-only or build-only package (IncludeBuildOutput=false)
declares its payload through its csproj packaging hooks (TfmSpecificPackageFile/None
PackagePath) and, for build files, the .targets/.props placed beside the project under
build/ or buildTransitive/. Every declared build file (the task assembly, its
engine/Cecil closure DLLs, and the .targets/.props) is required at its exact declared
path; only exactly-declared contents are permitted, so undeclared, renamed, or nested
build content is still rejected, keeping the public check fail-closed.
"""
import hashlib
from collections import Counter
import os
from pathlib import Path
import re
import subprocess
import sys
import xml.etree.ElementTree as ET
import zipfile

ROOT = Path(__file__).resolve().parents[1]


def fail(message):
    raise RuntimeError(message)


package_path = Path(sys.argv[1]).resolve()
module = Path(sys.argv[2]).resolve()


def project_for(package_id):
    for project in sorted(module.glob("src/*/*.csproj")):
        text = project.read_text(encoding="utf-8")
        declared = next(
            (line.split(">")[1].split("<")[0]
             for line in text.splitlines() if "<PackageId>" in line),
            project.stem,
        )
        if declared == package_id:
            return project, text
    fail(f"No module project declares package {package_id} under {module}")


with zipfile.ZipFile(package_path) as package:
    names = set(package.namelist())
    nuspec_name = next((name for name in names if name.endswith(".nuspec")), None)
    if nuspec_name is None:
        fail("Missing nuspec")
    nuspec = ET.fromstring(package.read(nuspec_name))
    ns = {"n": nuspec.tag[1:].split("}", 1)[0]}
    metadata = nuspec.find("n:metadata", ns)
    if metadata is None:
        fail("Missing nuspec metadata")
    package_id = metadata.findtext("n:id", namespaces=ns)
    version = metadata.findtext("n:version", namespaces=ns)
    project, project_text = project_for(package_id)
    tfms = next(
        (line.split(">")[1].split("<")[0].split(";")
         for line in project_text.splitlines() if "<TargetFrameworks>" in line),
        None,
    )
    if not tfms:
        fail(f"Could not read target frameworks from {project}")
    tfms = [tfm.strip() for tfm in tfms if tfm.strip()]

    # Derive the payload declarations from the module csproj (the public tree
    # deliberately carries no migration.json): packaging hooks declare analyzer
    # and build-file payloads, and build files placed beside the project under
    # build/ or buildTransitive/ are required in the package at the same
    # relative path.
    def project_property(name):
        match = re.search(rf"<{name}>([^<]*)</{name}>", project_text)
        return match.group(1).strip() if match else None

    declared_package_id = (project_property("PackageId") or Path(project).stem).strip()
    declared_version_text = (project_property("Version") or "").strip()
    if package_id != declared_package_id:
        fail(f"nuspec id {package_id!r} != project <PackageId> {declared_package_id!r}")
    if not declared_version_text or version != declared_version_text:
        fail(f"nuspec version {version!r} != project csproj <Version> {declared_version_text!r} (stale pack or wrong version)")
    expected_file_name = f"{package_id}.{version}.nupkg"
    if package_path.name != expected_file_name:
        fail(f"Package filename {package_path.name!r} != expected {expected_file_name!r}")
    # Ensure nuspec metadata id equals csproj PackageId explicitly (`expected` below previously checked id against the value read from nuspec itself).

    include_build_output = project_property("IncludeBuildOutput")
    build_only = include_build_output is not None and include_build_output.lower() == "false"
    assembly_name = project_property("AssemblyName") or project.stem

    analyzer_files = set()
    build_files = set()
    item_pattern = re.compile(r"<(TfmSpecificPackageFile|None)\b([^>]*)>")
    include_pattern = re.compile(r'Include="([^"]*)"')
    package_path_pattern = re.compile(r'PackagePath="([^"]*)"')
    for match in item_pattern.finditer(project_text):
        attributes = match.group(2)
        path_match = package_path_pattern.search(attributes)
        if not path_match:
            continue
        path = path_match.group(1).replace("\\", "/").strip().rstrip("/")
        if path.startswith("analyzers/"):
            analyzer_files.add(f"{path}/{assembly_name}.dll")
            continue
        if path in {"build", "buildTransitive"} or path.startswith(("build/", "buildTransitive/")):
            include = include_pattern.search(attributes)
            if not include:
                continue
            declared = include.group(1).replace("\\", "/").strip()
            if declared == "$(TargetPath)":
                file_name = f"{assembly_name}.dll"
            elif declared.startswith("$(TargetDir)"):
                file_name = declared[len("$(TargetDir)"):]
            else:
                file_name = declared.rsplit("/", 1)[-1]
            if not file_name.endswith((".targets", ".props", ".dll")):
                fail(
                    "Declared build files must be MSBuild .targets/.props files or "
                    f"task-assembly .dll files: {declared}"
                )
            build_files.add(f"{path}/{file_name}")

    for build_directory in ("build", "buildTransitive"):
        for candidate in sorted(project.parent.glob(f"{build_directory}/**/*.targets")) + sorted(
            project.parent.glob(f"{build_directory}/**/*.props")
        ):
            build_files.add(candidate.relative_to(project.parent).as_posix())

    # The pack target names the complete build closure literally (the task
    # assembly via $(TargetPath), the engine/Cecil closure DLLs via
    # $(TargetDir), the .targets/.props), so every declared file is required
    # in the package at its exact declared path — symmetric with the product
    # inspector's required.update(build_files) over the declared set. No other
    # build content is permitted: a nested or renamed path under build/ or
    # buildTransitive/ that no declaration names literally is rejected as
    # unexpected content, matching the product inspector's exact-path
    # discipline.
    required = {"LICENSE", "README.md"}
    required.update(analyzer_files)
    required.update(build_files)
    if not build_only:
        for tfm in tfms:
            required.add(f"lib/{tfm}/{package_id}.dll")
            required.add(f"lib/{tfm}/{package_id}.xml")
    if missing := required - names:
        fail(f"Missing package contents: {sorted(missing)}")

    allowed_lib = {
        f"lib/{tfm}/{package_id}{suffix}"
        for tfm in tfms
        for suffix in (".dll", ".xml")
    }
    forbidden = [
        name
        for name in names
        if name.endswith((".meta", ".asmdef", ".pdb", ".exe", ".so", ".dylib", ".a", ".lib", ".node"))
        or ".Tests" in name
        or "/runtimes/" in name
    ]
    if forbidden:
        fail(f"Forbidden Unity/test/symbol/native files in package: {sorted(forbidden)}")
    unexpected = [
        name
        for name in names
        if not (
            name in {"[Content_Types].xml", "_rels/.rels", "LICENSE", "README.md"}
            or name == f"{package_id}.nuspec"
            or name in allowed_lib
            or name in analyzer_files
            or name in build_files
            or (name.startswith("package/services/metadata/core-properties/") and name.endswith(".psmdcp"))
            or name == "THIRD_PARTY_NOTICES.md"
            or name.startswith("licenses/")
        )
    ]
    if unexpected:
        fail(f"Unexpected package content: {sorted(unexpected)}")

    expected = {
        "id": declared_package_id,
        "version": version,
        "repository": "https://github.com/Heretical-Solutions/Heretical-Framework",
        "license": "LICENSE",
    }
    for key, value in expected.items():
        element = metadata.find(f"n:{key}", ns)
        if element is None:
            fail(f"Missing nuspec {key}")
        actual = element.get("url") if key == "repository" else element.text
        if actual != value:
            fail(f"Unexpected {key}: {actual!r}")
        if key == "license" and element.get("type") != "file":
            fail("License must use NuGet file metadata")

    # Local project version map: per-package SemVer release trains have independent versions
    # per assembly, so an internal dependency must reference the referenced PROJECT's own
    # `<Version>` (not require every package to share the publisher's release version).
    local_project_versions = {}
    for local_proj in sorted(ROOT.glob("modules/*/src/*/*.csproj")):
        if not local_proj.is_file():
            continue
        ltext = local_proj.read_text(encoding="utf-8")
        idm = re.search(r"<PackageId>\s*([^<]+?)\s*</PackageId>", ltext)
        vvm = re.search(r"<Version(?:\s[^>]*)?>\s*([^<]+?)\s*</Version>", ltext)
        lpid = idm.group(1).strip() if idm else local_proj.stem
        lpv = vvm.group(1).strip() if vvm else ""
        if lpid and lpv:
            local_project_versions[lpid] = lpv

    def normalize_dep_version(val):
        sval = (val or "").strip()
        if sval.startswith("[") and sval.endswith("]") and "," not in sval:
            return sval[1:-1].strip()
        return sval

    # Every first-party dependency must be at the coordinated version, and every
    # dependency group must name one of the package's declared target frameworks.
    def normalize_framework(value):
        return value.replace(".", "").lower()

    declared_tfms = {normalize_framework(tfm) for tfm in tfms}
    groups = metadata.findall("n:dependencies/n:group", ns)
    if groups:
        for group in groups:
            framework = normalize_framework(group.get("targetFramework") or "")
            if framework not in declared_tfms:
                fail(f"Unexpected dependency group target framework: {group.get('targetFramework')}")
            for dependency in group.findall("n:dependency", ns):
                dependency_id = dependency.get("id")
                dependency_version = dependency.get("version")
                if dependency_id in local_project_versions and normalize_dep_version(dependency_version) != local_project_versions[dependency_id]:
                    fail(
                        f"Referenced project dependency {dependency_id} version {dependency_version} != "
                        f"referenced project version {local_project_versions[dependency_id]}"
                    )
    else:
        for dependency in metadata.findall("n:dependencies/n:dependency", ns):
            dependency_id = dependency.get("id")
            dependency_version = dependency.get("version")
            if dependency_id in local_project_versions and normalize_dep_version(dependency_version) != local_project_versions[dependency_id]:
                fail(
                    f"Referenced project dependency {dependency_id} version {dependency_version} != "
                    f"referenced project version {local_project_versions[dependency_id]}"
                )

    if module.name == "SpacePartitioning" and package_id == "HereticalSolutions.SpacePartitioning":
        required_notices = {
            "THIRD_PARTY_NOTICES.md",
            "licenses/BepuPhysics2-LICENSE.txt",
            "licenses/Box2D-LICENSE.txt",
        }
        if missing := required_notices - names:
            fail(f"Missing adapted-source notices: {sorted(missing)}")
        notice_text = package.read("THIRD_PARTY_NOTICES.md").decode("utf-8")
        for attribution in ("BepuPhysics v2", "Box2D v3"):
            if attribution not in notice_text:
                fail(f"Missing third-party attribution: {attribution}")
        expected_license_hashes = {
            "licenses/BepuPhysics2-LICENSE.txt":
                "4cd13f7a31e98f51c4fb960a115e9a9ab9c42284ca5d5c9b5ccbcf322de45bfd",
            "licenses/Box2D-LICENSE.txt":
                "68a3e676d7e94093b102d5cba0d4e04af812040d6f230c3db67a6664574e43d2",
        }
        for file_name, expected_hash in expected_license_hashes.items():
            if hashlib.sha256(package.read(file_name)).hexdigest() != expected_hash:
                fail(f"Third-party license hash mismatch: {file_name}")

    if os.environ.get("CI"):
        expected_commit = os.environ.get("CI_COMMIT_SHA") or subprocess.check_output(
            ["git", "-c", f"safe.directory={ROOT}", "-C", str(ROOT), "rev-parse", "HEAD"],
            text=True,
        ).strip()
        if metadata.find("n:repository", ns).get("commit") != expected_commit:
            fail(
                "CI package RepositoryCommit must exactly match CI_COMMIT_SHA: "
                f"package={metadata.find('n:repository', ns).get('commit')!r}, "
                f"expected={expected_commit!r}"
            )

print(
    f"Package verified: {package_path.name}; {len(tfms)} TFM(s), "
    f"{len(names)} payload files, license/readme included."
)
