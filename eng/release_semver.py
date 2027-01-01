#!/usr/bin/env python3
"""Canonical SemVer bumping, suffix handling, and authenticated feed/git helpers.

Policy:
- Version cores are Major.Minor.Patch. Default bumps increment Patch; `--minor`
  increments Minor and resets Patch to 0; `--major` increments Major and resets
  Minor and Patch to 0.
- Suffixes (`alpha`, `beta`, `rc1`) come exclusively from `--suffix LABEL`. Dots
  and `+` build metadata inside `--suffix` are rejected so labels never grow
  `.1.1.1` chains. When omitted, versions have NO pre-release tag (clean core).
- Feed versions are ranked by SemVer precedence, never position from the API.
- Feed/network/auth failures fail closed (401/403/429/5xx never mean "not found").
- No secret ever lands on `argv`, git remote URLs/config, global git/`~/.nuget`
  config, or logs. Transient credentials use 0700 directories, 0600 files, and
  environment-fed git credential helpers, removed on clean exit/trap.
"""
from __future__ import annotations

from contextlib import contextmanager
from dataclasses import dataclass
import json
import os
from pathlib import Path
import re
import shlex
import shutil
import subprocess
import tempfile
import time
import urllib.error
import urllib.parse
import urllib.request
import xml.etree.ElementTree as ET

SEMVER_STRICT_RE = re.compile(
    r"^(0|[1-9]\d*)\.(0|[1-9]\d*)\.(0|[1-9]\d*)"
    r"(?:-(?:0|[1-9]\d*|\d*[A-Za-z-][0-9A-Za-z-]*)"
    r"(?:\.(?:0|[1-9]\d*|\d*[A-Za-z-][0-9A-Za-z-]*))*)?"
    r"(?:\+[0-9A-Za-z-]+(?:\.[0-9A-Za-z-]+)*)?$"
)
_CORE_PREFIX_RE = re.compile(r"^(0|[1-9]\d*)\.(0|[1-9]\d*)\.(0|[1-9]\d*)")
SUFFIX_LABEL_RE = re.compile(r"^[A-Za-z][A-Za-z0-9-]{0,31}$")
PACKAGE_ID_RE = re.compile(r"^[A-Za-z0-9][A-Za-z0-9._-]{0,127}$")
BUMP_LEVELS = ("patch", "minor", "major")
DEFAULT_OWNER = "Heretical-Solutions"
DEFAULT_GITHUB_API = "https://api.github.com"
DEFAULT_NUGET_FEED = "https://nuget.pkg.github.com/Heretical-Solutions/index.json"
DEFAULT_NUGET_ORG = "https://api.nuget.org/v3/index.json"
FAIL_CODE = 2


class ReleaseError(RuntimeError):
    """Base error for release tooling."""


class SemVerError(ReleaseError, ValueError):
    """Raised on invalid version or suffix or conflicting CLI arguments."""


class FeedError(ReleaseError):
    """HTTP/feed exception (never interpreted as an absent package)."""


class FeedAuthError(FeedError):
    """HTTP 401/403 from GitHub API or Packages feeds."""


class FeedUnavailableError(FeedError):
    """Unexpected shape or non-JSON body from GitHub feeds."""


class GitCommandError(ReleaseError):
    """Git invocation failed (stderr/stdout stripped of any secret material)."""


def fail(message: str, code: int = FAIL_CODE) -> None:
    raise SystemExit(code)


def validate_package_id(package_id: str) -> str:
    if not isinstance(package_id, str) or not PACKAGE_ID_RE.fullmatch(package_id):
        raise SemVerError(f"Invalid package ID: {package_id!r}")
    return package_id


def validate_bump_level(level: str) -> str:
    if level not in BUMP_LEVELS:
        raise SemVerError(f"Invalid bump level {level!r}; expected {BUMP_LEVELS}.")
    return level


def parse_semver_core(version: str) -> tuple[int, int, int]:
    """Extract Major.Minor.Patch integers (also accepts legacy `0.1.0-alpha.1.1` strings)."""
    if not isinstance(version, str):
        raise SemVerError(f"Version must be a string, got {type(version).__name__}: {version!r}")
    text = version.strip()
    if not text or any(ch.isspace() for ch in text):
        raise SemVerError(f"Version is empty or contains whitespace: {version!r}")
    match = _CORE_PREFIX_RE.match(text)
    if not match:
        raise SemVerError(
            f"Malformed SemVer core in {version!r}: expected Major.Minor.Patch such as 0.1.0 "
            "(no leading zeros)."
        )
    tail = text[match.end():]
    if tail and tail[0] not in "-.+":
        raise SemVerError(f"Malformed version tail in {version!r}.")
    return int(match.group(1)), int(match.group(2)), int(match.group(3))


def parse_core_string(version: str) -> str:
    m, n, p = parse_semver_core(version)
    return f"{m}.{n}.{p}"


def version_has_suffix(version: str) -> bool:
    text = version.strip().partition("+")[0]
    match = _CORE_PREFIX_RE.match(text)
    if not match:
        raise SemVerError(f"Malformed version in {version!r}")
    tail = text[match.end():]
    return tail.startswith("-") and len(tail) > 1


def normalize_suffix(suffix: str | None) -> str:
    """Normalize `--suffix` input ('alpha', '-alpha' -> 'alpha'; '' or None -> '')."""
    if suffix is None:
        return ""
    text = str(suffix).strip()
    if not text:
        return ""
    if "+" in text:
        raise SemVerError(
            f"Invalid --suffix {suffix!r}: '+' build metadata is not a pre-release suffix."
        )
    if text.startswith("-"):
        stripped_dashes = text.lstrip("-")
        if not stripped_dashes:
            raise SemVerError(
                f"Invalid --suffix {suffix!r}: hyphens alone are not a tag. Omit --suffix or pass '--suffix ""' for a release tag."
            )
        text = stripped_dashes
    if "." in text:
        raise SemVerError(
            f"Invalid --suffix {suffix!r}: dots like 'alpha.1' are not allowed because Major.Minor.Patch "
            "increments on each release. Pass a single label like 'alpha', 'beta', or 'rc1'."
        )
    if not SUFFIX_LABEL_RE.fullmatch(text):
        raise SemVerError(
            f"Invalid --suffix {suffix!r}: expected 1-32 letters/digits/'-' starting with a letter "
            "(for example 'alpha', 'beta', 'rc1')."
        )
    return text


def format_semver(major: int, minor: int, patch: int, suffix: str | None = "") -> str:
    for part in (major, minor, patch):
        if not isinstance(part, int) or isinstance(part, bool) or part < 0:
            raise SemVerError(f"Version parts must be non-negative integers, got {(major, minor, patch)}.")
    label = normalize_suffix(suffix)
    base = f"{major}.{minor}.{patch}"
    return f"{base}-{label}" if label else base


def bump_semver(version: str, level: str = "patch", suffix: str | None = None) -> str:
    """Bump Major.Minor.Patch by level ('patch' default), setting explicit suffix."""
    level = "patch" if level is None else level
    validate_bump_level(level)
    major, minor, patch = parse_semver_core(version)
    if level == "major":
        major, minor, patch = major + 1, 0, 0
    elif level == "minor":
        major, minor, patch = major, minor + 1, 0
    else:
        patch += 1
    return format_semver(major, minor, patch, normalize_suffix(suffix))


def semver_sort_key(version: str) -> tuple:
    """SemVer 2.0 precedence binary-comparison key (plus total-order tie-break)."""
    text = str(version).strip().partition("+")[0]
    head, dash, prerelease = text.partition("-")
    dot_parts = head.split(".")
    nums = []
    for segment in dot_parts[:3]:
        m = re.match(r"\d+", segment)
        nums.append(int(m.group(0)) if m else 0)
    while len(nums) < 3:
        nums.append(0)

    extras = dot_parts[3:]
    if extras:
        pre_parts = extras + ([prerelease] if dash and prerelease else [])
        pre_text = ".".join(p for p in pre_parts if p != "")
    else:
        pre_text = prerelease if dash and prerelease else ""

    is_release = 1 if not pre_text else 0
    tokens = []
    for seg in pre_text.split(".") if pre_text else []:
        if seg.isdigit():
            tokens.append((0, int(seg), ""))
        else:
            tokens.append((1, 0, seg))
    return (nums[0], nums[1], nums[2]), is_release, tuple(tokens)


def precedence_sorted_descending(versions) -> list[str]:
    """Deduplicate case-insensitively and return semver-descending list of strings."""
    by_ci: dict[str, str] = {}
    for item in versions or ():
        if isinstance(item, str) and item.strip():
            by_ci.setdefault(item.casefold(), item)
    return sorted(
        by_ci.values(),
        key=lambda s: (semver_sort_key(s), s),
        reverse=True,
    )


def latest_feed_version(versions, default: str | None = None) -> str | None:
    sorted_items = precedence_sorted_descending(versions)
    return sorted_items[0] if sorted_items else default


def compute_next_version(
    current_version: str,
    level: str = "patch",
    suffix: str | None = None,
    published_versions=(),
    *,
    max_collision_steps: int = 10000,
) -> str:
    """Compute clean SemVer not in published_versions (immutable feed never overwritten)."""
    level = "patch" if level is None else level
    label = normalize_suffix(suffix)
    taken = {v.casefold() for v in published_versions if isinstance(v, str)}
    candidate = bump_semver(current_version, level=validate_bump_level(level), suffix=label)
    for _ in range(max_collision_steps):
        if candidate.casefold() not in taken:
            return candidate
        # Collision advances only the Major.Minor.Patch core, keeping suffix exact.
        candidate = bump_semver(candidate, "patch", label)
    raise SemVerError(
        f"Could not find free package version from {current_version!r} (level={level}, suffix={label}) "
        f"within {max_collision_steps} attempts."
    )


def clean_summary_version(versions) -> str:
    """Clean human-readable Major.Minor.Patch[-label] summary for mixed train manifests.

    Takes the highest-SemVer-precedence entry and strips legacy `.1` suffix dot
    tails to a single label (e.g. `0.1.0-alpha.1.1.1...` -> `0.1.0-alpha`), or plain
    Major.Minor.Patch. Falls back to normalized cores without throwing on legacy strings.
    """
    items = [v for v in (versions or ()) if isinstance(v, str) and v.strip()]
    if not items:
        return "0.1.0"
    winner = latest_feed_version(items) or "0.1.0"
    normalized_label = ""
    if version_has_suffix(winner):
        raw_tail = winner.split("-", 1)[1].partition("+")[0]
        head_label = raw_tail.split(".", 1)[0]
        try:
            normalized_label = normalize_suffix(head_label)
        except SemVerError:
            normalized_label = ""
    m, n, p = parse_semver_core(winner)
    return format_semver(m, n, p, normalized_label)


@dataclass(frozen=True)
class ResolvedVersionPolicy:
    level: str
    suffix: str
    explicit_version: str | None = None


def add_semver_policy_arguments(parser, *, packages_flag: bool = False) -> None:
    """Register `--patch/--minor/--major`, `--suffix`, `--version` (and packages) on a parser.

    Bump flags share one mutually exclusive argparse group so `--major --minor`
    is rejected immediately with exit code 2.
    """
    bump_group = parser.add_mutually_exclusive_group()
    bump_group.add_argument(
        "--patch", dest="bump", action="store_const", const="patch", default=None,
        help="Bump Patch (+1). Default level when no bump flag is supplied.",
    )
    bump_group.add_argument(
        "--minor", dest="bump", action="store_const", const="minor", default=None,
        help="Bump Minor (+1) and reset Patch to 0.",
    )
    bump_group.add_argument(
        "--major", dest="bump", action="store_const", const="major", default=None,
        help="Bump Major (+1) and reset Minor and Patch to 0.",
    )
    parser.add_argument(
        "--suffix", "--prerelease", dest="suffix", action="store", default=None,
        metavar="LABEL",
        help="Pre-release suffix label (e.g. --suffix alpha). Omit or pass '' for plain "
             "Major.Minor.Patch. Env fallback: PUBLISH_SUFFIX.",
    )
    parser.add_argument(
        "--version", dest="version_override", action="store", default=None,
        metavar="VERSION",
        help="Explicit SemVer version instead of bumping. Cannot combine with bump flags "
             "or PUBLISH_BUMP; with --suffix, --version must be a bare X.Y.Z core.",
    )
    if packages_flag:
        parser.add_argument(
            "--package", "--packages", dest="packages", action="append", default=None,
            metavar="IDS",
            help="Select specific package IDs (comma-separated or repeated flag). "
                 "Env fallback (comma-separated): PUBLISH_PACKAGES.",
        )


def resolve_version_policy(args, environ: dict | None = None) -> ResolvedVersionPolicy:
    """Resolve validated bump level, suffix, and explicit version with clear conflict errors."""
    env = os.environ if environ is None else environ
    cli_bump = getattr(args, "bump", None)
    raw_suffix = getattr(args, "suffix", None)
    override = getattr(args, "version_override", None)
    env_bump_raw = (env.get("PUBLISH_BUMP") or "").strip()
    env_bump = env_bump_raw.lower()

    if env_bump and env_bump not in BUMP_LEVELS:
        raise SemVerError(f"PUBLISH_BUMP={env_bump_raw!r} is invalid; expected patch, minor, or major.")

    if override is not None:
        if cli_bump is not None:
            raise SemVerError(
                f"Conflicting arguments: --version {override!r} with --{cli_bump}. "
                "Pass either --version OR bump flags, never both."
            )
        if env_bump:
            raise SemVerError(
                f"Conflicting arguments: --version {override!r} with PUBLISH_BUMP={env_bump}. "
                "Unset PUBLISH_BUMP when supplying an explicit --version."
            )
        candidate = override.strip()
        label = normalize_suffix(raw_suffix) if raw_suffix is not None else ""
        if label:
            if version_has_suffix(candidate):
                raise SemVerError(
                    f"Conflicting arguments: --version {override!r} already has a pre-release suffix and "
                    f"--suffix '{raw_suffix}' was given. Either pass `--version {candidate}` alone, or pass "
                    f"`--version {parse_core_string(candidate)} --suffix {label}`."
                )
            if "+" in candidate:
                raise SemVerError(
                    f"Conflicting arguments: cannot combine --suffix with build metadata version {candidate!r}."
                )
            candidate = f"{candidate}-{label}"
        if "+" in candidate:
            raise SemVerError(
                f"--version {candidate!r} must not include '+' build metadata (use Major.Minor.Patch[-suffix] only)."
            )
        if not SEMVER_STRICT_RE.fullmatch(candidate):
            raise SemVerError(f"--version {candidate!r} is not strict SemVer 2.0.")
        return ResolvedVersionPolicy(
            level="patch", suffix=normalize_suffix(raw_suffix), explicit_version=candidate
        )

    if cli_bump is not None:
        level = validate_bump_level(cli_bump)
        if env_bump and env_bump != level:
            print(f"[semver] Note: CLI --{level} overrides PUBLISH_BUMP={env_bump}.", flush=True)
    elif env_bump:
        level = validate_bump_level(env_bump)
    else:
        level = "patch"

    suffix_input = raw_suffix if raw_suffix is not None else env.get("PUBLISH_SUFFIX", "")
    return ResolvedVersionPolicy(level=level, suffix=normalize_suffix(suffix_input), explicit_version=None)


def redact(text, secrets) -> str:
    out = "" if text is None else str(text)
    for secret in secrets or ():
        if isinstance(secret, str) and secret:
            out = out.replace(secret, "[REDACTED]")
    return out


def atomic_write_text(path: Path, text: str) -> None:
    path = Path(path)
    path.parent.mkdir(parents=True, exist_ok=True)
    fd, tmp_name = tempfile.mkstemp(prefix=f".{path.name}.", dir=str(path.parent))
    try:
        with os.fdopen(fd, "w", encoding="utf-8", newline="\n") as handle:
            handle.write(text)
        os.replace(tmp_name, path)
    except Exception:
        try:
            os.unlink(tmp_name)
        except OSError:
            pass
        raise


def load_token(*, required: bool = False, environ: dict | None = None) -> str | None:
    """Resolve a token from GITHUB_TOKEN / GH_PACKAGES_PAT / GH_TOKEN or `*_FILE` path."""
    env = os.environ if environ is None else environ
    token = None
    for key in ("GITHUB_TOKEN", "GH_PACKAGES_PAT", "GH_TOKEN"):
        value = env.get(key)
        if isinstance(value, str) and value:
            token = value
            break
    if token is None:
        file_path = env.get("GITHUB_TOKEN_FILE") or env.get("HERETICAL_GITHUB_TOKEN_FILE")
        if file_path and Path(file_path).is_file():
            token = Path(file_path).read_text(encoding="utf-8")
    if not token:
        if required:
            raise FeedAuthError(
                "GitHub Packages token missing. Set GITHUB_TOKEN (read:packages + write:packages "
                "to publish) or point GITHUB_TOKEN_FILE at a token file outside Git."
            )
        return None
    token = token.strip("\r\n")
    if any(ch.isspace() for ch in token):
        raise FeedAuthError("Token contains whitespace or multiple lines; pass exactly one token.")
    return token


class GitHubPackagesFeed:
    """GitHub Packages NuGet REST client with pagination, SemVer ranking, fail-closed HTTP."""

    def __init__(
        self,
        owner: str = DEFAULT_OWNER,
        token: str | None = None,
        api_base: str = DEFAULT_GITHUB_API,
        *,
        timeout: float = 30.0,
        max_retries: int = 3,
    ):
        self.owner = owner
        self._token = token if isinstance(token, str) and token else None
        if self._token:
            self._token = self._token.strip("\r\n")
        env_api_base = (os.environ.get("PUBLISH_GITHUB_API_BASE") or "").strip()
        self.api_base = (env_api_base or api_base).rstrip("/")
        self.timeout = timeout
        self.max_retries = max(1, int(max_retries))
        self.max_pages = 200
        self._cache: dict[str, list[str]] = {}

    def _get_json(self, url: str):
        """Return parsed JSON object; None on HTTP 404; raise on all other HTTP/auth/parse errors."""
        headers = {
            "Accept": "application/vnd.github+json",
            "User-Agent": "heretical-release-semver/1.0",
        }
        if self._token:
            headers["Authorization"] = f"Bearer {self._token}"
        clean_url = url.split("?", 1)[0]
        secrets = [self._token] if self._token else []
        last_issue = None

        for attempt in range(1, self.max_retries + 1):
            request = urllib.request.Request(url, headers=headers, method="GET")
            try:
                with urllib.request.urlopen(request, timeout=self.timeout) as response:
                    status = int(getattr(response, "status", 200))
                    body = response.read()
                    if status == 404:
                        return None
                    try:
                        return json.loads(body.decode("utf-8"))
                    except Exception:
                        raise FeedUnavailableError(
                            f"Expected JSON from {clean_url} (got HTTP {status}, non-JSON body)"
                        ) from None
            except urllib.error.HTTPError as error:
                preview = ""
                try:
                    preview = error.read(1024).decode("utf-8", errors="replace")
                except Exception:
                    preview = ""
                preview = redact(preview, secrets).replace("\n", " ").strip()[:240]
                if error.code == 404:
                    return None
                if error.code in (401, 403):
                    raise FeedAuthError(
                        f"GitHub Packages HTTP {error.code} on {clean_url}: token rejected, missing "
                        f"read:packages scope, or permission denied ({preview}). Failing closed instead "
                        "of treating this package as unpublished."
                    ) from None
                if error.code == 429 or error.code >= 500:
                    last_issue = FeedError(
                        f"Transient HTTP {error.code} on GitHub Packages {clean_url}: {preview}"
                    )
                    if attempt < self.max_retries:
                        time.sleep(min(10.0, float(2 ** (attempt - 1))))
                        continue
                    raise last_issue from None
                raise FeedError(f"GitHub Packages HTTP {error.code} on {clean_url}: {preview}") from None
            except urllib.error.URLError as error:
                reason = redact(getattr(error, "reason", error), secrets)
                last_issue = FeedError(f"Network failure contacting {clean_url}: {reason}")
                if attempt < self.max_retries:
                    time.sleep(min(10.0, float(2 ** (attempt - 1))))
                    continue
                raise last_issue from None
        raise last_issue or FeedError(f"GitHub Packages request failed: {clean_url}")

    def versions_for(self, package_id: str, *, refresh: bool = False) -> list[str]:
        """All published versions sorted highest-SemVer first."""
        package_id = validate_package_id(package_id)
        cache_key = package_id.casefold()
        if not refresh and cache_key in self._cache:
            return list(self._cache[cache_key])

        owner_q = urllib.parse.quote(self.owner, safe="")
        package_q = urllib.parse.quote(package_id, safe="")
        collected: list[str] = []
        finished = False
        for page in range(1, self.max_pages + 1):
            url = (
                f"{self.api_base}/orgs/{owner_q}/packages/nuget/"
                f"{package_q}/versions?per_page=100&page={page}"
            )
            data = self._get_json(url)
            if data is None:
                finished = True
                break
            if not isinstance(data, list):
                raise FeedUnavailableError(f"Expected a JSON array of versions for {package_id}.")
            for entry in data:
                if isinstance(entry, dict) and isinstance(entry.get("name"), str) and entry["name"].strip():
                    collected.append(entry["name"])
            if len(data) < 100:
                finished = True
                break
        if not finished:
            raise FeedUnavailableError(
                f"Package {package_id} exceeded {self.max_pages} version pages; refusing partial list."
            )
        versions = precedence_sorted_descending(collected)
        self._cache[cache_key] = versions
        return list(versions)

    def latest_version(self, package_id: str) -> str | None:
        versions = self.versions_for(package_id)
        return versions[0] if versions else None

    def is_version_published(self, package_id: str, version: str) -> bool:
        wanted = version.casefold()
        return any(item.casefold() == wanted for item in self.versions_for(package_id))

    def list_package_ids(self, package_type: str = "nuget") -> list[str]:
        """All owned package names of the given type, fully paginated with fail-closed auth."""
        owner_q = urllib.parse.quote(self.owner, safe="")
        type_q = urllib.parse.quote(package_type, safe="")
        collected: list[str] = []
        finished = False
        for page in range(1, self.max_pages + 1):
            url = f"{self.api_base}/orgs/{owner_q}/packages?package_type={type_q}&per_page=100&page={page}"
            data = self._get_json(url)
            if data is None:
                finished = True
                break
            if not isinstance(data, list):
                raise FeedUnavailableError("Expected a JSON array from the organization packages endpoint.")
            for entry in data:
                if isinstance(entry, dict) and isinstance(entry.get("name"), str) and entry["name"].strip():
                    collected.append(entry["name"])
            if len(data) < 100:
                finished = True
                break
        if not finished:
            raise FeedUnavailableError(f"Package listing exceeded {self.max_pages} pages.")
        return sorted(set(collected), key=str.lower)

    def __enter__(self):
        return self

    def __exit__(self, exc_type, exc, tb):
        self._cache.clear()
        return False


def _attr_value(elem: ET.Element, key_name: str) -> str | None:
    for key, value in elem.attrib.items():
        if key.lower() == key_name.lower():
            return value
    return None


def _compose_nuget_config(
    repo_config_xml: str | None,
    source_url: str,
    token: str,
    username: str,
) -> bytes:
    """Render NuGet.Config XML bytes with credentials via ElementTree (escaped).

    Preserves packageSources and packageSourceMapping from repo NuGet.config and
    replaces credentials only for matched GitHub Packages source keys so auth
    works for both dotnet restore / dotnet pack (via RestoreConfigFile) and
    dotnet nuget push (via --configfile).
    """
    if repo_config_xml and "<!DOCTYPE" in repo_config_xml.upper():
        raise ReleaseError("Refusing NuGet.config containing a DOCTYPE definition.")
    safe_username = username if username and not any(ord(c) < 32 for c in username) else "heretical"
    safe_token = token or ""
    if any(ord(c) < 32 for c in safe_token):
        raise FeedAuthError("Token contains forbidden control characters.")

    if repo_config_xml:
        root = ET.fromstring(repo_config_xml)
    else:
        root = ET.Element("configuration")
        sources_parent = ET.SubElement(root, "packageSources")
        ET.SubElement(sources_parent, "clear")
        ET.SubElement(sources_parent, "add", key="nuget.org", value=DEFAULT_NUGET_ORG)
        ET.SubElement(sources_parent, "add", key="heretical-packages", value=source_url)

    sources_elem = None
    for child in list(root):
        if isinstance(child.tag, str) and child.tag == "packageSources":
            sources_elem = child
            break
    if sources_elem is None:
        sources_elem = ET.SubElement(root, "packageSources")

    matched_keys: list[str] = []
    for elem in list(sources_elem):
        if not isinstance(elem.tag, str) or elem.tag.lower() != "add":
            continue
        key_attr = _attr_value(elem, "key")
        value_attr = _attr_value(elem, "value") or ""
        if key_attr and (
            value_attr.rstrip("/") == source_url.rstrip("/")
            or "nuget.pkg.github.com" in value_attr
        ):
            if key_attr not in matched_keys:
                matched_keys.append(key_attr)

    if not matched_keys:
        existing = set()
        for elem in list(sources_elem):
            k = _attr_value(elem, "key")
            if k:
                existing.add(k.lower())
        base_key = "heretical-packages"
        key = base_key
        index = 1
        while key.lower() in existing or not re.fullmatch(r"[A-Za-z_][A-Za-z0-9_.-]*", key):
            index += 1
            key = f"{base_key}{index}"
        clean_url = source_url.rstrip("/")
        if not clean_url.endswith("index.json"):
            clean_url += "/index.json"
        ET.SubElement(sources_elem, "add", key=key, value=clean_url)
        matched_keys.append(key)

    matched_lower = {k.lower() for k in matched_keys}
    invalid_names = [k for k in matched_keys if not re.fullmatch(r"[A-Za-z_][A-Za-z0-9_.-]*", k)]
    if invalid_names:
        raise ReleaseError(
            f"NuGet.config packageSources key(s) {invalid_names} are valid source names; "
            "source keys must be XML element names to map packageSourceCredentials."
        )

    creds_elem = None
    for child in list(root):
        if isinstance(child.tag, str) and child.tag == "packageSourceCredentials":
            creds_elem = child
            break
    if creds_elem is None:
        creds_elem = ET.Element("packageSourceCredentials")
        insert_pos = 0
        for index, child in enumerate(list(root)):
            if isinstance(child.tag, str) and child.tag == "packageSources":
                insert_pos = index + 1
        root.insert(insert_pos, creds_elem)

    for child in list(creds_elem):
        tag_local = child.tag.rsplit("}", 1)[-1] if isinstance(child.tag, str) else ""
        if tag_local.lower() in matched_lower:
            creds_elem.remove(child)

    for key in matched_keys:
        block = ET.SubElement(creds_elem, key)
        ET.SubElement(block, "add", key="Username", value=safe_username)
        ET.SubElement(block, "add", key="ClearTextPassword", value=safe_token)
        ET.SubElement(block, "add", key="ValidAuthenticationTypes", value="Basic")

    ET.indent(root, space="  ")
    return ET.tostring(root, encoding="utf-8", xml_declaration=True)


class TemporaryNuGetCredentials:
    """Create isolated NuGet.Config (0600 inside a 0700 dir) and delete it on exit.

    `.config_file` is passed via `-p:RestoreConfigFile=<path>` to `dotnet pack`
    (and `.env()` exports RestoreConfigFile for MSBuild) and via `--configfile`
    <path> to `dotnet nuget push`. No token on argv; `$HOME/.nuget` untouched.
    """

    def __init__(
        self,
        *,
        project_root: Path | None = None,
        source_url: str = DEFAULT_NUGET_FEED,
        token: str | None = None,
        username: str | None = None,
    ):
        self.project_root = Path(project_root) if project_root is not None else None
        self.source_url = source_url
        self._token = token
        self.username = username
        self.directory: Path | None = None
        self.config_file: str | None = None

    def _read_repo_config_text(self) -> str | None:
        if self.project_root is None:
            return None
        for name in ("NuGet.config", "NuGet.Config", "nuget.config"):
            candidate = self.project_root / name
            if candidate.is_file():
                return candidate.read_text(encoding="utf-8")
        return None

    def __enter__(self):
        token = self._token or load_token(required=True)
        username = self.username or os.environ.get("GITHUB_ACTOR") or "heretical-ci"
        repo_xml = self._read_repo_config_text()
        content = _compose_nuget_config(repo_xml, self.source_url, token, username)

        self.directory = Path(tempfile.mkdtemp(prefix="heretical-ci-nuget-"))
        os.chmod(self.directory, 0o700)
        target = self.directory / "NuGet.Config"
        fd = os.open(str(target), os.O_WRONLY | os.O_CREAT | os.O_EXCL, 0o600)
        try:
            with os.fdopen(fd, "wb") as handle:
                handle.write(content)
        except Exception:
            os.close(fd) if _fd_is_open(fd) else None
            shutil.rmtree(self.directory, ignore_errors=True)
            raise
        self.config_file = str(target)
        return self

    def env(self) -> dict:
        result = dict(os.environ)
        if self.config_file:
            result["RestoreConfigFile"] = self.config_file
        return result

    def __exit__(self, exc_type, exc, tb):
        if self.directory is not None:
            shutil.rmtree(self.directory, ignore_errors=True)
            self.directory = None
            self.config_file = None
        return False


def _fd_is_open(fd: int) -> bool:
    try:
        os.fstat(fd)
        return True
    except OSError:
        return False


@contextmanager
def temporary_git_token_token_environment(
    token: str | None,
    *,
    username: str = "x-access-token",
    safe_directories=(),
):
    """Yield an environment mapping for authenticated `git` subprocesses.

    Uses a zero-secrets shell helper script stored in a 0700 temp dir that reads
    token from child environment HS_GIT_CRED_TOKEN. Employs contiguous GIT_CONFIG_*
    indices while preserving existing safe.directory entries (and inserts empty
    credential.helper first to clear any inherited machine-wide helpers). Never
    writes a token into `.git/config`, `--global` config, or git remote URLs.
    """
    secrets = [token] if token else []
    temp_dir = Path(tempfile.mkdtemp(prefix="heretical-ci-gitcred-"))
    os.chmod(temp_dir, 0o700)
    try:
        helper_path = temp_dir / "git-credential.sh"
        content = (
            "#!/bin/sh\n"
            'if [ "${1:-get}" != "get" ]; then exit 0; fi\n'
            'printf "username=%s\\n" "${HS_GIT_CRED_USER:-x-access-token}"\n'
            'printf "password=%s\\n" "${HS_GIT_CRED_TOKEN}"\n'
        ).encode("utf-8")
        fd = os.open(str(helper_path), os.O_WRONLY | os.O_CREAT | os.O_EXCL, 0o700)
        with os.fdopen(fd, "wb") as handle:
            handle.write(content)
        os.chmod(helper_path, 0o700)

        env = dict(os.environ)
        pairs = []
        try:
            declared = int(env.get("GIT_CONFIG_COUNT") or 0)
        except ValueError:
            declared = 0
        for i in range(max(0, min(declared, 64))):
            kw = env.get(f"GIT_CONFIG_KEY_{i}")
            vw = env.get(f"GIT_CONFIG_VALUE_{i}")
            if kw is not None and vw is not None:
                pairs.append((kw, vw))

        # Remove all existing high-index GIT_CONFIG_* environment entries before rebuild.
        for key in list(env.keys()):
            if key.startswith("GIT_CONFIG_KEY_") or key.startswith("GIT_CONFIG_VALUE_") or key == "GIT_CONFIG_COUNT":
                env.pop(key, None)

        for d in safe_directories:
            if d and (("safe.directory", str(d)) not in pairs):
                pairs.append(("safe.directory", str(d)))

        if token:
            # Empty helper value resets any inherited global/store credential.helper chain.
            pairs.append(("credential.helper", ""))
            pairs.append(("credential.helper", f"!{shlex.quote(str(helper_path))}"))
            env["HS_GIT_CRED_TOKEN"] = token
            env["HS_GIT_CRED_USER"] = username

        for idx, (key, value) in enumerate(pairs):
            env[f"GIT_CONFIG_KEY_{idx}"] = key
            env[f"GIT_CONFIG_VALUE_{idx}"] = value
        env["GIT_CONFIG_COUNT"] = str(len(pairs))
        env["GIT_TERMINAL_PROMPT"] = "0"
        env["GCM_INTERACTIVE"] = "never"
        yield env, secrets
    finally:
        shutil.rmtree(temp_dir, ignore_errors=True)


def run_git(
    repo_root: Path,
    args: list,
    *,
    env: dict | None = None,
    check: bool = True,
    secrets=(),
    timeout: int = 120,
) -> str:
    """Execute a git subcommand with UTF-8 output and redacted error reporting."""
    cwd_path = Path(repo_root)
    cmd = ["git", "-C", str(cwd_path), "-c", "core.quotepath=false"] + [str(a) for a in args]
    completed = subprocess.run(
        cmd,
        capture_output=True,
        timeout=timeout,
        check=False,
        env=env,
    )
    stdout_text = completed.stdout.decode("utf-8", errors="replace")
    stderr_text = completed.stderr.decode("utf-8", errors="replace")
    local_secrets = list(secrets or ()) + [env.get("HS_GIT_CRED_TOKEN")] if env else list(secrets or ())
    local_secrets = [s for s in local_secrets if isinstance(s, str) and s]
    if check and completed.returncode != 0:
        detail = redact((stderr_text or stdout_text)[:1200], local_secrets).strip()
        raise GitCommandError(
            f"git {' '.join(str(a) for a in args[:4])} failed (exit {completed.returncode}): {detail}"
        )
    return (
        stdout_text
        if completed.returncode == 0
        else redact(stderr_text or stdout_text, local_secrets)
    )

