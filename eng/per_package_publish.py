#!/usr/bin/env python3
"""Unified SemVer per-package planner, packer, inspector, changelog publisher.

Shared by Framework (public), Framework-Dev tools, and Engine-Modules-Dev to
replace diverging shell / inline-heredoc scripts (append `.1` versions, partial
package ID globs, dirty tree packing, `--api-key` argv secrets). Engine-specific
wrappers also reuse the SemVer version-resolution objects from `release_semver`.

Modes:
- Plan (default or `--dry-run`): computes concrete SemVer target versions and
  collates package `<Description>`/commit/file diffs into changelogs. Never packs,
  never pushes packages, never modifies tracked files (outputs go under ignored
  `artifacts/`).
- Execute (`--confirm-publish`): requires explicit operator/CI authorization.
  Packs with working-tree `<Version>` set to exact SemVer version (never global
  `-p:Version` which corrupts ProjectReference dependency versions), packages
  `<PackageReleaseNotes>` into NuSpec `<releaseNotes>`, runs `inspect-package.py`
  plus an independent nuspec/releaseNote assertion on EVERY package before any
  upload, then pushes in topological ProjectReference order with `--configfile`
  credentials (zero tokens on argv, gone `$HOME` mutation).

Suffix/SemVer rules come from `release_semver.py`.
"""
from __future__ import annotations

from dataclasses import dataclass, field
from pathlib import Path, PurePosixPath
import json
import os
import re
import shutil
import subprocess
import sys
import tempfile
import urllib.error
import urllib.parse
import urllib.request
import xml.etree.ElementTree as ET
import zipfile

_ENG_MODULE_DIR = str(Path(__file__).resolve().parent)
if _ENG_MODULE_DIR not in sys.path:
    sys.path.insert(0, _ENG_MODULE_DIR)

import release_semver as rs
import release_changelogs as rc

SemVerError = rs.SemVerError
FeedError = rs.FeedError
ReleaseError = rs.ReleaseError


class PlanError(ReleaseError):
    """Invalid package manifest, graph, baseline, or operator selection."""


@dataclass(frozen=True)
class PackageSpec:
    package_id: str
    project: str          # repository-relative POSIX path to .csproj
    manifest_version: str # manifest entry's version field when present ('')


@dataclass
class PackageAction:
    spec: PackageSpec
    selected: bool = False
    skipped_reason: str = ""
    on_feed: bool = False
    latest_published: str = ""
    current_project_version: str = ""
    target_version: str = ""
    baseline_commit: str = ""
    reasons: list[str] = field(default_factory=list)
    dependency_changes: list[str] = field(default_factory=list)
    changelog: rc.PackageChangelog = None


@dataclass
class PublishPlan:
    mode: str                  # 'dry-run' or 'publish'
    source_commit: str         # exact checkout commit HEAD before any bump edits
    allowed_branches: list[str]
    current_branch: str
    actions: list[PackageAction]
    topological_ids: list[str]

    @property
    def selected_actions(self) -> list[PackageAction]:
        order = {pid: idx for idx, pid in enumerate(self.topological_ids)}
        items = [a for a in self.actions if a.selected]
        return sorted(items, key=lambda a: order.get(a.spec.package_id, 999999))

    def to_reference_dict(self) -> dict:
        return {
            "mode": self.mode,
            "sourceCommit": self.source_commit,
            "branch": self.current_branch,
            "packages": [
                {
                    "id": a.spec.package_id,
                    "project": a.spec.project,
                    "action": ("publish" if a.selected else "skip"),
                    "latestPublishedVersion": a.latest_published or None,
                    "previousProjectVersion": a.current_project_version,
                    "targetVersion": a.target_version if a.selected else (a.current_project_version or None),
                    "bumpRequested": bool(a.selected),
                    "baselineCommit": a.baseline_commit or None,
                    "reasons": list(a.reasons or [r for r in [a.skipped_reason] if r]),
                }
                for a in sorted(self.actions, key=lambda a: a.spec.package_id.lower())
            ],
        }


def _norm_project_rel(raw: str) -> str:
    rel = str(raw).replace("\\", "/")
    p = PurePosixPath(rel)
    if p.is_absolute() or ".." in p.parts or not rel.endswith(".csproj"):
        raise PlanError(f"Invalid project path in manifest: {raw!r} (expected relative .csproj path)")
    return p.as_posix()


def load_package_specs(
    repo_root: Path,
    *,
    manifest_path: Path | None = None,
    fallback_csproj_glob: str = "modules/*/src/*/*.csproj",
) -> tuple[list[PackageSpec], dict]:
    """Load packable module packages from manifest (or fallback folder convention).

    Returns (specs, raw_manifest). Never matches package IDs against sibling
    directory wildcards; project paths come from manifest entries literally.
    """
    root = Path(repo_root).resolve()
    manifest_file = Path(manifest_path).resolve() if manifest_path else root / "packaging" / "release-manifest.json"
    manifest_data: dict = {}
    specs: list[PackageSpec] = []

    if manifest_file.is_file():
        try:
            manifest_data = json.loads(manifest_file.read_text(encoding="utf-8"))
        except Exception as error:
            raise PlanError(f"Cannot parse manifest JSON at {manifest_file}: {error}") from error
        if not isinstance(manifest_data, dict) or not isinstance(manifest_data.get("packages"), list):
            raise PlanError(f"Manifest {manifest_file} must be an object containing a 'packages' list.")
        for item in manifest_data["packages"]:
            if not isinstance(item, dict) or not item.get("id") or not item.get("project"):
                raise PlanError(f"Malformed package entry in {manifest_file}: {item!r}")
            specs.append(
                PackageSpec(
                    package_id=str(item["id"]),
                    project=_norm_project_rel(str(item["project"])),
                    manifest_version=str(item.get("version") or manifest_data.get("version") or ""),
                )
            )
    else:
        csprojs = sorted(root.glob(fallback_csproj_glob))
        for path in csprojs:
            if not path.is_file():
                continue
            try:
                xml_text = path.read_text(encoding="utf-8")
            except OSError as error:
                raise PlanError(f"Cannot read candidate project {path}: {error}") from error
            pid = rc.extract_csproj_property(xml_text, "PackageId").strip() or path.stem
            pv = rc.extract_csproj_property(xml_text, "Version").strip()
            specs.append(
                PackageSpec(
                    package_id=pid,
                    project=path.relative_to(root).as_posix(),
                    manifest_version=pv,
                )
            )

    seen_ids: dict[str, str] = {}
    for spec in specs:
        rs.validate_package_id(spec.package_id)
        key = spec.package_id.casefold()
        if key in seen_ids:
            raise PlanError(f"Duplicate package ID in manifest (case-insensitive): {spec.package_id} / {seen_ids[key]}")
        seen_ids[key] = spec.package_id
        proj_abs = (root / spec.project).resolve()
        if not proj_abs.is_file():
            raise PlanError(f"Package project missing on disk for {spec.package_id}: {spec.project}")
        root_prefix = str(root) + os.sep
        if not str(proj_abs).startswith(root_prefix):
            raise PlanError(f"Project escapes repository root: {spec.project}")

    specs.sort(key=lambda s: s.package_id.lower())
    if not specs and not fallback_csproj_glob:
        raise PlanError("No packages found to publish from.")
    return specs, manifest_data


def project_reference_graph(root: Path, specs: list[PackageSpec]) -> dict[str, set[str]]:
    """Map package_id -> set of intra-repo package_ids via ProjectReference target paths.

    Only projects enumerated in `specs` (manifest packages) count for edges;
    cross-repo PackageReferences never map to a local csproj path and therefore
    never mutate cross-repo Framework (`HereticalSolutions.*`) dependency pins.
    """
    root = Path(root).resolve()
    project_to_pkg: dict[str, str] = {}
    for spec in specs:
        project_to_pkg[str((root / spec.project).resolve())] = spec.package_id

    edges = {spec.package_id: set() for spec in specs}
    for spec in specs:
        path = root / spec.project
        xml_text = path.read_text(encoding="utf-8")
        try:
            tree = ET.fromstring(xml_text)
        except ET.ParseError as error:
            raise PlanError(f"Invalid XML in project {spec.project}: {error}") from error
        for elem in tree.iter():
            if isinstance(elem.tag, str) and elem.tag.rsplit("}", 1)[-1] == "ProjectReference":
                include = elem.attrib.get("Include")
                if not include:
                    continue
                target_abs = str(Path(os.path.normpath(str(path.parent / include))).resolve())
                target_pkg = project_to_pkg.get(target_abs)
                if target_pkg and target_pkg != spec.package_id:
                    edges[spec.package_id].add(target_pkg)
    return edges



def topological_ids(selected_ids, adjacency: dict[str, set[str]]) -> list[str]:
    """Topological order (package dependencies publish before dependents).

    `adjacency` maps dependent package_id -> set of prerequisite package_ids.
    Ties break deterministically by lower-case package ID. Raises PlanError on cycles.
    """
    selected = set(selected_ids)
    ready = sorted(
        (pid for pid in selected if not (adjacency.get(pid, set()) & selected)),
        key=str.lower,
    )
    ordered = []
    placed = set()
    remaining = set(selected)
    while ready:
        current = ready.pop(0)
        if current in placed:
            continue
        placed.add(current)
        ordered.append(current)
        remaining.discard(current)
        next_ready = []
        for candidate in remaining:
            if candidate in ready:
                continue
            if not ((adjacency.get(candidate, set()) & selected) - placed):
                next_ready.append(candidate)
        for item in sorted(next_ready, key=str.lower):
            if item not in ready:
                ready.append(item)
        ready.sort(key=str.lower)
    if remaining:
        raise PlanError(
            "ProjectReference dependency cycle detected inside publish package graph involving: "
            + ", ".join(sorted(remaining))
        )
    return ordered


def compute_module_scopes(root: Path, specs: list[PackageSpec], adjacency: dict[str, set[str]]) -> dict[str, list[str]]:
    """Compute exact path-segment scopes per package (csproj dir + test dirs + referenced assets).

    Derives directories from ProjectReference / item Include ownership, never from
    `*<PackageId>*` substring wildcards — PackageId `...Input` inside directory
    `HereticalSolutions.Input` works regardless of naming differences.
    """
    root = Path(root).resolve()
    project_paths = {spec.package_id: (root / spec.project).resolve() for spec in specs}
    module_dirs: dict[str, list[PackageSpec]] = {}
    for spec in specs:
        parts = PurePosixPath(spec.project).parts
        if len(parts) >= 2 and parts[0] in ("modules", "packages"):
            module_root = PurePosixPath(parts[0], parts[1]).as_posix()
        else:
            module_root = PurePosixPath(spec.project).parent.as_posix()
        module_dirs.setdefault(module_root, []).append(spec)

    result = {spec.package_id: [] for spec in specs}

    # Index test csprojs directly via ProjectReference to determine exact test ownership.
    test_targets: dict[Path, list[Path]] = {}
    candidates_tests = list(root.glob("modules/*/tests/*/*.csproj")) + list(root.glob("packages/*/tests/*/*.csproj"))
    for test_csproj in candidates_tests:
        if not test_csproj.is_file():
            continue
        try:
            xml_tree = ET.fromstring(test_csproj.read_text(encoding="utf-8"))
        except Exception:
            continue
        for elem in xml_tree.iter():
            if isinstance(elem.tag, str) and elem.tag.rsplit("}", 1)[-1] == "ProjectReference":
                inc = elem.attrib.get("Include")
                if inc:
                    target_abs = Path(os.path.normpath(str(test_csproj.parent / inc))).resolve()
                    test_targets.setdefault(target_abs, []).append(test_csproj.resolve())

    for spec in specs:
        csproj_path = project_paths[spec.package_id]
        csproj_dir_rel = csproj_path.parent.relative_to(root).as_posix()
        parent_parts = PurePosixPath(spec.project).parts
        module_root = (
            PurePosixPath(parent_parts[0], parent_parts[1]).as_posix()
            if len(parent_parts) >= 2 and parent_parts[0] in ("modules", "packages")
            else csproj_dir_rel
        )
        scoped = [csproj_dir_rel]
        members = module_dirs.get(module_root, [])
        if len(members) <= 1:
            scoped = [module_root]
        else:
            # Multi-project module: include own csproj dir, shared module README, own tests.
            root_readme = f"{module_root}/README.md"
            if (root / root_readme).is_file():
                scoped.append(root_readme)
            # Include module asset dirs referenced outside csproj dir (Shaders/etc.).
            for extra in _referenced_item_dirs_outside(csproj_path, csproj_dir_rel, root):
                if extra not in scoped:
                    scoped.append(extra)
        for test_project in test_targets.get(csproj_path, []):
            t_rel = test_project.relative_to(root).as_posix()
            if t_rel.endswith(".csproj"):
                t_dir = str(PurePosixPath(t_rel).parent)
                if t_dir not in scoped:
                    scoped.append(t_dir)
        result[spec.package_id] = rc.normalize_scope_entries(scoped)
    return result


def _referenced_item_dirs_outside(csproj_path: Path, csproj_dir_rel: str, root: Path) -> list[str]:
    extras = []
    try:
        xml_tree = ET.fromstring(csproj_path.read_text(encoding="utf-8"))
    except Exception:
        return extras
    for elem in xml_tree.iter():
        if not isinstance(elem.tag, str):
            continue
        tag_local = elem.tag.rsplit("}", 1)[-1]
        if tag_local not in ("Content", "None", "EmbeddedResource", "Compile"):
            continue
        include = elem.attrib.get("Include")
        if not include or "$(" in include:
            continue
        first_glob_idx = min([i for i in (include.find("*"), include.find("?")) if i >= 0], default=len(include))
        static_prefix = include.split(";")[0][:first_glob_idx]
        combined = str(csproj_path.parent / static_prefix)
        norm_abs = os.path.normpath(combined)
        try:
            rel = Path(norm_abs).relative_to(root).as_posix()
        except ValueError:
            continue
        is_file_glob = "*" in include or "?" in include
        if is_file_glob:
            rel_dir = str(PurePosixPath(rel).parent) if not rel.endswith("/") else rel.rstrip("/")
        else:
            rel_dir = rel
        if not rel_dir or rel_dir == csproj_dir_rel:
            continue
        # Only accept explicit subdirectories (not individual generated .meta files) to keep scope clean.
        prefix_norm = rel_dir.rstrip("/")
        csproj_norm = csproj_dir_rel.rstrip("/")
        if prefix_norm.startswith(csproj_norm + "/") or csproj_norm == prefix_norm:
            continue
        if (root / prefix_norm).is_dir() and prefix_norm not in extras:
            extras.append(prefix_norm)
    return sorted(extras)


def load_feed_state(repo_root: Path) -> dict:
    path = Path(repo_root) / "packaging" / "feed-state.json"
    if not path.is_file():
        return {}
    try:
        data = json.loads(path.read_text(encoding="utf-8"))
    except Exception as error:
        raise PlanError(f"Corrupt packaging/feed-state.json: {error}") from error
    if not isinstance(data, dict):
        raise PlanError("packaging/feed-state.json must be a JSON object keyed by package ID.")
    return data


def save_feed_state(repo_root: Path, state: dict) -> None:
    path = Path(repo_root) / "packaging" / "feed-state.json"
    path.parent.mkdir(parents=True, exist_ok=True)
    content = json.dumps(state, indent=2, sort_keys=True, ensure_ascii=False) + "\n"
    rs.atomic_write_text(path, content)


def state_version(record) -> str:
    if not isinstance(record, dict):
        return ""
    return str(record.get("version") or record.get("feedVersion") or "")


def state_commit(record) -> str:
    if not isinstance(record, dict):
        return ""
    return str(record.get("commit") or record.get("githubSha") or "").strip().lower()


def maybe_fetch_full_history(repo_root: Path, token: str | None, remote: str = "origin") -> None:
    """Materialize remote branch trees (shallow/treeless CI clones) using ephemeral git auth.

    Never prints or stores tokens in URLs or `.git/config`. Raises PlanError with
    redacted git error details if full history cannot be materialized.
    """
    error_messages: list[str] = []
    with rs.temporary_git_token_token_environment(token, safe_directories=[repo_root]) as (git_env, secrets):
        candidates = [
            ["fetch", "--unshallow", "--filter=blob:none", remote],
            ["fetch", "--depth=2147483647", "--filter=blob:none", remote],
            ["fetch", "--filter=blob:none", remote, f"+refs/heads/*:refs/remotes/{remote}/*"],
        ]
        for args in candidates:
            try:
                rs.run_git(repo_root, args, env=git_env, check=True, secrets=secrets, timeout=300)
                return
            except rs.GitCommandError as fetch_error:
                messages_entry = rs.redact(str(fetch_error), [token] if token else [])
                error_messages.append(messages_entry)
                continue
    summary_detail = " | ".join(error_messages[-2:])[:500]
    raise PlanError(f"Failed to materialize full module history from {remote} for git diff baseline resolution: {summary_detail}")


def resolve_package_baseline(
    root: Path,
    package_id: str,
    project_rel: str,
    scope_paths: list[str],
    feed_state: dict,
    snapshot: rc.RepoSnapshot,
    manifest_version: str = "",
    hint_version: str = "",
) -> tuple[str, str]:
    """Select a committed baseline SHA present in repository history for diffing.

    Returns (sha, provenance_note). Never uses working-tree file state prose when
    committed baseline is required for reproducible diffs.
    """
    record = feed_state.get(package_id)
    rec_commit = state_commit(record)
    if rec_commit:
        if rc.HEX_SHA_RE.fullmatch(rec_commit) and rc.commit_exists(root, rec_commit):
            return rec_commit, "feed-state recorded commit"

    rec_ver = state_version(record) or manifest_version
    ordered_versions_for_tags = []
    for cv in (rec_ver, hint_version, manifest_version):
        if cv and cv not in ordered_versions_for_tags:
            ordered_versions_for_tags.append(cv)
    for candidate_ver in ordered_versions_for_tags:
        if candidate_ver:
            stag = f"v{candidate_ver}"
            for tag in (stag, f"{package_id}/{candidate_ver}", f"{package_id}-v{candidate_ver}"):
                raw = snapshot.git(["rev-parse", "--verify", "--quiet", f"refs/tags/{tag}^{{commit}}"], check=False).strip()
                if rc.HEX_SHA_RE.fullmatch(raw):
                    return raw, f"git tag {tag}"

    # Fallback: latest commit in the project directory; even if version-only, our
    # change-diff filters exclude `<Version>`-only lines and re-verify `<Description>`.
    csproj_parent_dir = str(PurePosixPath(project_rel).parent)
    rev_lines = [
        line.strip() for line in snapshot.git(
            ["rev-list", "-n", "25", "HEAD", "--", csproj_parent_dir], check=False
        ).splitlines() if len(line.strip()) == 40
    ]
    for candidate_commit in rev_lines:
        if not rc.commit_exists(root, candidate_commit + "^1"):
            return candidate_commit, "initial project commit"
        parent_of_cand = f"{candidate_commit}^1"
        subs_c = snapshot.substantive_changed_files(parent_of_cand, candidate_commit, scope_paths)
        if subs_c:
            # Use the parent commit of the last substantive change so that commit's edits ARE inside
            # the rendered diff (`baseline..HEAD`) rather than excluded right at the boundary.
            parent_sha_full = snapshot.git(["rev-parse", parent_of_cand], check=False).strip()
            if rc.HEX_SHA_RE.fullmatch(parent_sha_full):
                return parent_sha_full, "commits since latest substantive baseline boundary"
    log_raw = snapshot.git(["log", "--format=%H", "-n", "1", "HEAD", "--", project_rel], check=False).strip().split("\n")
    candidates_sha = log_raw[0].strip() if log_raw and log_raw[0].strip() else ""
    if candidates_sha and rc.commit_exists(root, candidates_sha):
        note_str = ("derived from latest committed module change")
        return candidates_sha, note_str
    # Brand-new repository root fallback to root commit (`HEAD` or initial commit).
    head_sha = snapshot.git(["rev-parse", "HEAD"], check=False).strip()
    if rc.HEX_SHA_RE.fullmatch(head_sha):
        return head_sha, "derived from repository HEAD"
    raise PlanError(f"Cannot resolve a valid baseline git commit for package {package_id}.")


class TemporaryProjectVersions:
    """Temporarily edit `<Version>` in various csprojs on disk, restoring exact bytes on exit."""

    def __init__(self, root: Path, version_overrides: dict[str, str]):
        self.root = Path(root)
        self.version_overrides = version_overrides
        self.original_texts: dict[Path, str] = {}
        self.snapshots: dict[str, str] = {}

    def __enter__(self):
        try:
            for proj_rel, version in self.version_overrides.items():
                p = (self.root / proj_rel).resolve()
                if not str(p).startswith(str(self.root.resolve()) + os.sep):
                    raise PlanError(f"csproj override target escapes repo: {proj_rel}")
                original = p.read_text(encoding="utf-8")
                self.original_texts[p] = original
                updated = rc.set_csproj_version_text(original, version)
                p.write_text(updated, encoding="utf-8")
            return self
        except Exception:
            self.__exit__(None, None, None)
            raise

    def __exit__(self, exc_type, exc, tb):
        for path, text in self.original_texts.items():
            path.write_text(text, encoding="utf-8")
        self.original_texts.clear()
        return False


def _xml_local_tag(elem) -> str:
    tag = getattr(elem, "tag", "")
    if not isinstance(tag, str):
        return ""
    return tag.rsplit("}", 1)[-1]


def _element_text_or_attr(elem, name: str) -> str:
    attr_val = (elem.attrib.get(name) or "").strip()
    if attr_val:
        return attr_val
    for child in list(elem):
        if _xml_local_tag(child) == name:
            txt = (child.text or "").strip()
            if txt:
                return txt
    return ""


def _is_prerelease_version_string(version_text: str) -> bool:
    head = (version_text or "").split("+", 1)[0].strip()
    dash = head.find("-")
    return dash >= 0 and bool(head[dash + 1:].strip())


def _version_spec_has_prerelease(spec_text: str) -> bool:
    raw = (spec_text or "").strip()
    if not raw:
        return False
    candidates = [raw]
    if raw.startswith("[") and raw.endswith("]"):
        inner = raw[1:-1]
        parts = [p.strip() for p in inner.split(",") if p.strip()]
        candidates = parts or [inner]
    return any(_is_prerelease_version_string(cand) for cand in candidates)


def _split_nowarn_values(text: str) -> set[str]:
    out: set[str] = set()
    for chunk in (text or "").replace(",", ";").split(";"):
        token = chunk.strip()
        if token:
            out.add(token.upper())
    return out


def _collect_nowarn_tokens(root: Path, project_root_elem) -> set[str]:
    tokens = set()
    props_path = root / "Directory.Build.props"
    canvases = []
    if props_path.is_file():
        try:
            canvases.append(ET.fromstring(props_path.read_text(encoding="utf-8")))
        except ET.ParseError:
            pass
    canvases.append(project_root_elem)
    for doc in canvases:
        for el in doc.iter():
            if _xml_local_tag(el) == "NoWarn":
                tokens |= _split_nowarn_values("".join(el.itertext()))
    tokens.discard("$(NOWARN)")
    tokens = {t for t in tokens if t and t != "$(NOWARN)"}
    return tokens


def _load_cpm_package_versions(root: Path) -> dict[str, list[str]]:
    props_path = root / "Directory.Packages.props"
    result: dict[str, list[str]] = {}
    if not props_path.is_file():
        return result
    try:
        doc = ET.fromstring(props_path.read_text(encoding="utf-8"))
    except ET.ParseError as error:
        raise PlanError(f"Invalid XML in Directory.Packages.props: {error}") from error
    for el in doc.iter():
        if _xml_local_tag(el) != "PackageVersion":
            continue
        pid = (el.attrib.get("Include") or el.attrib.get("Update") or "").strip()
        ver = (el.attrib.get("Version") or "").strip()
        if pid and ver:
            result.setdefault(pid.lower(), []).append(ver)
    return result


def _predicted_csproj_pack_versions(plan: PublishPlan, root: Path) -> dict[str, str]:
    """Return normalized project path -> `<Version>` visible during `dotnet pack` for this plan.

    Matches `TemporaryProjectVersions` + packing writes: selected packages get their
    plan target; non-selected feed packages get their latest published version during
    packing; unlisted projects keep the current `<Version>` read from the project file.
    """
    norm_map = {_norm_project_rel(a.spec.project): a for a in plan.actions}
    overrides: dict[str, str] = {}
    for norm_rel, action in norm_map.items():
        if action.selected and action.target_version:
            overrides[norm_rel] = action.target_version
        elif not action.selected and action.on_feed and action.latest_published:
            overrides[norm_rel] = action.latest_published

    versions: dict[str, str] = {}
    candidates_norm = set(norm_map.keys())

    referenced_norms: set[str] = set()
    for action in plan.selected_actions:
        p_cs = (root / action.spec.project).resolve()
        try:
            doc = ET.fromstring(p_cs.read_text(encoding="utf-8"))
        except Exception:
            continue
        for el in doc.iter():
            if _xml_local_tag(el) != "ProjectReference":
                continue
            inc = (el.attrib.get("Include") or "").strip()
            if not inc:
                continue
            ref_abs = (Path(os.path.normpath(str(p_cs.parent / inc)))).resolve()
            candidates_norm.add(_norm_project_rel(ref_abs.relative_to(root).as_posix()))

    for norm_rel in sorted(candidates_norm):
        if norm_rel in overrides:
            versions[norm_rel] = overrides[norm_rel]
            continue
        p_file = root / norm_rel
        if p_file.is_file():
            try:
                doc = ET.fromstring(p_file.read_text(encoding="utf-8"))
                for el in doc.iter():
                    if _xml_local_tag(el) == "Version" and (el.text or "").strip():
                        versions[norm_rel] = (el.text or "").strip()
                        break
            except Exception:
                continue
    return versions


def validate_prerelease_dependency_safety(repo_root: Path, plan: PublishPlan) -> None:
    """Fail fast (before packing or uploading anything) on guaranteed NuGet `NU5104` failures.

    NuGet treats a stable target package (`X.Y.Z`, no prerelease label) carrying any
    prerelease dependency version in its nuspec as `NU5104`, which this repository
    promotes to an error via `<TreatWarningsAsErrors>`. Predicting the packed nuspec
    dependency floors from the exact project `<Version>` overlay used for packing
    catches that mismatch at plan start rather than after minutes of restore/pack.

    Prerelease targets never trigger NU5104. Explicit `NU5104` `<NoWarn>` on a project
    (or `Directory.Build.props`) opts that project out deliberately.
    """
    root = Path(repo_root).resolve()
    stable_actions = [
        a for a in plan.selected_actions
        if not _is_prerelease_version_string(a.target_version.split("+", 1)[0])
    ]
    if not stable_actions:
        return

    projected_versions = _predicted_csproj_pack_versions(plan, root)
    cpm_versions = _load_cpm_package_versions(root)
    package_name_by_norm: dict[str, str] = { _norm_project_rel(a.spec.project): a.spec.package_id for a in plan.actions }
    failures: list[str] = []

    for action in stable_actions:
        csproj_abs = (root / action.spec.project).resolve()
        try:
            doc = ET.fromstring(csproj_abs.read_text(encoding="utf-8"))
        except (OSError, ET.ParseError) as error:
            raise PlanError(f"Cannot parse project XML for {action.spec.project}: {error}") from error
        nowarn_tokens = _collect_nowarn_tokens(root, doc)
        ignore_nu5104 = "NU5104" in nowarn_tokens
        offenders: list[str] = []
        seen_offenders: set[str] = set()

        for el in doc.iter():
            tag_local = _xml_local_tag(el)
            if tag_local not in ("ProjectReference", "PackageReference"):
                continue
            private_assets = _element_text_or_attr(el, "PrivateAssets").strip().lower()
            if private_assets == "all":
                continue
            inc = (el.attrib.get("Include") or "").strip()
            if not inc:
                continue
            if tag_local == "ProjectReference":
                ref_abs = Path(os.path.normpath(str(csproj_abs.parent / inc))).resolve()
                try:
                    ref_norm = _norm_project_rel(str(ref_abs.relative_to(root)))
                except ValueError:
                    continue
                dep_ver = projected_versions.get(ref_norm, "")
                if not dep_ver:
                    ref_file = root / ref_norm
                    if ref_file.is_file():
                        try:
                            ref_doc = ET.fromstring(ref_file.read_text(encoding="utf-8"))
                            for child in ref_doc.iter():
                                if _xml_local_tag(child) == "Version" and (child.text or "").strip():
                                    dep_ver = (child.text or "").strip()
                                    break
                        except Exception:
                            pass
                if dep_ver and _version_spec_has_prerelease(dep_ver):
                    ref_pkg_name = package_name_by_norm.get(ref_norm, Path(ref_norm).stem)
                    detail = f"ProjectReference {ref_pkg_name} resolves to prerelease version `{dep_ver}` (this package stays at `{dep_ver}` during pack because it is not at a new non-prerelease target here)"
                    label = f"ref:{ref_norm}"
                else:
                    detail = ""
                    label = ""
            else:
                spec_vs = _element_text_or_attr(el, "VersionOverride") or _element_text_or_attr(el, "Version")
                candidates: list[str] = []
                if spec_vs:
                    candidates.append(spec_vs)
                else:
                    candidates.extend(cpm_versions.get(inc.lower(), []))
                pre_candidates = [v for v in candidates if _version_spec_has_prerelease(v)]
                if pre_candidates:
                    detail = f"PackageReference {inc} pinned at prerelease {pre_candidates[0]}"
                    label = f"pkg:{inc.lower()}"
                else:
                    detail = ""
                    label = ""
            if detail and label not in seen_offenders:
                seen_offenders.add(label)
                offenders.append(detail)

        if offenders and not ignore_nu5104:
            lines = "\n".join(f"      - {item}" for item in offenders)
            failures.append(
                f"  - {action.spec.package_id} (target {action.target_version}) in {action.spec.project}:\n{lines}"
            )

    if not failures:
        return

    detail_text = "\n".join(failures)
    raise PlanError(
        "NU5104 preflight: refusing to start packing because selected stable (prerelease-free) target versions "
        "would depend on prerelease package versions (`<TreatWarningsAsErrors>` makes NuGet NU5104 fail during pack):\n"
        f"{detail_text}\n"
        "Choose one remedy before running publish:\n"
        "  1. Publish a coherent intra-repo wave together (no uncommitted partial-suffix floor gaps): run `mark-all-for-bump` "
        "and merge its bump-request PR into `master` before running `publish`, or pass `PUBLISH_ARGS=\"--mark-all\"` and "
        "agree on suffix/targets for the wave so intra-repo dependencies get new non-prerelease target `<Version>`s that "
        "dependents reference.\n"
        "  2. Pack prerelease target versions (e.g. `PUBLISH_SUFFIX=alpha`, or `--suffix alpha` via `PUBLISH_ARGS`, or "
        "re-run `mark-all-for-bump` with `PUBLISH_SUFFIX=alpha` and merge that bump-request PR when a suffix-bearing marker "
        "is desired — note a merged `bump-request.json` with non-null `suffix` takes precedence over `PUBLISH_SUFFIX`).\n"
        "  3. Only for an intentional direct third-party upstream dependency that publishes no non-prerelease release "
        "(`ManifoldNET`/`BepuPhysics` style pins, never for intra-repo Framework packages), explicitly list `NU5104` in "
        "that specific project's `<NoWarn>` with a comment recording the upstream pin."
    )


def _current_project_version(root: Path, spec: PackageSpec) -> str:
    xml_text = (root / spec.project).read_text(encoding="utf-8")
    return rc.extract_csproj_property(xml_text, "Version").strip()


def _clean_core_version(current_version: str, fallback_version: str) -> str:
    for candidate in (current_version, fallback_version, "0.1.0"):
        if not candidate:
            continue
        try:
            m, n, p = rs.parse_semver_core(candidate)
            return rs.format_semver(m, n, p, "")
        except rs.SemVerError:
            continue
    raise PlanError(f"Cannot derive clean SemVer core from {current_version!r} or {fallback_version!r}")


def _target_for_existing_or_new(
    spec: PackageSpec,
    action: PackageAction,
    policy: rs.ResolvedVersionPolicy,
    feed_versions: list[str],
    *,
    is_new_package: bool,
    level_explicit: bool,
) -> str:
    """Compute collision-safe SemVer target respecting policy and explicit --version."""
    if policy.explicit_version is not None:
        target = policy.explicit_version
        if target.casefold() in {v.casefold() for v in feed_versions}:
            raise PlanError(
                f"Explicit target version {target} for {spec.package_id} ALREADY EXISTS on the feed "
                "(GitHub Packages versions are immutable). Choose a version via --patch/--minor/--major or new --version."
            )
        return target

    if is_new_package and not level_explicit and not policy.suffix:
        # First publication of an unpublished package uses clean Major.Minor.Patch (train/base version).
        base_target = _clean_core_version(action.current_project_version, spec.manifest_version)
        published_set = set(feed_versions)
        candidate = base_target
        while candidate.casefold() in {s.casefold() for s in published_set}:
            candidate = rs.bump_semver(candidate, "patch", "")
        return candidate

    base_line = action.latest_published or action.current_project_version or spec.manifest_version
    return rs.compute_next_version(base_line, level=policy.level, suffix=policy.suffix, published_versions=feed_versions)


def build_publish_plan(
    *,
    repo_root: Path,
    specs: list[PackageSpec | PlanError] = None,
    manifest_data: dict = None,
    adjacency: dict[str, set[str]],
    snapshot: rc.RepoSnapshot,
    feed,  # duck-typed: .versions_for(package_id) -> list[str]
    policy: rs.ResolvedVersionPolicy,
    mode: str = "dry-run",
    requested_ids: list[str] | None = None,
    force_all: bool = False,
    propagate_dependents: bool = False,
    allowed_branches: list[str] | None = None,
    feed_state: dict | None = None,
    level_explicit: bool = False,
    auto_fetch_history: bool = True,
    token_for_fetch: str | None = None,
    extra_scope_paths: list[str] | None = None,
) -> PublishPlan:
    """Build deterministic plan of package bumps/skips and changelog entries.

    Fail-closed rules:
    - Unknown `--package` IDs fail immediately (never silently 'nothing to publish').
    - Diff baseline commit fetches/ensures object presence; still-missing baseline fails loudly.
    - Baselines compare Committed tree `HEAD` via `snapshot.diff_changed_files` plus
      local `<Description>` reads for description comparison; working-tree source
      files are counted if uncommitted (for preview/dirty-run purposes only).
    - Bumps compute from LIVE highest-SemVer published version on the feed (not a
      stale csproj `<Version>`), so any history drift cannot produce revision steps back.

    Args mode: `'dry-run'` (plan only, zero writes to tracked files) or `'publish'`.
    """
    root = Path(repo_root).resolve()
    specs_list = list(specs or [])
    if not specs_list:
        raise PlanError("Cannot build a publish plan with zero package specs.")
    state = dict(feed_state or {})
    lower_lookup = {s.package_id.lower(): s for s in specs_list}

    source_commit = snapshot.git(["rev-parse", "HEAD"], check=False).strip()
    if not re.fullmatch(r"[0-9a-f]{40}", source_commit or ""):
        raise PlanError("Repository has no committed HEAD SHA; initialize/commit repository before diffing.")
    branch_line = snapshot.git(["branch", "--show-current"], check=False).split("\n")
    current_branch = (branch_line[0].strip() if branch_line else "") or os.environ.get("CI_COMMIT_BRANCH", "").strip()
    branches_allowed_list = list(allowed_branches if allowed_branches is not None else ["master"])

    def _state_record_for(pid_str: str):
        if pid_str in state:
            return state[pid_str]
        for key in state:
            if str(key).lower() == pid_str.lower():
                return state[key]
        return None

    if auto_fetch_history:
        missing_commit_bases = []
        for spec in specs_list:
            cc = state_commit(_state_record_for(spec.package_id))
            if cc and rc.HEX_SHA_RE.fullmatch(cc) and not rc.commit_exists(root, cc):
                missing_commit_bases.append((spec.package_id, cc))
        if missing_commit_bases:
            maybe_fetch_full_history(root, token_for_fetch)
            still_missing = [(pid, csha) for pid, csha in missing_commit_bases if not rc.commit_exists(root, csha)]
            if still_missing:
                raise PlanError(
                    "Recorded feed-state baseline commits are still absent from git history after fetching: "
                    + ", ".join(f"{pid}@{csha[:12]}" for pid, csha in still_missing[:10])
                    + ". Refusing to guess diffs from incomplete/shallow history."
                )

    scopes_by_id = compute_module_scopes(root, specs_list, adjacency)
    if extra_scope_paths:
        cleaned_extra = [str(p).strip() for p in extra_scope_paths if str(p).strip()]
        for key_scope in scopes_by_id:
            merged_scope = list(scopes_by_id[key_scope])
            for extra_p in cleaned_extra:
                if extra_p not in merged_scope:
                    merged_scope.append(extra_p)
            scopes_by_id[key_scope] = merged_scope

    requested_clean: list[str] = []
    if requested_ids:
        for item in requested_ids:
            for piece in str(item).split(","):
                p = piece.strip()
                if not p:
                    continue
                s_match = lower_lookup.get(p.lower())
                if s_match is None:
                    raise PlanError(
                        f"Unknown package ID requested: {p!r}. Available package IDs in manifest: "
                        + ", ".join(s.package_id for s in specs_list[:15])
                        + ("..." if len(specs_list) > 15 else "")
                    )
                if s_match.package_id not in requested_clean:
                    requested_clean.append(s_match.package_id)

    # Determine neighborhood of packages that require live feed version rows (e.g. when `--package`
    # selects a subset, we still fetch transitive ProjectReference dependencies to pack exact
    # referenced versions, while skipping unrelated package chatter/network loops for speed).
    if requested_clean:
        needed_for_feed = set(requested_clean)
        walk_ids = list(requested_clean)
        while walk_ids:
            cur_id = walk_ids.pop()
            for dep_id in adjacency.get(cur_id, set()):
                if dep_id not in needed_for_feed:
                    needed_for_feed.add(dep_id)
                    walk_ids.append(dep_id)
    else:
        needed_for_feed = {s.package_id for s in specs_list}

    feed_versions_map: dict[str, list[str]] = {}
    for spec in specs_list:
        if spec.package_id in needed_for_feed:
            feed_versions_map[spec.package_id] = list(feed.versions_for(spec.package_id)) if feed is not None else []
        else:
            feed_versions_map[spec.package_id] = []

    actions_by_id: dict[str, PackageAction] = {}

    for spec in specs_list:
        pid = spec.package_id
        if requested_clean and pid not in requested_clean:
            non_target_pv = _current_project_version(root, spec)
            action_skip = PackageAction(
                spec=spec,
                on_feed=True,
                latest_published=feed_versions_map[pid][0] if feed_versions_map[pid] else non_target_pv,
                current_project_version=non_target_pv,
            )
            if feed_versions_map[pid]:
                action_skip.latest_published = feed_versions_map[pid][0]
            action_skip.target_version = non_target_pv
            action_skip.skipped_reason = "not in --package selection list"
            actions_by_id[pid] = action_skip
            continue

        published_versions = feed_versions_map[pid]
        latest_pub = published_versions[0] if published_versions else ""
        current_proj_ver = _current_project_version(root, spec)
        on_feed = bool(published_versions)

        action = PackageAction(
            spec=spec,
            on_feed=on_feed,
            latest_published=latest_pub,
            current_project_version=current_proj_ver,
        )
        is_new_pkg = not on_feed
        target_candidate = _target_for_existing_or_new(
            spec, action, policy, published_versions,
            is_new_package=is_new_pkg, level_explicit=level_explicit,
        )
        action.target_version = target_candidate

        should_select = False
        skipped_default_reason = ""

        if requested_clean:
            if pid in requested_clean:
                should_select = True
                action.reasons.append("explicitly selected via --package parameter")
                if on_feed:
                    b_sha, b_prov = resolve_package_baseline(
                        root, pid, spec.project, scopes_by_id[pid], state, snapshot, spec.manifest_version,
                        hint_version=latest_pub,
                    )
                    action.baseline_commit = b_sha
                    action.reasons.append(f"baseline resolved via {b_prov} ({b_sha[:12]})")
        elif force_all:
            should_select = True
            action.reasons.append("included by --force-all")
        else:
            if is_new_pkg:
                should_select = True
                action.reasons.append("package has no published version on GitHub Packages feed")
            else:
                baseline_sha, provenance = resolve_package_baseline(
                    root, pid, spec.project, scopes_by_id[pid], state, snapshot, spec.manifest_version,
                    hint_version=latest_pub,
                )
                action.baseline_commit = baseline_sha
                scope = scopes_by_id[pid]
                files_changed = snapshot.substantive_changed_files(baseline_sha, source_commit, scope)
                working_changes = snapshot.diff_working_tree_files(scope) if source_commit else []
                desc_old = rc.description_at_commit(root, baseline_sha, spec.project)
                desc_new = rc.extract_csproj_property((root / spec.project).read_text(encoding="utf-8"), "Description")

                if files_changed:
                    should_select = True
                    action.reasons.append(
                        f"{len(files_changed)} non-bookkeeping file(s) changed in package scope since baseline {baseline_sha[:12]} ({provenance})"
                    )
                if mode == "dry-run" and working_changes and any(f not in files_changed for f in working_changes):
                    should_select = True
                    n_add = len(set(working_changes) - set(files_changed))
                    action.reasons.append(f"{n_add} uncommitted working-tree change(s) in scope (dry-run preview)")
                if desc_new != (desc_old or "") and not is_new_pkg:
                    has_desc_reason = any("<Description>" in r for r in action.reasons)
                    if not has_desc_reason:
                        if not should_select:
                            should_select = True
                        action.reasons.append("package `<Description>` differs from last published baseline")

                if not should_select:
                    skipped_default_reason = f"no substantive changes since baseline {baseline_sha[:12]} ({provenance})"

        action.selected = should_select
        action.skipped_reason = skipped_default_reason
        actions_by_id[pid] = action

    # Ensure every selected package that is already published has a real diff baseline computed for notes.
    for act in (a for a in actions_by_id.values() if a.selected and a.on_feed and not a.baseline_commit):
        b_sha_lookup, b_prov_lookup = resolve_package_baseline(
            root, act.spec.package_id, act.spec.project, scopes_by_id[act.spec.package_id],
            state, snapshot, act.spec.manifest_version, hint_version=act.latest_published,
        )
        act.baseline_commit = b_sha_lookup
        has_plain_reason = all("baseline resolved via" not in rr_txt for rr_txt in act.reasons)
        if has_plain_reason:
            act.reasons.append(f"diff baseline via {b_prov_lookup} ({b_sha_lookup[:12]})")

    # Optional transitive dependent propagation within intra-repo package graph.
    if propagate_dependents:
        changed = True
        while changed:
            changed = False
            for parent in sorted(actions_by_id.keys(), key=str.lower):
                if not actions_by_id[parent].selected:
                    continue
                for child in sorted(adjacency.keys(), key=str.lower):
                    child_act = actions_by_id[child]
                    if parent in adjacency.get(child, set()) and not child_act.selected:
                        child_act.selected = True
                        child_act.skipped_reason = ""
                        child_act.reasons.append(f"transitive dependent propagation from {parent}")
                        spec = child_act.spec
                        child_act.target_version = _target_for_existing_or_new(
                            spec, child_act, policy, feed_versions_map[spec.package_id],
                            is_new_package=not child_act.on_feed, level_explicit=level_explicit,
                        )
                        changed = True

    for act in (a for a in actions_by_id.values() if a.selected and a.on_feed and not a.baseline_commit):
        b_sh_2, b_pr_2 = resolve_package_baseline(
            root, act.spec.package_id, act.spec.project, scopes_by_id[act.spec.package_id],
            state, snapshot, act.spec.manifest_version, hint_version=act.latest_published,
        )
        act.baseline_commit = b_sh_2

    selected_ids = [a.spec.package_id for a in actions_by_id.values() if a.selected]
    topo_ids = _topological_over_subset(selected_ids, adjacency)

    # Compute dependency changelogs and preview markdowns from baseline diffs.
    for action in actions_by_id.values():
        dep_changes = []
        for dep_id in sorted(adjacency.get(action.spec.package_id, set()), key=str.lower):
            dep_action = actions_by_id.get(dep_id)
            if dep_action is None:
                continue
            prev_dep_val = state_version(state.get(dep_id)) or dep_action.latest_published or dep_action.current_project_version
            next_dep_val = dep_action.target_version if dep_action.selected else dep_action.current_project_version
            if next_dep_val and prev_dep_val and next_dep_val != prev_dep_val:
                dep_changes.append(f"Intra-repo dependency `{dep_id}` version: `{prev_dep_val}` -> `{next_dep_val}`")
        action.dependency_changes = dep_changes

        if action.selected:
            bump_lbl = policy.level
            if policy.suffix:
                bump_lbl = f"{policy.level} (-{policy.suffix})"
            action.changelog = rc.compose_package_changelog(
                snapshot,
                package_id=action.spec.package_id,
                old_version=action.latest_published or action.current_project_version,
                version=action.target_version,
                project_rel=action.spec.project,
                baseline_sha=action.baseline_commit,
                head_sha=source_commit,
                bump_label=bump_lbl,
                reasons=list(action.reasons),
                dependency_changes=list(action.dependency_changes),
                scope_paths=list(scopes_by_id[action.spec.package_id]),
            )

    actions_ordered = sorted(actions_by_id.values(), key=lambda a: a.spec.package_id.lower())
    return PublishPlan(
        mode=mode,
        source_commit=source_commit,
        allowed_branches=branches_allowed_list,
        current_branch=current_branch,
        actions=actions_ordered,
        topological_ids=topo_ids,
    )


def _topological_over_subset(selected_ids: list[str], adjacency: dict[str, set[str]]) -> list[str]:
    selected_set = set(selected_ids)
    return topological_ids(selected_set, adjacency)


def _write_one_archive_file(rev_root: Path, package_id: str, version: str, markdown_text: str) -> Path:
    target = Path(rev_root) / "packaging" / "changelogs" / rc.validate_id_for_archive(package_id) / f"{rc.safe_version_filename(version)}.md"
    target.parent.mkdir(parents=True, exist_ok=True)
    rs.atomic_write_text(target, markdown_text if markdown_text.endswith("\n") else markdown_text + "\n")
    return target


def assert_nuspec_version_and_releasenote(nupkg_path: Path, package_id: str, expected_version: str) -> None:
    """Independent zip/nuspec assertion that <version> and non-empty <releaseNotes> are embedded."""
    path = Path(nupkg_path)
    if not path.is_file() or path.stat().st_size == 0:
        raise PlanError(f"Packed nupkg missing or empty for {package_id} at {path}")
    try:
        with zipfile.ZipFile(path) as zf:
            nuspec_records = [n for n in zf.namelist() if n.endswith(".nuspec")]
            if not nuspec_records:
                raise PlanError(f"Package {path.name} contains no nuspec XML.")
            raw_xml = zf.read(nuspec_records[0])
        root_tag = ET.fromstring(raw_xml)
    except Exception as error:
        if isinstance(error, PlanError):
            raise
        raise PlanError(f"Cannot read nuspec from {path.name}: {error}") from error

    version_found = None
    release_notes = None
    package_id_found = None
    for metadata in root_tag.iter():
        if not isinstance(metadata.tag, str) or metadata.tag.rsplit("}", 1)[-1] != "metadata":
            continue
        for child in list(metadata):
            if not isinstance(child.tag, str):
                continue
            tag_local = child.tag.rsplit("}", 1)[-1]
            if tag_local == "version":
                version_found = (child.text or "").strip()
            elif tag_local == "id":
                package_id_found = (child.text or "").strip()
            elif tag_local == "releaseNotes":
                release_notes = "".join(child.itertext()).strip()
        break

    if package_id_found != package_id:
        raise PlanError(f"nuspec id {package_id_found!r} != expected {package_id!r} in {path.name}")
    if version_found != expected_version:
        raise PlanError(f"nuspec version {version_found!r} != target {expected_version!r} in {path.name}")
    if not release_notes:
        raise PlanError(
            f"Package {package_id} {expected_version} ({path.name}) is missing nuspec `<releaseNotes>` or it is empty. "
            "Changelogs must be embedded before publication."
        )


def find_expected_nupkg(output_dir: Path, package_id: str, version: str) -> Path:
    out = Path(output_dir)
    clean_version = version.split("+", 1)[0]
    exact = out / f"{package_id}.{clean_version}.nupkg"
    if exact.is_file():
        return exact
    matches = [
        p for p in out.glob("*.nupkg")
        if p.name.lower().startswith(package_id.lower() + ".") and p.name.lower().endswith("." + clean_version.lower() + ".nupkg")
    ]
    if len(matches) == 1:
        return matches[0]
    raise PlanError(f"Could not locate expected packed nupkg {exact.name} in {out} (matches: {len(matches)}).")


def _command_without_secret_args(cmd: list[str]) -> str:
    parts = []
    for item in cmd:
        s_item = str(item)
        if s_item.startswith("-p:PackageReleaseNotes=") or s_item.startswith("--api-key="):
            parts.append(s_item.split("=", 1)[0] + "=<redacted-from-log>")
        else:
            parts.append(s_item)
    return " ".join(parts[:16]) + (" ..." if len(parts) > 16 else "")


def default_command_runner(cmd: list[str], env: dict, token: str | None = None) -> subprocess.CompletedProcess:
    proc = subprocess.run(cmd, env=env, capture_output=True, timeout=1800, check=False)
    if proc.returncode != 0:
        out = proc.stdout.decode("utf-8", errors="replace")[-4000:]
        err = proc.stderr.decode("utf-8", errors="replace")[-4000:]
        raise PlanError(
            f"Command failed (exit {proc.returncode}): {_command_without_secret_args(cmd)}\n"
            f"{rs.redact((err + '\n' + out).strip(), [token] if token else [])}"
        )
    return proc


def sync_persisted_manifest(repo_root: Path, manifest_data: dict, selected_version_map: dict[str, str]) -> None:
    """Keep release-manifest.json aligned with persisted `<Version>` values.

    Uses the repository's own `eng/release-manifest.py --write` when present so
    its generator invariant (minimal_policies/coordinated/per-package) owns
    canonical serialization. Otherwise updates per-item `version` fields directly.
    """
    root = Path(repo_root)
    generator = root / "eng" / "release-manifest.py"
    manifest_path = root / "packaging" / "release-manifest.json"
    if not manifest_path.is_file():
        return

    if generator.is_file():
        subprocess.run([sys.executable, str(generator), "--write"], cwd=str(root), check=True)
        subprocess.run([sys.executable, str(generator), "--verify"], cwd=str(root), check=True)
        return

    updated = dict(manifest_data)
    entries = []
    for item in updated.get("packages", []):
        cloned = dict(item)
        if "id" in cloned and "project" in cloned:
            proj_rel = _norm_project_rel(cloned["project"])
            if proj_rel in selected_version_map:
                cloned["version"] = selected_version_map[proj_rel]
        entries.append(cloned)
    updated["packages"] = entries
    rs.atomic_write_text(
        manifest_path,
        json.dumps(updated, indent=2, ensure_ascii=False) + "\n",
    )


def _invoke_runner(runner, cmd: list[str], env: dict, token: str | None) -> subprocess.CompletedProcess:
    result = runner(cmd, env, token)
    if isinstance(result, subprocess.CompletedProcess) and result.returncode != 0:
        stdout_txt = result.stdout if isinstance(result.stdout, str) else (result.stdout or b"").decode("utf-8", errors="replace")
        stderr_txt = result.stderr if isinstance(result.stderr, str) else (result.stderr or b"").decode("utf-8", errors="replace")
        raise PlanError(
            f"Command failed (exit {result.returncode}): {_command_without_secret_args(cmd)}\n"
            f"{rs.redact((stderr_txt + '\n' + stdout_txt).strip(), [token] if token else [])}"
        )
    return result


def execute_publish_plan(
    *,
    repo_root: Path,
    plan: PublishPlan,
    command_runner=None,
    inspector_script: Path | None = None,
    manifest_data: dict | None = None,
    feed=None,
    token: str,
    feed_source_url: str = rs.DEFAULT_NUGET_FEED,
    project_root_for_nuget_conf: Path | None = None,
) -> dict:
    """Execute pack -> inspect -> topological push in dependency order.

    - Every package is packed with its target `<Version>` in csproj TS files
      (NO -p:Version global overrides — those poison ProjectReference versions).
    - Package `<Description>` + commit/file notes embedded into nuspec
      `<releaseNotes>` via `-p:PackageReleaseNotes=` and asserted non-empty by
      independent nuspec XML parsing; `<version>` and `id` asserted.
    - `inspect-package.py` runs on EVERY nupkg before ANY upload is attempted.
    - Intra-repo dependencies pushed before dependents (topological order).
    - Changelogs archived in `packaging/changelogs/` and aggregate regenerated after.
    """
    if plan.mode != "publish":
        raise PlanError("execute_publish_plan requires plan.mode == 'publish' (refusing accidental execute).")
    if not plan.selected_actions:
        return {"published": [], "publishedVersions": {}, "skipped": [a.spec.package_id for a in plan.actions], "mode": "publish"}
    if not token:
        raise rs.FeedAuthError("Publishing requires an explicitly supplied token.")

    root = Path(repo_root).resolve()
    actual_runner = command_runner or default_command_runner
    selected_version_to_proj = {a.spec.project: a.target_version for a in plan.selected_actions}

    non_selected_overlay = {}
    for action in plan.actions:
        if not action.selected and action.on_feed and action.latest_published:
            non_selected_overlay[action.spec.project] = action.latest_published

    all_pack_overrides = dict(non_selected_overlay)
    all_pack_overrides.update(selected_version_to_proj)

    # Reject guaranteed stable-target + prerelease-dependency `NU5104` plans up front,
    # before any NuGet config, restore graph generation, or pack CPU work suffers.
    validate_prerelease_dependency_safety(root, plan)

    inspector_script = Path(inspector_script or (root / "eng" / "inspect-package.py"))
    pack_out_dir = root / "artifacts" / "packages"
    inspector_source_text = inspector_script.read_text(encoding="utf-8") if inspector_script.is_file() else ""
    inspect_supports_expect = "--expect-version" in inspector_source_text
    inspect_supports_releasenotes = "--require-release-notes" in inspector_source_text
    inspector_is_positional = ("--nupkg" not in inspector_source_text and "sys.argv[1]" in inspector_source_text)
    ordered_actions = plan.selected_actions

    with rs.TemporaryNuGetCredentials(
        project_root=project_root_for_nuget_conf or root,
        source_url=feed_source_url,
        token=token,
        username=os.environ.get("GITHUB_ACTOR") or "heretical-ci",
    ) as credentials:
        run_env = credentials.env()
        run_env["DOTNET_CLI_TELEMETRY_OPTOUT"] = "1"
        run_env["DOTNET_NOLOGO"] = "1"
        run_env["GITHUB_TOKEN"] = token

        packed_paths: dict[str, Path] = {}
        # Apply every target `<Version>` up front for the pack context so ProjectReference
        # nuspec floors resolve against exact target versions regardless of pack timing or
        # offline restore cache ordering, and restore all originals cleanly on any exception.
        with TemporaryProjectVersions(root, all_pack_overrides):
            notes_tmp_dir = Path(tempfile.mkdtemp(prefix="heretical-release-notes-props-"))
            os.chmod(notes_tmp_dir, 0o700)
            try:
                for idx_run, action in enumerate(ordered_actions):
                    spec = action.spec
                    csproj_abs = root / spec.project

                    version_plain = action.target_version.split("+", 1)[0]
                    expected_file = pack_out_dir / f"{spec.package_id}.{version_plain}.nupkg"
                    if expected_file.exists():
                        expected_file.unlink()
                    pack_out_dir.mkdir(parents=True, exist_ok=True)

                    notes_markdown = action.changelog.markdown() if action.changelog is not None else (
                        f"## {spec.package_id} {action.target_version}\n\nNo description notes recorded.\n"
                    )
                    props_file_path = notes_tmp_dir / f"{idx_run:03d}-{sanitize_filename_token(spec.package_id)}.props"
                    write_msbuild_notes_props_file(props_file_path, notes_markdown)
                    props_abs_string = str(props_file_path.resolve())

                    # Use `CustomAfterMicrosoftCommonProps` pointing to a generated `.props` manifest
                    # with XML-encoded `<PackageReleaseNotes>` rather than passing text on argv:
                    # MSBuild command-line parser splits multiline `-p:` strings (MSB1006) and strips
                    # embedded quotes, mangling changelog text. A file path argument is line-safe and
                    # preserves every character of the changelog in nuspec `<releaseNotes>`. And NO
                    # `-p:Version` is passed so ProjectReference version metadata stays exact.
                    pack_cmd = [
                        "dotnet", "pack", str(csproj_abs),
                        "--configuration", "Release",
                        "--output", str(pack_out_dir),
                        f"-p:RepositoryCommit={plan.source_commit}",
                        f"-p:CustomAfterMicrosoftCommonProps={props_abs_string}",
                        f"-p:RestoreConfigFile={credentials.config_file}",
                        "-p:RestoreForceEvaluate=true",
                        "-m:1",
                    ]
                    for switch_of_pack in pack_cmd:
                        if switch_of_pack.startswith("-p:"):
                            assert "\n" not in switch_of_pack and "\r" not in switch_of_pack, f"newline inside MSBuild property arg: {switch_of_pack[:50]}"

                    print(f"[publish] Packing {spec.package_id} {action.target_version}", flush=True)
                    _invoke_runner(actual_runner, pack_cmd, run_env, token)

                    packed = find_expected_nupkg(pack_out_dir, spec.package_id, action.target_version)
                    assert_nuspec_version_and_releasenote(packed, spec.package_id, action.target_version)
                    rectify_nuspec_release_text(packed, action.changelog)
                    packed_paths[spec.package_id] = packed

                    if inspector_script.is_file():
                        if inspector_is_positional:
                            parts_project = PurePosixPath(spec.project).parts
                            if len(parts_project) >= 2 and parts_project[0] in ("modules", "packages"):
                                module_dir = root / parts_project[0] / parts_project[1]
                            else:
                                module_dir = csproj_abs.parent
                            inspect_cmd = [sys.executable, str(inspector_script), str(packed), str(module_dir.resolve())]
                        else:
                            inspect_cmd = [sys.executable, str(inspector_script), "--nupkg", str(packed)]
                        if inspect_supports_expect:
                            inspect_cmd += ["--expect-version", action.target_version]
                        if inspect_supports_releasenotes:
                            inspect_cmd += ["--require-release-notes"]
                        print(f"[publish] Inspecting {packed.name}", flush=True)
                        _invoke_runner(actual_runner, inspect_cmd, run_env, token)
            finally:
                shutil.rmtree(notes_tmp_dir, ignore_errors=True)

        # Succeeded pack + inspect: persist selected target `<Version>`s into csprojs for
        # `release-manifest.json` mirroring and the explicit bookkeeping PR branch. Non-selected
        # csprojs keep exact original committed `<Version>`s.
        for action in ordered_actions:
            csproj_abs = root / action.spec.project
            csproj_abs.write_text(
                rc.set_csproj_version_text(csproj_abs.read_text(encoding="utf-8"), action.target_version),
                encoding="utf-8",
            )

        sync_persisted_manifest(root, manifest_data or {}, selected_version_to_proj)
        state_now = load_feed_state(root)

        for action in ordered_actions:
            spec = action.spec
            nupkg_for_action = packed_paths[spec.package_id]
            push_cmd = [
                "dotnet", "nuget", "push", str(nupkg_for_action),
                "--source", feed_source_url,
                "--configfile", credentials.config_file or "",
                "--no-symbols", "--disable-buffering", "--timeout", "600",
            ]
            print(f"[publish] Uploading {spec.package_id} {action.target_version} ...", flush=True)
            _invoke_runner(actual_runner, push_cmd, run_env, token)

            state_now[spec.package_id] = {
                "version": action.target_version,
                "commit": plan.source_commit,
                "timestamp": utc_now_compact(),
            }
            save_feed_state(root, state_now)

            if action.changelog is not None:
                _write_one_archive_file(root, spec.package_id, action.target_version, action.changelog.markdown())

            print(f"[publish] Uploaded {spec.package_id} {action.target_version}.", flush=True)

    archive_root = root / "packaging" / "changelogs"
    if archive_root.exists():
        rc.regenerate_aggregate_changelog(root, archive_root)

    return {
        "published": [a.spec.package_id for a in plan.selected_actions],
        "publishedVersions": {a.spec.package_id: a.target_version for a in plan.selected_actions},
        "skipped": [a.spec.package_id for a in plan.actions if not a.selected],
    }


def rectify_nuspec_release_text(nupkg_path: Path, changelog_target: rc.PackageChangelog | None) -> None:
    """Secondary check that the nuspec releaseNotes contains expected changelog text."""
    if changelog_target is None:
        return
    with zipfile.ZipFile(nupkg_path) as zf:
        names = [n for n in zf.namelist() if n.endswith(".nuspec")]
        raw = zf.read(names[0])
    root = ET.fromstring(raw)
    for elem in root.iter():
        if isinstance(elem.tag, str) and elem.tag.rsplit("}", 1)[-1] == "releaseNotes":
            text_tree = "".join(elem.itertext())
            if text_tree.strip() == changelog_target.markdown().strip():
                return
            raise PlanError(
                f"nuspec releaseNotes for {changelog_target.package_id} does not name the package/version; "
                "possibly stale release notes or unembedded releaseNotes file."
            )


def utc_now_compact() -> str:
    from datetime import datetime, timezone
    return datetime.now(timezone.utc).strftime("%Y-%m-%dT%H:%M:%SZ")


def parse_branch_list(raw: str | None) -> list[str]:
    items = [part.strip() for part in str(raw or "master").split(",") if part.strip()]
    return items or ["master"]


def safe_branch_name(name: str) -> str:
    value = str(name).strip()
    if not re.fullmatch(r"[A-Za-z0-9._-]+(?:/[A-Za-z0-9._-]+)*", value) or ".." in value:
        raise PlanError(f"Unsafe git branch name for bookkeeping push: {name!r}")
    return value


def resolve_remote_owner_repo(repo_root: Path, remote: str = "origin") -> tuple[str, str]:
    raw = rs.run_git(repo_root, ["config", "--get", f"remote.{remote}.url"], check=False).strip()
    match = re.search(r"github\.com[:/]([^/:\s]+)/([^/:\s]+?)(?:\.git)?$", raw)
    if match:
        return match.group(1), match.group(2)
    raise PlanError(f"Cannot derive GitHub owner/repository from URL for remote '{remote}' ({raw!r}); set GITHUB_REPOSITORY=owner/name.")


def emit_bookkeeping_branch(
    *,
    repo_root: Path,
    source_head: str,
    branch_name: str,
    files_to_commit: list[str],
    commit_message: str,
    token: str,
) -> str:
    """Create a commit on `branch_name` from `source_head` WITHOUT touching user index/branch.

    Uses a temporary `GIT_INDEX_FILE` plus git plumbing (read-tree / add / write-tree /
    commit-tree), so working tree and primary git index are preserved. Pushes exact
    commit SHA to `refs/heads/<branch>`. Never writes directly to master and never uses --force.

    Returns the new commit SHA on the pushed branch.
    """
    root = Path(repo_root).resolve()
    clean_branch = safe_branch_name(branch_name)
    check_out = set()
    normalized_files = []
    for item in files_to_commit:
        rel = normalize_tracked_repo_path(item)
        p = root / rel
        if not p.is_file() and rel not in check_out:
            # File deleted? only allow deletion when tracked by git already.
            tracked = subprocess.run(
                ["git", "-C", str(root), "ls-files", "--error-unmatch", "--", rel],
                capture_output=True, timeout=20, check=False,
            )
            if tracked.returncode != 0:
                continue
            check_out.add(rel)
        if rel not in normalized_files:
            normalized_files.append(rel)
    if not normalized_files:
        return ""

    tmp_dir = Path(tempfile.mkdtemp(prefix="hs-bookkeep-index-"))
    os.chmod(tmp_dir, 0o700)
    try:
        index_file = tmp_dir / "git-index"
        index_env = dict(os.environ)
        index_env["GIT_INDEX_FILE"] = str(index_file)
        index_env["GIT_AUTHOR_NAME"] = "Heretical Release CI"
        index_env["GIT_AUTHOR_EMAIL"] = "ci@heretical-solutions.com"
        index_env["GIT_COMMITTER_NAME"] = index_env["GIT_AUTHOR_NAME"]
        index_env["GIT_COMMITTER_EMAIL"] = index_env["GIT_AUTHOR_EMAIL"]

        rs.run_git(root, ["read-tree", source_head], env=index_env)
        existing_add, deleted = [], []
        for rel in normalized_files:
            if (root / rel).is_file():
                existing_add.append(rel)
            else:
                deleted.append(rel)
        if existing_add:
            rs.run_git(root, ["add", "--"] + existing_add, env=index_env)
        if deleted:
            rs.run_git(root, ["rm", "--cached", "-q", "--"] + deleted, env=index_env)
        tree_sha = rs.run_git(root, ["write-tree"], env=index_env).strip()

        parent_tree = rs.run_git(root, ["rev-parse", f"{source_head}^{{tree}}"], env=index_env).strip()
        with rs.temporary_git_token_token_environment(token, safe_directories=[root]) as (auth_env, secrets):
            push_env = dict(index_env)
            push_env.update(auth_env)
            commit_sha = rs.run_git(
                root, ["commit-tree", tree_sha, "-p", source_head, "-m", commit_message[:120]],
                env=push_env,
            ).strip()
            if parent_tree == tree_sha:
                print("[bookkeeping] No file changes to commit into bookkeeping branch.", flush=True)
                return ""
            rs.run_git(
                root,
                ["push", "origin", f"{commit_sha}:refs/heads/{clean_branch}"],
                env=push_env, check=True, secrets=secrets, timeout=120,
            )
            return commit_sha
    except rs.GitCommandError as error:
        raise PlanError(
            "Publishing succeeded on the feed, but pushing the bookkeeping branch failed. "
            f"Error: {rs.redact(error, [token])}"
        ) from None
    finally:
        shutil.rmtree(tmp_dir, ignore_errors=True)


def normalize_tracked_repo_path(item: str) -> str:
    p = PurePosixPath(str(item).replace("\\", "/"))
    if p.is_absolute() or ".." in p.parts or not parts_safe(p):
        raise PlanError(f"Unsafe path in bookkeeping allowlist: {item!r}")
    return p.as_posix()


def parts_safe(p: PurePosixPath) -> bool:
    return bool(p.parts) and all(part not in ("", ".") and not part.startswith(":") for part in p.parts)


def resolved_github_api_base(explicit_base: str | None = None) -> str:
    """Resolve REST API base: optional env override (`PUBLISH_GITHUB_API_BASE` / `GITHUB_API_URL`) else explicit."""
    env_base = (os.environ.get("PUBLISH_GITHUB_API_BASE") or os.environ.get("GITHUB_API_URL") or "").strip()
    chosen = env_base or (explicit_base or rs.DEFAULT_GITHUB_API)
    return chosen.rstrip("/")


def _github_json_request(url: str, token: str, method: str = "POST", body_obj: dict | None = None):
    body = json.dumps(body_obj).encode("utf-8") if body_obj is not None else None
    headers = {
        "Accept": "application/vnd.github+json",
        "Authorization": f"Bearer {token}",
        "Content-Type": "application/json",
        "User-Agent": "heretical-release-semver/1.0",
        "X-GitHub-Api-Version": "2022-11-28",
    }
    req = urllib.request.Request(url, data=body, headers=headers, method=method)
    secrets = [token] if token else []
    try:
        with urllib.request.urlopen(req, timeout=30) as response:
            raw = response.read()
            data = json.loads(raw.decode("utf-8")) if raw else {}
            return int(getattr(response, "status", 200)), data
    except urllib.error.HTTPError as error:
        detail = ""
        try:
            detail = error.read(2048).decode("utf-8", errors="replace")
        except Exception:
            detail = ""
        detail = rs.redact(detail, secrets).replace("\n", " ")[:300]
        raise rs.FeedError(f"GitHub REST HTTP {error.code} on {url.split('?')[0]}: {detail}") from None


def open_bookkeeping_pull_request(
    *,
    repo_root: Path,
    branch_name: str,
    base_branch: str,
    title: str,
    body_markdown: str,
    token: str,
    api_base: str = rs.DEFAULT_GITHUB_API,
) -> str:
    """Open a GitHub PR for a pushed bookkeeping branch via REST (token in Authorization header)."""
    env_repo = os.environ.get("GITHUB_REPOSITORY")
    try:
        if env_repo and "/" in env_repo:
            owner, name = env_repo.split("/", 1)
        else:
            owner, name = resolve_remote_owner_repo(repo_root, "origin")
    except PlanError:
        owner, name = (env_repo.split("/", 1) if env_repo and "/" in env_repo else ("Heretical-Solutions", "Heretical-Engine-Modules-Dev"))

    url = f"{resolved_github_api_base(api_base)}/repos/{urllib.parse.quote(owner)}/{urllib.parse.quote(name)}/pulls"
    compare_url = (
        f"https://github.com/{owner}/{name}/compare/"
        f"{urllib.parse.quote(base_branch, safe='')}...{urllib.parse.quote(branch_name, safe='')}?expand=1"
    )
    try:
        status, data = _github_json_request(
            url, token, "POST",
            {"title": title, "head": branch_name, "base": base_branch, "body": body_markdown[:60000]},
        )
        if status == 201 and isinstance(data, dict) and data.get("html_url"):
            return str(data["html_url"])
    except rs.FeedError as error:
        print(
            f"[bookkeeping] WARNING: could not open a PR automatically "
            f"(token may only have write:packages scope). {error}",
            file=sys.stderr, flush=True,
        )

    try:
        q_owner = urllib.parse.quote(f"{owner}:{branch_name}", safe="")
        data_list = _github_json_request(f"{url}?head={str(q_owner)}&state=open", token, "GET")
        if isinstance(data_list, list) and data_list and isinstance(data_list[0], dict) and data_list[0].get("html_url"):
            return str(data_list[0]["html_url"])
    except Exception:
        pass
    print(
        f"[bookkeeping] Open this URL to create the PR for branch '{branch_name}': {compare_url}",
        file=sys.stderr, flush=True,
    )
    return compare_url


def create_package_github_releases(
    *,
    repo_root: Path,
    plan: PublishPlan,
    token: str,
    api_base: str = rs.DEFAULT_GITHUB_API,
) -> list[str]:
    """Create one GitHub Release per published package version (tag `<PackageId>/<version>`)."""
    env_repo = os.environ.get("GITHUB_REPOSITORY")
    if env_repo and "/" in env_repo:
        owner, name = env_repo.split("/", 1)
    else:
        owner, name = resolve_remote_owner_repo(repo_root, "origin")
    created_urls = []
    endpoint = f"{resolved_github_api_base(api_base)}/repos/{urllib.parse.quote(owner)}/{urllib.parse.quote(name)}/releases"
    for action in plan.selected_actions:
        tag = f"{action.spec.package_id}/{action.target_version}"
        notes = action.changelog.markdown() if action.changelog is not None else f"Package {action.spec.package_id} {action.target_version}"
        payload = {
            "tag_name": tag,
            "target_commitish": plan.source_commit,
            "name": f"{action.spec.package_id} {action.target_version}",
            "body": notes[:120000],
            "draft": False,
            "prerelease": rs.version_has_suffix(action.target_version),
            "generate_release_notes": False,
        }
        try:
            status, data = _github_json_request(endpoint, token, "POST", payload)
            if status in (201, 200) and isinstance(data, dict) and data.get("html_url"):
                created_urls.append(str(data["html_url"]))
            else:
                raise PlanError(f"Unexpected response status {status} creating GitHub release {tag}")
        except rs.FeedError as error:
            msg = str(error)
            if "HTTP 422" in msg:
                print(f"[github-release] Existing release/tag for {tag} detected; skipping release creation (no overwrite).", flush=True)
                continue
            raise
    return created_urls


class OfflineStateFeedView:
    """Feed-view stub used with `--offline` to rank versions from feed-state.json."""

    def __init__(self, feed_state: dict):
        self.feed_state = feed_state or {}

    def versions_for(self, package_id: str, refresh: bool = False) -> list[str]:
        record = None
        for key, value in self.feed_state.items():
            if str(key).lower() == package_id.lower():
                record = value
                break
        ver = state_version(record)
        return [ver] if ver else []


def read_repo_github_feed_source(repo_root: Path, explicit_arg: str | None = None) -> str:
    """Read NuGet feed URL from optional CLI arg, env, or repo NuGet.config (never secrets)."""
    env_url = (os.environ.get("GITHUB_PACKAGES_FEED_SOURCE") or "").strip()
    source = (explicit_arg or env_url or "").strip()
    if source:
        return source
    root = Path(repo_root)
    for name in ("NuGet.config", "NuGet.Config", "nuget.config"):
        cfg = root / name
        if not cfg.is_file():
            continue
        try:
            text = cfg.read_text(encoding="utf-8")
            tree = ET.fromstring(text)
        except Exception:
            continue
        for elem in tree.iter():
            if isinstance(elem.tag, str) and elem.tag.rsplit("}", 1)[-1] == "add":
                val = elem.attrib.get("value", "")
                if "nuget.pkg.github.com" in val:
                    return val
    return rs.DEFAULT_NUGET_FEED


def build_checkpoint_git_env(repo_root: Path) -> dict:
    """Contiguous GIT_CONFIG env for safe.directory without token helpers."""
    env = dict(os.environ)
    pairs = []
    try:
        count_declared = int(env.get("GIT_CONFIG_COUNT", "0") or 0)
    except ValueError:
        count_declared = 0
    for i in range(max(0, min(count_declared, 64))):
        k = env.get(f"GIT_CONFIG_KEY_{i}")
        v = env.get(f"GIT_CONFIG_VALUE_{i}")
        if k is not None and v is not None:
            pairs.append((k, v))
    for k in list(env.keys()):
        if k.startswith("GIT_CONFIG_KEY_") or k.startswith("GIT_CONFIG_VALUE_") or k == "GIT_CONFIG_COUNT":
            env.pop(k, None)
    if ("safe.directory", str(Path(repo_root).resolve())) not in pairs:
        pairs.append(("safe.directory", str(Path(repo_root).resolve())))
    for idx, (k, v) in enumerate(pairs):
        env[f"GIT_CONFIG_KEY_{idx}"] = k
        env[f"GIT_CONFIG_VALUE_{idx}"] = v
    env["GIT_CONFIG_COUNT"] = str(len(pairs))
    env["GIT_OPTIONAL_LOCKS"] = "0"
    env["GIT_TERMINAL_PROMPT"] = "0"
    return env


def add_publish_cli_arguments(parser) -> None:
    mode_group = parser.add_mutually_exclusive_group()
    mode_group.add_argument(
        "--dry-run", action="store_true",
        help="Plan only: compute SemVer target versions and print changelogs to artifacts/; never modify repo tracked files.",
    )
    mode_group.add_argument(
        "--confirm-publish", "--publish", action="store_true",
        help="Explicitly authorize pack, inspect, changelog creation, and upload (never interactive).",
    )
    rs.add_semver_policy_arguments(parser, packages_flag=True)
    parser.add_argument("--force-all", action="store_true", help="Publish every manifest package (independent of diff).")
    parser.add_argument("--mark-all", dest="force_all", action="store_true", default=None, help="Alias for --force-all: mark ALL manifest packages as needing a version bump on this run (ignore source diff).")
    parser.add_argument("--ignore-bump-request", action="store_true", help="Ignore packaging/bump-request.json mark request and never consume it.")
    parser.add_argument("--changed-only", dest="force_all", action="store_false", help="Select only packages with substantive changes (default for multi-package publishers; overrides an outer wrapper default --force-all).")
    parser.add_argument(
        "--propagate", action="store_true",
        help="Also bump/publish transitive intra-repo dependents of selected packages (default off so leaf fixes do not resize a 250+ package wave).",
    )
    parser.add_argument("--offline", action="store_true", help="Dry-run only: plan from packaging/feed-state.json without network calls.")
    parser.add_argument("--verbose", action="store_true", help="Print skipped package lines in addition to selected packages.")
    parser.add_argument("--github-releases", action="store_true", help="On --confirm-publish also create GitHub Releases tagged `<PackageId>/<version>`.")
    parser.add_argument("--allow-dirty", action="store_true", help="Allow --confirm-publish with a dirty working tree (explicit local override only; not recommended).")
    parser.add_argument(
        "--allowed-branches", default=None, metavar="LIST",
        help="Comma-separated branch names allowed for --confirm-publish (default 'master' or PUBLISH_ALLOWED_BRANCHES).",
    )
    parser.add_argument("--manifest", default=None, metavar="PATH", help="Optional manifest path (default packaging/release-manifest.json).")
    parser.add_argument("--csproj-glob", default="modules/*/src/*/*.csproj", help="Fallback .csproj glob when manifest does not exist.")
    parser.add_argument("--inspector", default=None, metavar="PATH", help="Path to package inspector (default eng/inspect-package.py).")
    parser.add_argument("--owner", default=rs.DEFAULT_OWNER, help="GitHub Packages owner organization prefix (default Heretical-Solutions).")
    parser.add_argument("--feed-source", default=None, metavar="URL", help="NuGet v3 service index URL (default derived from repo NuGet.config).")
    parser.add_argument(
        "--bookkeeping-branch", default=None, metavar="BRANCH",
        help="After --confirm-publish, commit only version/feed-state/changelog files onto this new branch and push it, opening a PR if token scope allows (never commits directly to master).",
    )
    parser.add_argument("--json-output", default=None, metavar="PATH", help="Write machine-readable plan/result JSON to the specified path.")
    parser.add_argument("--extra-scope", action="append", default=None, metavar="PATH", help="Additional repository-relative scope path (repeated) for change detection.")
    parser.add_argument("--repo-root", default=None, metavar="DIR", help="Repository root directory (default repository containing this script; used by multi-repo orchestration/tests).")


def _local_git_simple(root: Path, args: list[str]) -> str:
    return rc.run_git_sh(root, args)


def _local_branch_name(root: Path) -> str:
    branch = rs.run_git(root, ["branch", "--show-current"], check=False).split("\n")[0].strip()
    return branch or os.environ.get("CI_COMMIT_BRANCH", "").strip()


def _dirty_working_tree(root: Path) -> bool:
    porcelain = rs.run_git(root, ["status", "--porcelain"], check=True)
    return bool(porcelain.strip())


def collect_bookkeeping_files(repo_root: Path, plan: PublishPlan) -> list[str]:
    """Explicit list of publish-bookkeeping files (never globbing workspace-wide)."""
    root = Path(repo_root)
    allowed = []
    for action in plan.selected_actions:
        rel = normalize_tracked_repo_path(action.spec.project)
        if rel not in allowed:
            allowed.append(rel)
    for candidate in ("packaging/feed-state.json", "packaging/release-manifest.json"):
        if (root / candidate).is_file() and candidate not in allowed:
            allowed.append(candidate)
    # When a tracked bump-request marker was consumed (deleted) or otherwise tracked-changed, include it for bookkeeping:
    intent_file_rel = "packaging/bump-request.json"
    if intent_file_rel not in allowed:
        clean_status = rs.run_git(root, ["status", "--porcelain", "--", intent_file_rel], check=False).strip()
        if clean_status:
            allowed.append(intent_file_rel)
    changelogs_dir = root / "packaging" / "changelogs"
    if changelogs_dir.is_dir():
        for p in sorted(changelogs_dir.rglob("*.md")):
            if p.is_file():
                rel = p.relative_to(root).as_posix()
                if rel not in allowed:
                    allowed.append(rel)
    return allowed


def run_publish_pipeline(
    repo_root: Path,
    args,
    environ: dict | None = None,
    feed_client=None,
    command_runner=None,
) -> dict:
    """Programmatic entry point for dry-run planning and --confirm-publish execution."""
    env = os.environ if environ is None else environ
    root = Path(repo_root).resolve()
    mode = "publish" if bool(args.confirm_publish) else "dry-run"
    if mode == "publish" and args.dry_run:
        raise SemVerError("Conflicting flags: --dry-run and --confirm-publish are mutually exclusive.")
    if args.offline and mode == "publish":
        raise SemVerError("--offline is a preview-only mode and cannot be combined with --confirm-publish.")

    policy = rs.resolve_version_policy(args, env)
    feed_source_url = read_repo_github_feed_source(root, args.feed_source)

    allowed_branches = parse_branch_list(args.allowed_branches or env.get("PUBLISH_ALLOWED_BRANCHES"))
    current_branch = _local_branch_name(root)
    if mode == "publish":
        if allowed_branches and current_branch not in allowed_branches:
            raise PlanError(
                f"--confirm-publish refused from branch {current_branch or '<detached>'!r}; "
                f"allowed branches: {allowed_branches}. Pass --allowed-branches explicitly from an authorized pipeline."
            )
        if _dirty_working_tree(root) and not args.allow_dirty:
            raise PlanError(
                "Refusing --confirm-publish on a dirty working tree (uncommitted source edits can silently alter packages "
                "without matching recorded baseline commits). Commit or stash changes, or run --dry-run."
            )

    token = None
    feed_obj = feed_client
    if mode == "publish":
        token = rs.load_token(required=True, environ=env)
        if feed_obj is None:
            feed_obj = rs.GitHubPackagesFeed(owner=args.owner, token=token)
    elif args.offline:
        offline_state_root = load_feed_state(root)
        feed_obj = OfflineStateFeedView(offline_state_root)
    else:
        if feed_client is not None:
            feed_obj = feed_client
            token = rs.load_token(required=False, environ=env)
        else:
            token = rs.load_token(required=False, environ=env)
            if not token:
                raise rs.FeedAuthError(
                    "--dry-run queries the live GitHub Packages feed to compare published versions: set GITHUB_TOKEN "
                    "(with read:packages), or pass --offline to preview using versions in packaging/feed-state.json only."
                )
            feed_obj = rs.GitHubPackagesFeed(owner=args.owner, token=token)

    manifest_file = (Path(args.manifest) if Path(args.manifest).is_absolute() else root / args.manifest) if args.manifest else None
    specs, manifest_data = load_package_specs(
        root, manifest_path=manifest_file, fallback_csproj_glob=args.csproj_glob
    )
    adjacency = project_reference_graph(root, specs)
    snapshot = rc.RepoSnapshot(root, git_env=build_checkpoint_git_env(root))

    requested = None
    if args.packages is not None:
        requested = list(args.packages)
    elif (env.get("PUBLISH_PACKAGES") or "").strip():
        requested = [env["PUBLISH_PACKAGES"]]

    import publish_intent as _publish_intent_module
    try:
        (
            bump_intent_marker_for_run,
            policy,
            requested_after_intent_marker,
            force_all_for_plan,
            _intent_marker_runtime_active,
        ) = _publish_intent_module.apply_bump_request_to_run(root, args, env, policy, requested)
    except _publish_intent_module.BumpRequestError as intent_error:
        raise PlanError(str(intent_error)) from intent_error
    requested = requested_after_intent_marker

    level_explicit = (args.bump is not None) or (args.bump is not None) or bool((env.get("PUBLISH_BUMP") or "").strip()) or (bump_intent_marker_for_run is not None and bump_intent_marker_for_run.get("bumpLevel") is not None)

    with rs.temporary_git_token_token_environment(
        token,
        safe_directories=[root],
    ) as (plan_git_env, _plan_secrets):
        _pg_env = dict(os.environ)
        for _pk in list(_pg_env.keys()):
            if _pk.startswith("GIT_CONFIG_KEY_") or _pk.startswith("GIT_CONFIG_VALUE_") or _pk == "GIT_CONFIG_COUNT":
                _pg_env.pop(_pk, None)
        _pg_env.update(plan_git_env)
        snapshot = rc.RepoSnapshot(root, git_env=_pg_env)
        plan = build_publish_plan(
            repo_root=root,
            specs=specs,
            manifest_data=manifest_data,
            adjacency=adjacency,
            snapshot=snapshot,
            feed=feed_obj,
            policy=policy,
            mode=mode,
            requested_ids=requested,
            force_all=force_all_for_plan,
            propagate_dependents=bool(args.propagate),
            allowed_branches=allowed_branches,
            feed_state=load_feed_state(root),
            level_explicit=level_explicit,
            auto_fetch_history=(mode == "publish") or (not args.offline and bool(token)),
            token_for_fetch=token,
            extra_scope_paths=args.extra_scope,
        )

    selected_actions = plan.selected_actions
    _print_plan_summary(plan, verbose=bool(args.verbose))
    print(f"Changelogs: {len(selected_actions)} package release note(s).", flush=True)

    selected_changs = [a.changelog for a in selected_actions if a.changelog is not None]
    rc.write_release_changelogs(
        root, selected_changs, persist_archive=False,
        audit_subdir=("dry-run" if mode == "dry-run" else "publish-run"),
    )
    # Always include machine readable plan JSON in artifacts/changelogs/plan.json
    rs.atomic_write_text(
        root / "artifacts" / "changelogs" / "plan.json",
        json.dumps(plan.to_reference_dict(), indent=2, ensure_ascii=False) + "\n",
    )

    if mode == "dry-run":
        result_doc = {
            "mode": "dry-run",
            "selected": [a.spec.package_id for a in selected_actions],
            "targetVersions": {a.spec.package_id: a.target_version for a in selected_actions},
            "plan": plan.to_reference_dict()["packages"],
        }
        if args.json_output:
            rs.atomic_write_text(Path(args.json_output), json.dumps(result_doc, indent=2) + "\n")
        return result_doc

    if not plan.selected_actions:
        result_doc = {
            "mode": "publish",
            "published": [],
            "publishedVersions": {},
            "skipped": [a.spec.package_id for a in plan.actions if not a.selected],
        }
        if args.json_output:
            rs.atomic_write_text(Path(args.json_output), json.dumps(result_doc, indent=2) + "\n")
        return result_doc

    result_doc = execute_publish_plan(
        repo_root=root,
        plan=plan,
        command_runner=command_runner,
        inspector_script=(Path(args.inspector) if Path(args.inspector).is_absolute() else root / args.inspector) if args.inspector else None,
        manifest_data=manifest_data,
        feed=feed_obj,
        token=token or "",
        feed_source_url=feed_source_url,
    )
    result_doc["mode"] = "publish"
    if bump_intent_marker_for_run is not None and result_doc.get("published"):
        # Consume-once on real publish only: remove marker file so bookkeeping commit can record its deletion.
        # Guard deletion by matching bytes vs parsed marker version so only deletes identical intent content.
        marker_file_to_consume = root / _publish_intent_module.BUMP_REQUEST_PATH
        if marker_file_to_consume.is_file():
            marker_serial_now = marker_file_to_consume.read_text(encoding="utf-8")
            if marker_serial_now == _publish_intent_module.serialize_bump_request(bump_intent_marker_for_run):
                marker_file_to_consume.unlink()
                result_doc["bumpRequestConsumedPath"] = _publish_intent_module.BUMP_REQUEST_PATH

    if args.github_releases:
        release_page_urls = create_package_github_releases(repo_root=root, plan=plan, token=token or "")
        result_doc["githubReleaseUrls"] = release_page_urls

    chosen_bk_name = args.bookkeeping_branch or (env.get("PUBLISH_BOOKKEEPING_BRANCH") or "").strip()
    if chosen_bk_name:
        try:
            chosen_branch_safe = safe_branch_name(chosen_bk_name)
            bookfiles = collect_bookkeeping_files(root, plan)
            commit_sha = emit_bookkeeping_branch(
                repo_root=root,
                source_head=plan.source_commit,
                branch_name=chosen_branch_safe,
                files_to_commit=bookfiles,
                commit_message=f"chore: publish bookkeeping (SemVer + changelogs): {', '.join(result_doc.get('publishedVersions', {}).keys())}",
                token=token or "",
            )
            result_doc["bookkeepingBranch"] = chosen_branch_safe
            if commit_sha:
                base_branch = parse_branch_list(args.allowed_branches)[0]
                body_parts = [
                    "## Automated SemVer publish bookkeeping\n\n",
                    "This PR updates `<Version>` tags, `packaging/feed-state.json`, and `packaging/changelogs/` "
                    "for the packages that were published in this release run.\n\n",
                ]
                for version_entry in selected_actions:
                    body_parts.append("\n---\n")
                    if version_entry.changelog:
                        body_parts.append(version_entry.changelog.markdown())
                pr_url = open_bookkeeping_pull_request(
                    repo_root=root,
                    branch_name=chosen_branch_safe,
                    base_branch=base_branch,
                    title="chore: SemVer publish bookkeeping and package changelogs",
                    body_markdown="".join(body_parts),
                    token=token or "",
                )
                result_doc["bookkeepingPullRequest"] = pr_url
        except (PlanError, rs.ReleaseError, subprocess.TimeoutExpired) as error_pre:
            detail_warn = rs.redact(str(error_pre), [token or ""])
            print(
                "[bookkeeping] WARNING: packages WERE published to GitHub Packages successfully, but auto-creating the "
                f"bookkeeping PR/branch did not succeed: {detail_warn}\n"
                "Packages on the feed are immutable and correct; next runs bump from live feed latest anyway. "
                "To persist commit/changelogs explicitly on git, run with a local checkout or a token with repo/{pull_requests} write scope.",
                flush=True,
            )
            result_doc["bookkeepingWarning"] = detail_warn

    if args.json_output:
        rs.atomic_write_text(Path(args.json_output), json.dumps(result_doc, indent=2, ensure_ascii=False) + "\n")
    return result_doc


def _print_plan_summary(plan: PublishPlan, *, verbose: bool = False) -> None:
    mode_label = "DRY RUN (no file changes on tracked files or pushes)" if plan.mode == "dry-run" else "CONFIRMED PUBLISH"
    print(f"\n=== {mode_label}: branch={plan.current_branch or '(detached)'} head={plan.source_commit[:12]} ===", flush=True)
    selected = [a for a in plan.actions if a.selected]
    skipped = [a for a in plan.actions if not a.selected]
    for action in plan.actions:
        if not action.selected and not verbose:
            continue
        status = "PUBLISH" if action.selected else "SKIP"
        new_v = action.target_version if action.selected else action.current_project_version
        print(
            f"  {status:7}  {action.spec.package_id:<38}  {action.current_project_version or '-'} -> {new_v or '-'}"
            f"  (latest feed: {action.latest_published or 'none'})",
            flush=True,
        )
        if action.selected and action.reasons:
            for reason in action.reasons[:4]:
                print(f"             reason: {reason}", flush=True)
        elif not action.selected and verbose and action.skipped_reason:
            print(f"             reason: {action.skipped_reason}", flush=True)
    print(f"Summary: {len(selected)} publish, {len(skipped)} skip.\n", flush=True)




def _build_arg_parser():
    import argparse
    parser = argparse.ArgumentParser(
        description=(
            "SemVer per-package publisher: patch bump by default; --minor / --major bump levels; "
            "--suffix supplies pre-release tags (e.g. alpha); embeds and archives description-diff changelogs. "
            "Dry-run by default; requires --confirm-publish to modify/upload packages."
        )
    )
    add_publish_cli_arguments(parser)
    return parser


def main(argv: list[str] | None = None) -> int:
    parser = _build_arg_parser()
    came_fixed_tokens = list(sys.argv[1:]) if argv is None else [str(a) for a in (argv or ())]
    env_args_text = (os.environ.get("PUBLISH_ARGS") or "").strip()
    if env_args_text:
        import shlex as _shlex_safe
        try:
            # shlex.parse splits tokens into an argv list only — NEVER tokenized by a shell, so quoting is only
            # whitespace handling on literal words; `$(...)`/`;` remain plain string arguments rejected by argparse.
            safe_env_tokens = _shlex_safe.split(env_args_text, posix=True)
        except ValueError as env_syntax_error:
            parser.error(f"Invalid token quoting in PUBLISH_ARGS: {env_syntax_error}")
        came_fixed_tokens = safe_env_tokens + came_fixed_tokens
    try:
        args = parser.parse_args(came_fixed_tokens)
    except SystemExit as exc:
        raise exc

    args_ns_root = args.repo_root
    root = Path(args_ns_root).resolve() if args_ns_root else Path(__file__).resolve().parents[1]
    if (os.environ.get("PUBLISH_DRY_RUN") or "").strip().lower() in ("1", "true", "yes"):
        args.confirm_publish = False
        args.dry_run = True
    try:
        rs.resolve_version_policy(args, os.environ)
    except rs.SemVerError as error:
        parser.error(str(error))
        return 2

    environment_snapshot = dict(os.environ)
    try:
        run_publish_pipeline(root, args, environ=environment_snapshot)
        return 0
    except (rs.ReleaseError, rc.ChangelogError, PlanError) as error:
        safe_text = rs.redact(str(error), [os.environ.get("GITHUB_TOKEN")])
        print(f"error: {safe_text}", file=sys.stderr, flush=True)
        return 1 if "--confirm-publish" in (argv if argv is not None else sys.argv[1:]) else 2
    except KeyboardInterrupt:
        print("error: release pipeline interrupted by user; no new package upload was started by this Ctrl+C handler.", file=sys.stderr)
        return 130





def write_msbuild_notes_props_file(props_path: Path, notes_markdown: str) -> None:
    """Write a private (0600) MSBuild `.props` file carrying `<PackageReleaseNotes>` value."""
    clean_string = re.sub(r"[\x00-\x08\x0b\x0c\x0e-\x1f]", "", notes_markdown or "")
    if not clean_string.strip():
        clean_string = "Release package notes unavailable."
    proj = ET.Element("Project")
    group = ET.SubElement(proj, "PropertyGroup")
    node = ET.SubElement(group, "PackageReleaseNotes")
    node.text = clean_string
    ET.indent(proj, space="  ")
    raw = ET.tostring(proj, encoding="utf-8", xml_declaration=True)
    path = Path(props_path)
    path.parent.mkdir(parents=True, exist_ok=True)
    fd = os.open(str(path), os.O_WRONLY | os.O_CREAT | os.O_EXCL, 0o600)
    with os.fdopen(fd, "wb") as handle:
        handle.write(raw)
    os.chmod(path, 0o600)


def sanitize_filename_token(package_id: str) -> str:
    clean = re.sub(r"[^A-Za-z0-9_.-]", "_", str(package_id))
    return clean[:80] or "package"


if __name__ == "__main__":
    sys.exit(main())
