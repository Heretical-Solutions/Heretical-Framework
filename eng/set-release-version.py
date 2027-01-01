#!/usr/bin/env python3
"""Preview or apply a coordinated SemVer version to all package projects.

Canonical coordinated version rule:
- `--patch` (default) bumps Patch by 1; `--minor` bumps Minor and resets Patch to 0;
  `--major` bumps Major and resets Minor and Patch to 0.
- Pre-release suffixes come ONLY from `--suffix` (e.g. `--suffix alpha`).

Accepts any of:
    set-release-version.py --minor --suffix alpha [--write]
    set-release-version.py --major --write
    set-release-version.py --version 1.2.3 [--suffix alpha] [--write]
    set-release-version.py 1.2.3 [--write]      # legacy positional explicit version

Only `<Version>` tags (and manifest-managed package pins in `Directory.Packages.props`
for package IDs inside `packaging/release-manifest.json`) are rewritten. Foreign
`HereticalSolutions.*` Framework pins in Engine-Modules are NEVER rewritten.
Performs no Git commit, tag, package publication, or remote push.
"""
import argparse
import json
from pathlib import Path
import re
import subprocess
import sys
import xml.etree.ElementTree as ET

sys.dont_write_bytecode = True
ROOT = Path(__file__).resolve().parents[1]
sys.path.insert(0, str(Path(__file__).resolve().parent))

import release_semver as rs
import release_changelogs as rc


def main() -> int:
    parser = argparse.ArgumentParser(description=__doc__.splitlines()[0])
    parser.add_argument("pos_version", nargs="?", default=None, help="Explicit SemVer to set (legacy positional form).")
    rs.add_semver_policy_arguments(parser, packages_flag=False)
    parser.add_argument("--write", action="store_true", help="Apply changes; default is preview only")
    args = parser.parse_args()

    if args.pos_version is not None and args.version_override is not None:
        parser.error("Supply only one explicit version: either positional `1.2.3` OR `--version 1.2.3`, not both.")
    if args.pos_version is not None:
        if args.bump is not None:
            parser.error("Cannot combine positional explicit version with --patch/--minor/--major.")
        args.version_override = args.pos_version

    environment_for_policy = dict(__import__("os").environ)
    try:
        policy = rs.resolve_version_policy(args, environment_for_policy)
    except rs.SemVerError as error:
        parser.error(str(error))
        return 2

    manifest_path = ROOT / "packaging" / "release-manifest.json"
    manifest = json.loads(manifest_path.read_text(encoding="utf-8")) if manifest_path.is_file() else {}
    manifest_ids = {item["id"] for item in manifest.get("packages", []) if isinstance(item, dict) and item.get("id")}

    projects = sorted(ROOT.glob("modules/*/src/*/*.csproj"))
    if not projects:
        raise SystemExit(f"No package projects found under {ROOT / 'modules'}.")

    project_texts = {p: p.read_text(encoding="utf-8") for p in projects}
    project_versions = {p: rc.extract_csproj_property(project_texts[p], "Version") for p in projects}
    prev_manifest_version = manifest.get("version", "")

    if policy.explicit_version is not None:
        target_version = policy.explicit_version
    else:
        valid_existing = [v for v in project_versions.values() if v]
        baseline_core = rs.precedence_sorted_descending(valid_existing)[0] if valid_existing else (prev_manifest_version or "0.1.0")
        base_level = policy.level or "patch"
        target_version = rs.bump_semver(baseline_core, base_level, policy.suffix)

    distinct_prev = sorted(set(project_versions.values()))
    highest_prev_label = rs.latest_feed_version(distinct_prev) if distinct_prev else ""
    label_prev = distinct_prev[0] if len(distinct_prev) == 1 else f"mixed ({len(distinct_prev)} distinct versions; SemVer-highest={highest_prev_label})"
    print(f"Package version: {label_prev} (manifest summary {prev_manifest_version}) -> {target_version}")

    package_props = ROOT / "Directory.Packages.props"
    intra_pins, foreign_pins = [], []
    if package_props.is_file():
        root_el = ET.fromstring(package_props.read_text(encoding="utf-8"))
        for el in root_el.iter():
            tag_local = el.tag.rsplit("}", 1)[-1] if isinstance(el.tag, str) else ""
            if tag_local == "PackageVersion":
                pid = el.get("Include") or el.get("Update")
                if not pid:
                    continue
                if not manifest_ids or pid in manifest_ids:
                    intra_pins.append(pid)
                elif str(pid).startswith("HereticalSolutions."):
                    foreign_pins.append(pid)
        print(f"Intra-repo Directory.Packages.props pins to align (only manifest packages): {sorted(set(intra_pins)) or 'none'}")

    if not args.write:
        print("Preview only. Re-run with --write to apply these changes to the working tree.")
        return 0

    # Update exact `<Version>` inner value in every project file via XML-safe value surgery.
    for project in projects:
        original = project_texts[project]
        updated = rc.set_csproj_version_text(original, target_version)
        project.write_text(updated, encoding="utf-8")

    # Rewrite only central PackageVersion pins for manifest-owned intra-repo IDs.
    if intra_pins:
        props_text = package_props.read_text(encoding="utf-8")
        for package_id in sorted(set(intra_pins)):
            def _preserve_pin_bracket_form(m):
                existing_specifier = m.group(2).strip()
                formatted_val = f"[{target_version}]" if (existing_specifier.startswith("[") and existing_specifier.endswith("]")) else target_version
                return f"{m.group(1)}{formatted_val}{m.group(3)}"
            updated_props, count = re.subn(
                rf'(<PackageVersion\b(?=[^>]*\b(?:Include|Update)="{re.escape(package_id)}")[^>]*?\bVersion\s*=\s*")([^"]*)(")',
                _preserve_pin_bracket_form,
                props_text,
            )
            if count != 1:
                raise SystemExit(f"Expected exactly one central pin 'Version' attribute for {package_id}, found {count} — refusing ambiguous write.")
            props_text = updated_props
        package_props.write_text(props_text, encoding="utf-8")

    if manifest_path.is_file():
        if "packages" in manifest:
            for item in manifest["packages"]:
                item["version"] = target_version
        manifest["version"] = target_version
        manifest_path.write_text(json.dumps(manifest, indent=2, ensure_ascii=False) + "\n", encoding="utf-8")

    for mig_path in sorted(ROOT.glob("modules/*/migration.json")):
        if mig_path.is_file():
            mig_manifest = json.loads(mig_path.read_text(encoding="utf-8"))
            for mig_item in mig_manifest.get("packages", []):
                if isinstance(mig_item, dict):
                    mig_item["version"] = target_version
                    for mig_dep in mig_item.get("dependencies", []):
                        if isinstance(mig_dep, dict) and mig_dep.get("id") in manifest_ids:
                            mig_dep["version"] = target_version
            mig_path.write_text(json.dumps(mig_manifest, indent=2, ensure_ascii=False) + "\n", encoding="utf-8")

    gen = ROOT / "eng" / "release-manifest.py"
    if gen.is_file():
        subprocess.run([sys.executable, "-B", str(gen), "--write"], cwd=str(ROOT), check=True)
        subprocess.run([sys.executable, "-B", str(gen), "--verify"], cwd=str(ROOT), check=True)

    print(f"Applied coordinated SemVer version {target_version} to {len(projects)} project file(s). Review the diff before committing.")
    if intra_pins:
        print("Note: central PackageVersion pins were updated preserving [exact] brackets. Regenerate and review affected packages.lock.json files (dotnet restore --force-evaluate) before locked-mode checks.")
    return 0


if __name__ == "__main__":
    sys.exit(main())
