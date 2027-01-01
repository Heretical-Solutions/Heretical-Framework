#!/usr/bin/env python3
"""Package-description diff changelogs and safe csproj version mutation helpers.

Changelog policy (shared by promote and publish flows):
- Changes to each package's `<Description>` in its `.csproj` (or packaged nuspec)
  are diffed between the package's last published baseline commit and target ref
  and emitted in human-readable Added/Removed/Updated wording bullets.
- Commits and files that actually touch the owning package module/project are
  listed, while purely mechanical version bookkeeping (e.g. `<Version>` bumps,
  `"version"` fields in feed-state/release-manifest, and changelogs themselves)
  is ignored so publishing never loops on its own state updates.
- Markdown content built from untrusted commit messages / descriptions strips
  ANSI/control sequences and HTML-escapes angle brackets and backticks so
  untrusted commit text cannot inject HTML or break the XML nuspec metadata.
- Changelogs are rendered both for nuspec `<releaseNotes>` (published INSIDE the
  `.nupkg`, displayed on NuGet package pages) and for repository archive files
  under `packaging/changelogs/<PackageId>/<Version>.md` + an aggregate
  `packaging/changelogs/CHANGELOG.md`.

Stdlib only.
"""
from __future__ import annotations

from dataclasses import dataclass, field
import difflib
import json
import html
import os
from pathlib import Path, PurePosixPath
import re
import subprocess
import sys
from typing import Iterable
import xml.etree.ElementTree as ET

_ENG_MODULE_DIR = str(Path(__file__).resolve().parent)
if _ENG_MODULE_DIR not in sys.path:
    sys.path.insert(0, _ENG_MODULE_DIR)


class ChangelogError(RuntimeError):
    """Raised on invalid csproj XML or git I/O for changelog generation."""


HEX_SHA_RE = re.compile(r"^[0-9a-fA-F]{7,64}$")
ANSI_ESCAPE_RE = re.compile(r"\x1b\[[0-9;:*?]*[ -/]*[@-~]|\x1b\][^\x07\x1b]*(?:\x07|\x1b\\)")
CONTROL_CHAR_RE = re.compile(r"[\x00-\x08\x0b-\x1f\x7f-\x9f]")
VERSION_ELEMENT_RE = re.compile(r"(<Version(?=[\s/>])(?:\s[^>]*)?>)([^<]*)(</Version>)", re.DOTALL)
XML_COMMENT_OR_CDATA_RE = re.compile(r"<!--.*?-->|<!\[CDATA\[.*?\]\]>", re.DOTALL)

MECHANICAL_FILE_PREFIXES = ("packaging/changelogs/",)
MECHANICAL_FILE_EXACT = {"packaging/feed-state.json"}
VERSION_TEXT_LINE_RE = re.compile(r"^\s*<Version(?:\s[^>]*)?>[^<]*</Version>\s*$")
JSON_VERSION_LINE_RE = re.compile(r'^\s*"version"\s*:\s*"[^"]*"\s*,?\s*$')


def sanitize_plain(input_text: str | None) -> str:
    """Strip ANSI escapes and control chars, collapse whitespace runs to single spaces."""
    if not input_text:
        return ""
    cleaned = ANSI_ESCAPE_RE.sub("", str(input_text))
    cleaned = CONTROL_CHAR_RE.sub("", cleaned)
    return " ".join(cleaned.split())


def html_escape_text(input_text: str | None) -> str:
    return html.escape(sanitize_plain(input_text), quote=False)


def quote_fragment(input_text: str | None, limit: int = 240) -> str:
    """Render a short single-line fragment safe inside HTML/markdown."""
    clean = html_escape_text(input_text).replace('"', "&quot;")
    clean = clean.replace("`", "'")
    if len(clean) > limit:
        clean = clean[:max(0, limit - 3)].rstrip() + "..."
    return f'"{clean}"'


def clip(text: str, limit: int) -> str:
    text = sanitize_plain(text)
    if len(text) <= limit:
        return text
    return text[:max(0, limit - 3)].rstrip() + "..."


def format_code_span(value: str) -> str:
    safe = html_escape_text(value).replace("`", "'")
    return f"`{safe}`"


def _special_xml_spans(xml_text: str) -> list[tuple[int, int]]:
    return [(m.start(), m.end()) for m in XML_COMMENT_OR_CDATA_RE.finditer(xml_text or "")]


def _position_in_spans(pos: int, spans: list[tuple[int, int]]) -> bool:
    for start, end in spans:
        if start <= pos < end:
            return True
    return False


def _parse_xml_safe(xml_text: str, context: str = "XML") -> ET.Element:
    if not isinstance(xml_text, str) or "<!DOCTYPE" in xml_text.upper():
        raise ChangelogError(f"Refusing unsafe XML document for {context}")
    try:
        return ET.fromstring(xml_text)
    except ET.ParseError as error:
        raise ChangelogError(f"Malformed XML in {context}: {error}") from error


def extract_csproj_property(xml_text: str, property_name: str) -> str:
    """Extract one element with exact tag localname `property_name`, ignoring XML comments.

    Returns joined stripped text of matching elements (no matching tag -> '').
    Never confuses `Version` with `PackageVersion` or `VersionPrefix`.
    """
    root = _parse_xml_safe(xml_text)
    chunks: list[str] = []
    for element in root.iter():
        tag = element.tag
        if not isinstance(tag, str) or tag.rsplit("}", 1)[-1] != property_name:
            continue
        pieces = []
        if element.text:
            pieces.append(element.text)
        for child in list(element):
            if isinstance(child.tag, str):
                pieces.extend(child.itertext())
            if child.tail:
                pieces.append(child.tail)
        text = " ".join("".join(pieces).split())
        if text:
            chunks.append(text)
    return " ".join(chunks)


def set_csproj_version_text(xml_text: str, new_version: str) -> str:
    """Replace only non-comment `<Version>` inner value, or insert one in a PropertyGroup.

    Never touches `<PackageId>`, `<Description>`, `<PackageVersion>`, `<VersionSuffix>`,
    or version numbers appearing inside prose/documentation strings.
    """
    _parse_xml_safe(xml_text)
    spans = _special_xml_spans(xml_text)
    cleaned_value = new_version.strip()
    escaped_value = html.escape(cleaned_value, quote=False)

    matches = [
        m for m in VERSION_ELEMENT_RE.finditer(xml_text)
        if not _position_in_spans(m.start(), spans)
    ]
    if len(matches) == 1:
        match = matches[0]
        result = xml_text[:match.start(2)] + escaped_value + xml_text[match.end(2):]
        _assert_version_written(result, cleaned_value)
        return result
    if len(matches) > 1:
        raise ChangelogError(
            f"Expected exactly one non-comment <Version> element in csproj, found {len(matches)}."
        )

    pg_open = None
    for m in re.finditer(r"<PropertyGroup\b[^>]*>", xml_text):
        if not _position_in_spans(m.start(), spans):
            if m.group(0).endswith("/>"):
                indent = "  "
                tag_name = "PropertyGroup"
                open_clean = m.group(0)[:-2].rstrip() + ">"
                block = f"{open_clean}\n{indent}  <Version>{escaped_value}</Version>\n{indent}</{tag_name}>"
                result = xml_text[:m.start()] + block + xml_text[m.end():]
                _assert_version_written(result, cleaned_value)
                return result
            pg_open = m
            break

    if pg_open is not None:
        root_close = xml_text.find("</Project>", pg_open.end())
        if root_close == -1:
            root_close = len(xml_text)
        close_pos = xml_text.rfind("</PropertyGroup>", pg_open.end(), root_close)
        if close_pos == -1:
            raise ChangelogError("Unclosed <PropertyGroup> in csproj.")
        line_start = xml_text.rfind("\n", 0, close_pos) + 1
        indent_text = xml_text[line_start:close_pos]
        indent = indent_text if indent_text.strip() == "" else "    "
        insertion = f"{indent}<Version>{escaped_value}</Version>\n{indent}"
        result = xml_text[:line_start] + insertion + xml_text[line_start:]
    else:
        project_open = re.search(r"<Project\b[^>]*>", xml_text)
        if project_open is None:
            raise ChangelogError("csproj lacks <Project> root element.")
        insertion = (
            "\n  <PropertyGroup>\n"
            f"    <Version>{escaped_value}</Version>\n"
            "  </PropertyGroup>\n\n"
        )
        result = xml_text[:project_open.end()] + insertion + xml_text[project_open.end():]

    _assert_version_written(result, cleaned_value)
    return result


def _assert_version_written(xml_text: str, expected: str) -> None:
    found = extract_csproj_property(xml_text, "Version")
    if found != expected:
        raise ChangelogError(f"Post-write <Version> verification failed: {found!r} != {expected!r}")


def _repo_git(root: Path, args: list, *, check: bool = True) -> str:
    cmd = ["git", "-C", str(root), "-c", "core.quotepath=false"] + [str(a) for a in args]
    env = dict(os.environ)
    env["GIT_OPTIONAL_LOCKS"] = "0"
    env["GIT_TERMINAL_PROMPT"] = "0"
    proc = subprocess.run(cmd, capture_output=True, env=env, timeout=90, check=False)
    out = proc.stdout.decode("utf-8", errors="replace")
    err = proc.stderr.decode("utf-8", errors="replace")
    if check and proc.returncode != 0:
        raise ChangelogError(
            f"git command failed: git {' '.join(str(a) for a in args[:3])} (exit {proc.returncode}): "
            f"{clip(err or (out if check else ''), 400)}"
        )
    return out


def normalize_rel_path(path_str: str) -> str:
    """Return safe POSIX repository-relative path (or '.' for repository root); rejects traversal."""
    raw = str(path_str).replace("\\", "/").strip("/")
    if raw in ("", "."):
        return "."
    parts = []
    for part in PurePosixPath(raw).parts:
        if part in ("", "."):
            continue
        if part == ".." or ":" in part:
            raise ChangelogError(f"Unsafe repository path: {path_str!r}")
        parts.append(part)
    if not parts:
        return "."
    return PurePosixPath(*parts).as_posix()


def normalize_scope_entries(entries: Iterable[str]) -> list[str]:
    """Normalize project/file directories or exact files while preventing traversal."""
    scoped = []
    for item in entries:
        norm = normalize_rel_path(item).rstrip("/")
        if norm and norm not in scoped:
            scoped.append(norm)
    return sorted(set(scoped))


def path_in_scope(rel_file: str, scope_paths: Iterable[str]) -> bool:
    """Exact path-segment prefix matching (never substring matches like Input vs InputManager)."""
    f = rel_file.replace("\\", "/").strip("/")
    for raw in scope_paths:
        s = normalize_rel_path(raw).rstrip("/")
        if s == "." or f == s or f.startswith(s + "/"):
            return True
    return False


def commit_exists(root: Path, rev: str) -> bool:
    """Strict allowlist rev-arg check so serialized state values can NEVER inject git args/options."""
    text = str(rev or "").strip()
    if not re.fullmatch(r"[0-9a-fA-F]{7,40}(?:\^\d+)?", text):
        return False
    cmd = ["git", "-C", str(root), "cat-file", "-e", text]
    return subprocess.run(cmd, capture_output=True, timeout=30, check=False).returncode == 0


def resolved_commit_hex(root: Path, rev: str) -> str:
    sha = _repo_git(root, ["rev-parse", "--verify", f"{rev}^{{commit}}"]).strip()
    return normalize_hex_commit(sha)


def normalize_hex_commit(sha: str) -> str:
    clean = sha.strip().lower()
    if not re.fullmatch(r"[0-9a-f]{40}", clean):
        raise ChangelogError(f"Expected 40-character commit SHA, got {sha!r}.")
    return clean


def read_file_at_commit(root: Path, commit_hex: str, rel_path: str) -> str | None:
    if not HEX_SHA_RE.fullmatch(commit_hex):
        raise ChangelogError(f"Unsafe revision string for git show: {commit_hex!r}")
    rel = normalize_rel_path(rel_path)
    proc = subprocess.run(
        ["git", "-C", str(root), "-c", "core.quotepath=false", "show", f"{commit_hex}:{rel}"],
        capture_output=True,
        timeout=60,
        check=False,
    )
    if proc.returncode != 0:
        return None
    return proc.stdout.decode("utf-8", errors="replace")


def description_at_commit(root: Path, commit_hex: str, rel_csproj: str) -> str | None:
    xml_text = read_file_at_commit(root, commit_hex, rel_csproj)
    if xml_text is None:
        return None
    return extract_csproj_property(xml_text, "Description")


def diff_description_lines(old_desc: str | None, new_desc: str | None) -> list[str]:
    """Token-level diff on `<Description>` rendered into readable Added/Removed/Updated items."""
    old_clean = " ".join((old_desc or "").split())
    new_clean = " ".join((new_desc or "").split())
    if old_desc is None or old_clean == "" and new_clean == "":
        if new_clean:
            return [f"- Initial package description: {quote_fragment(new_clean, 400)}"]
        return ["- Package description is empty."]
    old_lines = _regroup_description_changes(old_clean, new_clean)
    if not old_lines and old_clean == new_clean:
        return ["- Package description unchanged."]
    return old_lines


def _regroup_description_changes(old_desc: str, new_desc: str) -> list[str]:
    token_re = re.compile(r"\w+|[^\w\s]")
    a_tok = token_re.findall(old_desc)
    b_tok = token_re.findall(new_desc)
    matcher = difflib.SequenceMatcher(a=a_tok, b=b_tok, autojunk=False)
    lines = []
    for tag, i1, i2, j1, j2 in matcher.get_opcodes():
        if tag == "equal":
            continue
        old_piece = " ".join(a_tok[i1:i2])
        new_piece = " ".join(b_tok[j1:j2])
        # Join punctuation cleanly without odd spaces before commas/dots.
        old_str = re.sub(r"\s+([,.;:)\]])", r"\1", old_piece).replace("( ", "(").replace(" [", "[").strip()
        new_str = re.sub(r"\s+([,.;:)\]])", r"\1", new_piece).replace("( ", "(").replace(" [", "[").strip()
        if tag == "insert" and new_str:
            lines.append(f"- **Added** to `<Description>`: {quote_fragment(new_str, 320)}")
        elif tag == "delete" and old_str:
            lines.append(f"- **Removed** from `<Description>`: {quote_fragment(old_str, 320)}")
        elif tag == "replace" and (old_str or new_str):
            lines.append(
                f"- **Changed** in `<Description>`: {quote_fragment(old_str, 300)} -> "
                f"{quote_fragment(new_str, 300)}"
            )
    if not lines and old_desc != new_desc:
        # Fallback if pure whitespace/punctuation rearrangement made tokens equal.
        return [f"- Updated `<Description>` text to: {quote_fragment(new_desc, 360)}"]
    return lines


class RepoSnapshot:
    """Per-run cached git reader for release diffs, scopes, and commits."""

    def __init__(self, root: Path, git_env: dict | None = None):
        self.root = Path(root)
        self.git_env = git_env
        self.added_removed_cache: dict[tuple[str, str, str], list[str] | None] = {}
        self.mechanical_file_cache: dict[tuple[str, str, str], bool] = {}
        self.commit_mechanical_cache: dict[str, bool] = {}

    def git(self, args: list, *, check: bool = True) -> str:
        cmd = ["git", "-C", str(self.root), "-c", "core.quotepath=false"] + [str(a) for a in args]
        env = dict(self.git_env or os.environ)
        env["GIT_OPTIONAL_LOCKS"] = "0"
        env["GIT_TERMINAL_PROMPT"] = "0"
        proc = subprocess.run(cmd, capture_output=True, env=env, timeout=120, check=False)
        out = proc.stdout.decode("utf-8", errors="replace")
        err = proc.stderr.decode("utf-8", errors="replace")
        if check and proc.returncode != 0:
            raise ChangelogError(
                f"git {' '.join(str(a) for a in args[:3])} failed (exit {proc.returncode}): "
                f"{clip(err or out, 400)}"
            )
        return out

    def diff_changed_files(self, base_sha: str, head_sha: str, scope_paths: list[str]) -> list[str]:
        args = ["diff", "--name-only", "-z", "--no-renames", "--diff-filter=ACDMR TUXB".replace(" ", "")]
        if base_sha and head_sha:
            if scope_paths:
                out = self.git(args + [f"{base_sha}..{head_sha}", "--"] + scope_paths)
            else:
                out = self.git(args + [f"{base_sha}..{head_sha}"])
        else:
            return []
        result = []
        for raw in out.split("\x00"):
            name = raw.strip()
            if name and path_in_scope(name, scope_paths):
                result.append(name)
        return sorted(set(result))

    def diff_lines_for_file(self, base_rev: str, head_rev: str, rel_file: str) -> list[str]:
        raw = self.git(
            ["diff", "--no-color", "-U0", "--no-renames", f"{base_rev}..{head_rev}", "--", rel_file],
            check=True,
        )
        lines = []
        for line in raw.split("\n"):
            if line.startswith("+++") or line.startswith("---"):
                continue
            if line.startswith("+") or line.startswith("-"):
                lines.append(line[1:])
        return lines

    def is_mechanical_change(self, base_rev: str, head_rev: str, rel_file: str) -> bool:
        key = (base_rev or "", head_rev or "", rel_file)
        if key in self.mechanical_file_cache:
            return self.mechanical_file_cache[key]
        result = self._compute_mechanical(base_rev, head_rev, rel_file)
        self.mechanical_file_cache[key] = result
        return result

    def _compute_mechanical(self, base_rev: str, head_rev: str, rel_file: str) -> bool:
        clean = rel_file.replace("\\", "/")
        if clean in MECHANICAL_FILE_EXACT or clean.startswith(MECHANICAL_FILE_PREFIXES):
            return True

        old_blob = self._file_bytes_at_revision(base_rev, clean, check=False)
        new_blob = self._file_bytes_at_revision(head_rev, clean, check=False)
        if old_blob is None and new_blob is None:
            return True

        if clean.endswith(".csproj"):
            if old_blob is not None and new_blob is not None and content_differs_only_version(old_blob.decode("utf-8", errors="replace"), new_blob.decode("utf-8", errors="replace")):
                # csproj-only <Version> bumps carry no package name/desc/dependency/authorship changes.
                return True
        if clean.startswith("packaging/") and clean.endswith(".json") and old_blob is not None and new_blob is not None:
            try:
                old_obj = json.loads(old_blob.decode("utf-8"))
                new_obj = json.loads(new_blob.decode("utf-8"))
                if _json_structure_without_versions(old_obj) == _json_structure_without_versions(new_obj):
                    return True
            except Exception:
                pass
        # All non-bookkeeping file modifications, renames, additions, deletions, and mode changes are substantive.
        return False

    def _file_bytes_at_revision(self, revision: str, rel_file: str, check: bool = False) -> bytes | None:
        rev_arg = str(revision or "HEAD")
        rel_clean = normalize_rel_path(rel_file)
        proc = subprocess.run(
            ["git", "-C", str(self.root), "show", f"{rev_arg}:{rel_clean}"],
            capture_output=True, timeout=60, check=False,
        )
        if proc.returncode != 0:
            return None
        return proc.stdout

    def substantive_changed_files(self, base_sha: str, head_sha: str | None, scope_paths: list[str]) -> list[str]:
        changed = self.diff_changed_files(base_sha, head_sha or "", scope_paths)
        outcome = []
        for rel in changed:
            if not self.is_mechanical_change(base_sha, head_sha or base_sha, rel):
                outcome.append(rel)
        return outcome

    def substantive_commits(
        self,
        base_sha: str,
        head_sha: str | None,
        scope_paths: list[str],
        limit: int = 60,
    ) -> tuple[list[tuple[str, str]], int]:
        """Return ((short_sha, subject), omitted_count) of non-bookkeeping commits."""
        if not base_sha or not head_sha:
            return [], 0
        revisions = f"{base_sha}..{head_sha}"
        raw = self.git(
            ["log", "--no-merges", "-z", "-n", "400", "--format=%H%x09%s", revisions, "--"]
            + (list(scope_paths) if scope_paths else [])
        )
        accepted: list[tuple[str, str]] = []
        omitted = 0
        seen = set()
        for record in raw.split("\x00"):
            stripped = record.strip()
            if not stripped:
                continue
            sha, _, subject_raw = stripped.partition("\t")
            sha = sha.strip()
            subject = sanitize_plain(subject_raw)
            if not HEX_SHA_RE.fullmatch(sha) or not subject:
                continue
            if subject.lower().startswith("chore: publish bookkeeping"):
                continue
            self._ensure_commit_mechanical_cache(sha)
            if self.commit_mechanical_cache.get(sha, False):
                continue
            dedupe_key = (sha[:12], subject.lower())
            if dedupe_key in seen:
                continue
            seen.add(dedupe_key)
            if len(accepted) >= limit:
                omitted += 1
                continue
            accepted.append((sha[:12].lower(), subject))
        return accepted, omitted

    def _ensure_commit_mechanical_cache(self, sha: str) -> None:
        if sha in self.commit_mechanical_cache:
            return
        files_raw = self.git(
            ["diff-tree", "--no-commit-id", "--name-only", "-z", "--no-renames", "-r", sha]
        )
        files = [item for item in files_raw.split("\x00") if item.strip()]
        if not files:
            self.commit_mechanical_cache[sha] = True
            return
        all_mech = True
        for item in files:
            clean_item = item.strip()
            if not self.is_mechanical_change(f"{sha}^", sha, clean_item):
                all_mech = False
                break
        self.commit_mechanical_cache[sha] = all_mech

    def diff_working_tree_files(self, scope_paths: list[str]) -> list[str]:
        raw = self.git(["diff", "--name-only", "-z", "--no-renames", "HEAD"], check=False)
        names = [n.strip() for n in raw.split("\x00") if n.strip()]
        return sorted({n for n in names if path_in_scope(n, scope_paths)})


RELEASE_NOTES_MAX_CHARS = 28000
SAFE_VERSION_FILENAME_RE = re.compile(r"^[0-9][0-9A-Za-z.+-]*$")


@dataclass
class PackageChangelog:
    package_id: str
    version: str
    old_version: str
    baseline_sha: str
    head_commit: str
    bump_label: str = "patch"
    reasons: list[str] = field(default_factory=list)
    description_lines: list[str] = field(default_factory=list)
    dependency_changes: list[str] = field(default_factory=list)
    commits: list[tuple[str, str]] = field(default_factory=list)
    omitted_commits: int = 0
    files_touched: list[str] = field(default_factory=list)

    def markdown(self) -> str:
        """Render full package changelog markdown (bounded safely for nuspec `<releaseNotes>`)."""
        lines = [f"## {self.package_id} {self.version}", ""]
        bump_note = f"{self.old_version or 'initial'} -> {self.version}"
        if self.bump_label and self.bump_label != "explicit":
            bump_note += f" (bump: {self.bump_label})"
        lines.append(f"Release: **{bump_note}**")
        base_short = self.baseline_sha[:12] if self.baseline_sha else "unavailable"
        head_short = self.head_commit[:12] if self.head_commit else "working tree"
        lines.append(f"Baseline `{base_short}` -> `{head_short}`")

        if self.reasons:
            lines.append("Why published: " + "; ".join(sanitize_plain(r) for r in self.reasons))

        lines.append("")
        lines.append("### Package description changes")
        lines.append("")
        if self.description_lines:
            lines.extend(self.description_lines)
        else:
            lines.append("- Package description unchanged.")

        if self.dependency_changes:
            lines.append("")
            lines.append("### Dependency updates")
            lines.append("")
            for item in self.dependency_changes:
                lines.append(f"- {_markdown_inline_safe(item)}")

        lines.append("")
        lines.append("### Commits")
        lines.append("")
        if self.commits:
            for short_sha, subject in self.commits:
                lines.append(f"- {quote_fragment(sanitize_plain(subject), 300)} ({short_sha})")
            if self.omitted_commits:
                lines.append(f"- ... and {self.omitted_commits} more commit(s) since baseline.")
        else:
            lines.append("- No additional commit subjects since baseline (see description/dependency sections).")

        if self.files_touched:
            lines.append("")
            lines.append(f"### Files changed ({len(self.files_touched)})")
            lines.append("")
            for rel in self.files_touched[:25]:
                lines.append(f"- {_markdown_inline_code_path(rel)}")
            if len(self.files_touched) > 25:
                lines.append(f"- ... and {len(self.files_touched) - 25} more file(s).")

        text = "\n".join(lines).strip() + "\n"
        return constrain_release_notes(text, RELEASE_NOTES_MAX_CHARS, self.package_id, self.version)


def _markdown_inline_safe(text: str) -> str:
    clean = ANSI_ESCAPE_RE.sub("", str(text or ""))
    return html_escape_text(clean).replace("`", "'")


def _markdown_inline_code_path(path_str: str) -> str:
    return format_code_span(path_str)


def constrain_release_notes(markdown_text: str, max_chars: int, package_id: str, version: str) -> str:
    """Keep release notes well under NuGet metadata size expectations without cutting mid-line."""
    if max_chars <= 0:
        raise ChangelogError("max_chars must be positive")
    cleaned = markdown_text.strip() + "\n"
    if len(cleaned) <= max_chars:
        return cleaned
    footer = f"\n_(Full changelog: packaging/changelogs/{package_id}/{version}.md and repository Changelog.)_\n"
    budget = max(100, max_chars - len(footer))
    candidate = cleaned[:budget]
    boundary = candidate.rfind("\n")
    if boundary > budget // 2:
        candidate = candidate[:boundary]
    return candidate.rstrip() + footer


def compose_package_changelog(
    snapshot: RepoSnapshot,
    *,
    package_id: str,
    old_version: str,
    version: str,
    project_rel: str,
    baseline_sha: str,
    head_sha: str,
    bump_label: str = "patch",
    reasons: list[str] | None = None,
    dependency_changes: list[str] | None = None,
    scope_paths: list[str] | None = None,
) -> PackageChangelog:
    """Collect all changelog inputs from `<Description>` diffs, commits, and file diffs."""
    if scope_paths is not None:
        scope = scope_paths
    else:
        csproj_parent_dir = str(PurePosixPath(normalize_rel_path(project_rel)).parent)
        scope = [csproj_parent_dir]
    old_desc = description_at_commit(Path(snapshot.root), baseline_sha, project_rel) if baseline_sha else None
    current_xml_text = (snapshot.root / normalize_rel_path(project_rel)).read_text(encoding="utf-8")
    new_desc = extract_csproj_property(current_xml_text, "Description")

    files = snapshot.substantive_changed_files(baseline_sha, head_sha, scope) if baseline_sha else []
    commits, omitted = snapshot.substantive_commits(baseline_sha, head_sha, scope) if baseline_sha else ([], 0)

    return PackageChangelog(
        package_id=package_id,
        version=version,
        old_version=old_version or "",
        baseline_sha=baseline_sha or "",
        head_commit=head_sha or "",
        bump_label=bump_label,
        reasons=list(reasons or []),
        description_lines=diff_description_lines(old_desc, new_desc),
        dependency_changes=[_markdown_inline_safe(d) for d in (dependency_changes or [])],
        commits=commits,
        omitted_commits=omitted,
        files_touched=files,
    )


def safe_version_filename(version: str) -> str:
    candidate = version.strip()
    if not SAFE_VERSION_FILENAME_RE.fullmatch(candidate) or ".." in candidate or "/" in candidate or "\\" in candidate:
        raise ChangelogError(f"Version is unsafe for a changelog filename: {version!r}")
    return candidate


def write_release_changelogs(
    repo_root: Path,
    entries: list[PackageChangelog],
    *,
    persist_archive: bool = False,
    audit_subdir: str = "run",
) -> list[Path]:
    """Write selected changelogs to ignored artifacts and (when publishing) tracked changelogs/.

    Returns list of archive or artifact markdown paths written.
    """
    written: list[Path] = []
    repo_root = Path(repo_root)
    artifacts_root = repo_root / "artifacts" / "changelogs"
    run_dir = artifacts_root / safe_run_dir_name(audit_subdir)
    for entry in entries:
        vfile = safe_version_filename(entry.version)
        content = entry.markdown()
        artifact_file = run_dir / f"{entry.package_id}.{vfile}.md"
        artifact_file.parent.mkdir(parents=True, exist_ok=True)
        artifact_file.write_text(content, encoding="utf-8")
        written.append(artifact_file)

    if persist_archive:
        archive_root = repo_root / "packaging" / "changelogs"
        for entry in entries:
            target = archive_root / validate_id_for_archive(entry.package_id) / f"{safe_version_filename(entry.version)}.md"
            target.parent.mkdir(parents=True, exist_ok=True)
            # Full un-truncated markdown is written to the repo archive too — markdown() already caps at 28K
            # per entry which is ample for full readable logs; regenerate the master index from disk.
            target.write_text(entry.markdown(), encoding="utf-8")
            written.append(target)
        aggregate = regenerate_aggregate_changelog(repo_root, archive_root)
        written.append(aggregate)
    else:
        # For dry runs build an ephemeral run-only CHANGELOG summary in artifacts (never touches tracked files).
        summary_path = run_dir / "CHANGELOG.md"
        summary_parts = [
            "# Release Changelogs (planned / dry-run)\n\n",
            "These changelogs would be embedded in each package's NuSpec `<releaseNotes>` and archived in `packaging/changelogs/`.\n",
        ]
        for entry in entries:
            summary_parts.append("\n---\n\n" + entry.markdown())
        summary_path.parent.mkdir(parents=True, exist_ok=True)
        summary_path.write_text("".join(summary_parts), encoding="utf-8")
        written.append(summary_path)
        run_parent_summary = artifacts_root / "CHANGELOG.md"
        run_parent_summary.parent.mkdir(parents=True, exist_ok=True)
        run_parent_summary.write_text("".join(summary_parts), encoding="utf-8")
    return written


def validate_id_for_archive(package_id: str) -> str:
    from pathlib import PurePath
    clean = package_id.strip()
    if not clean or "/" in clean or "\\" in clean or ".." in clean:
        raise ChangelogError(f"Invalid package ID for changelog path: {package_id!r}")
    if PurePath(clean).name != clean:
        raise ChangelogError(f"Invalid package directory name: {package_id!r}")
    return clean


def safe_run_dir_name(name: str) -> str:
    clean = re.sub(r"[^A-Za-z0-9._-]+", "-", str(name)).strip("-") or "run"
    return clean[:80]


def regenerate_aggregate_changelog(repo_root: Path, archive_root: Path | None = None) -> Path:
    """Build packaging/changelogs/CHANGELOG.md deterministically from archived `.md` files."""
    arch = Path(archive_root) if archive_root is not None else Path(repo_root) / "packaging" / "changelogs"
    arch.mkdir(parents=True, exist_ok=True)
    aggregate_path = arch / "CHANGELOG.md"

    package_dirs = sorted(
        (d for d in arch.iterdir() if d.is_dir() and not d.name.startswith(".")),
        key=lambda d: d.name.lower(),
    )
    chunks = [
        "# Package Changelogs\n\n",
        "This file is generated from the per-package release changelog archive in `packaging/changelogs/`.\n",
        "Each published NuGet package also embeds its changelog inside its NuSpec `<releaseNotes>` field.\n",
    ]
    total_versions = 0
    for pkg_dir in package_dirs:
        versions = [(file.stem, file) for file in pkg_dir.glob("*.md")]
        versions.sort(key=lambda item: (pkg_ver_key(item[0])[:-1], item[0]), reverse=True)
        if not versions:
            continue
        chunks.append(f"\n## {pkg_dir.name}\n")
        latest_version, latest_file = versions[0]
        try:
            latest_body = latest_file.read_text(encoding="utf-8").strip()
        except OSError as error:
            raise ChangelogError(f"Cannot read archived changelog {latest_file}: {error}") from error
        demoted = _demote_headings(latest_body, levels=1)
        chunks.append("\nLatest release:\n\n" + demoted + "\n")
        if len(versions) > 1:
            chunks.append("\nEarlier archived versions:\n\n")
            for vstr, vf in versions[1:]:
                rel_href = f"{pkg_dir.name}/{vf.name}"
                chunks.append(f"- [{vstr}]({rel_href})\n")
        total_versions += len(versions)
    aggregate_path.write_text("".join(chunks).rstrip() + "\n", encoding="utf-8")
    if total_versions == 0:
        clean_empty = (
            "# Package Changelogs\n\nNo packages published into the changelog archive yet.\n"
        )
        aggregate_path.write_text(clean_empty, encoding="utf-8")
    return aggregate_path


def pkg_ver_key(version_text: str) -> tuple:
    from release_semver import semver_sort_key
    return semver_sort_key(version_text)


def _demote_headings(markdown_text: str, levels: int = 1) -> str:
    """Shift markdown heading levels cleanly so embedded blocks keep valid hierarchy."""
    shifted_lines = []
    for ln in markdown_text.split("\n"):
        m = re.match(r"^(#{1,6})\s+(.*)$", ln)
        if m and len(m.group(1)) + levels <= 6:
            shifted_lines.append("#" * (len(m.group(1)) + levels) + " " + m.group(2))
        else:
            shifted_lines.append(ln)
    return "\n".join(shifted_lines)


def content_differs_only_version(old_xml: str, new_xml: str) -> bool:
    """Return True iff old and new .csproj XML differ ONLY in `<Version>` inner text.

    Compares canonical XML of trees with all `<Version>` element children text
    replaced by a fixed sentinel (comments ignored, attribute order normalized).
    Never replaced by regex because `.csproj` text prose can mention `<Version>`.
    """
    try:
        if "<!DOCTYPE" in old_xml.upper() or "<!DOCTYPE" in new_xml.upper():
            return False
        def _blank(root):
            for elem in root.iter():
                tag = elem.tag
                if isinstance(tag, str) and tag.rsplit("}", 1)[-1] == "Version":
                    elem.text = "__RELEASE_VERSION_SENTINEL__"
            return root
        r1 = _blank(ET.fromstring(old_xml))
        r2 = _blank(ET.fromstring(new_xml))
        c1 = ET.canonicalize(xml_data=ET.tostring(r1, encoding="unicode"))
        c2 = ET.canonicalize(xml_data=ET.tostring(r2, encoding="unicode"))
        # Ignore whitespace-only text differences introduced by indentation changes on the version element.
        c1_norm = "".join(c1.split())
        c2_norm = "".join(c2.split())
        return c1_norm == c2_norm
    except Exception:
        return None if old_xml == new_xml else False


def _json_structure_without_versions(obj):
    if isinstance(obj, dict):
        return {k: _json_structure_without_versions(v) for k, v in obj.items() if str(k).lower() != "version"}
    if isinstance(obj, list):
        return [_json_structure_without_versions(item) for item in obj]
    return obj
