#!/usr/bin/env python3
"""Package-feed maintenance pipelines: mark-all-for-bump and trim-published-versions.

Subcommands:
- `mark` — records a tracked `packaging/bump-request.json` intent marking all manifest packages
  (default `markAllForBump: true`) to be bumped on the next publish run, opened via an isolated
  branch PR (`--open-pr`), written locally uncommitted (`--write-local`), or previewed safely
  (default `--dry-run` — never touches tracked or feeds). Optional `--mode bump` immediately
  performs the full package version bump through the canonical publish engine.
  Standard `publish` pipelines consume `packaging/bump-request.json`: `--mark-all` is coined as a
  friendly flag alias of `--force-all`, marker `bumpLevel`/`suffix` apply if explicit CLI options
  do not fight them, and the consumed marker deletion lands in bookkeeping PR commit after real publish.

- `trim` — deletes old published versions on GitHub Packages ONLY for packages OWNED in this
  repository's manifest (`packaging/release-manifest.json`; or an explicit `--package` subset of
  manifest IDs — never blindly enumerates unrelated packages on the shared organization feed).
  That is: by default it keeps ONLY the single highest SemVer-precedence version per package
  (`--keep 1` -> Option 'latest version per package' semantic). `--keep N` (N >= 1, `TRIM_KEEP` env)
  is available if operator wants N latest versions kept. Every version not kept in the snapshot is
  deleted via GitHub DELETE version API using server integer version `id` (never string name in URL).

  Destructive safety rules built into `trim` (not overridable as opt-out flags):
  - Default local mode is `--dry-run` (zero DELETE HTTP calls); deletion requires `--confirm-delete-versions`
    (or CI pipeline manual explicit execution, which passes the flag; `TRIM_DRY_RUN=1` env can force dry-run preview).
  - Manifest-owned package IDs ONLY (unrelated package types/packages on org feed untouched).
  - keep_count >= 1 always: code NEVER deliberately deletes all versions of a package.
  - Set invariant checks (before every batch and before every call): keep and delete target IDs and version names
    are disjoint, positive integer version IDs, and kept list non-empty when package has feed versions.
  - Fresh per-package listing right before its deletion batch: any version uploaded AFTER that listing's
    snapshot was fetched is not in `to_delete` and therefore never receives a DELETE request.
  - OAuth `X-OAuth-Scopes` header pre-flight: if token metadata reports scopes, requires `delete:packages`
    in scope string before deleting the very first version (fine-grained PATs with no OAuth scope header fall
    back to fail-fast first response).
  - 401/403 token/scope rejection ABORTS IMMEDIATELY (prints partial action summary so retry sees remaining feed).
  - Specific policy-protected version rejects (e.g. HTTP 409 conflict, 422 policy denial) logged per item and
    other versions continue; final summary report JSON saved and process exits non-zero (1) so CI does not
    claim full clean prune.
  - Never places token in URLs, command-line args, git configs or printed/stderr text (message redaction).

Stdlib only.
"""

from __future__ import annotations

from dataclasses import dataclass, field
from datetime import datetime, timezone
import json
import os
from pathlib import Path
import re
import sys
import time
import urllib.error
import urllib.parse
import urllib.request

_MODULE_DIR = str(Path(__file__).resolve().parent)
if _MODULE_DIR not in sys.path:
    sys.path.insert(0, _MODULE_DIR)

import release_semver as rs  # noqa: E402
import release_changelogs as rc  # noqa: E402


class MaintenanceError(RuntimeError):
    """Operator-facing configuration or maintenance action failure."""


class PackagesAuthError(MaintenanceError):
    """Token lacked scope / rejected (401/403) or header scope check failed; batch must abort."""


class VersionProtectedError(MaintenanceError):
    """A specific package version cannot be deleted (e.g., HTTP 409 protection); skippable per item."""


@dataclass(frozen=True)
class VersionEntry:
    version_id: int
    name: str


@dataclass
class PackageTrimPlan:
    package_id: str
    on_feed: list[VersionEntry] = field(default_factory=list)
    kept: list[VersionEntry] = field(default_factory=list)
    to_delete: list[VersionEntry] = field(default_factory=list)
    warnings: list[str] = field(default_factory=list)

    def assert_invariants(self) -> None:
        if self.kept and len(self.kept) < 1:
            raise MaintenanceError(f"Internal invariant failure: {self.package_id} has zero kept versions.")
        keep_ids = {e.version_id for e in self.kept}
        del_ids = {e.version_id for e in self.to_delete}
        keep_names = {e.name.casefold() for e in self.kept}
        del_names = {e.name.casefold() for e in self.to_delete}
        if keep_ids & del_ids or keep_names & del_names:
            raise MaintenanceError(
                f"Unsafe trim plan for {self.package_id}: keep and delete sets intersect (ID or version name). Refusing."
            )
        if self.on_feed and len(self.kept) < 1:
            raise MaintenanceError(
                f"Unsafe trim plan for {self.package_id}: non-empty package plan keeps 0 versions. Refusing to wipe package."
            )
        for entry in self.to_delete:
            if not isinstance(entry.version_id, int) or isinstance(entry.version_id, bool) or entry.version_id <= 0:
                raise MaintenanceError(f"Invalid version ID in delete target: {entry.version_id!r}")

    def keep_version_str(self) -> str:
        return ", ".join(e.name for e in self.kept) if self.kept else "(none — package not on feed)"




def _http_tuple_response(response, default_status: int = 200):
    status = int(getattr(response, "status", default_status) or response.getcode())
    raw_headers = dict(response.headers.items()) if getattr(response, "headers", None) else {}
    body = response.read()
    return status, raw_headers, body


class GitHubPackagesAdminClient:
    """Fail-closed GitHub Packages REST admin client (preview + exact version-ID DELETE)."""

    def __init__(
        self,
        *,
        owner: str = rs.DEFAULT_OWNER,
        token: str | None = None,
        api_base: str = rs.DEFAULT_GITHUB_API,
        timeout_s: float = 45.0,
        max_retries: int = 3,
        transport=None,
        sleeper=time.sleep,
    ):
        self.owner = owner
        self.token = token if isinstance(token, str) and token else rs.load_token(required=False)
        self.api_base = api_base.rstrip("/")
        self.timeout_s = timeout_s
        self.max_retries = max(1, int(max_retries))
        self._transport = transport or self._default_transport
        self.sleeper = sleeper
        self.calls_log: list[tuple[str, str]] = []

    def _default_transport(self, method: str, url: str, headers: dict, body: bytes | None, timeout_s: float):
        req = urllib.request.Request(url, data=body, headers=headers, method=method)
        secrets = [self.token] if self.token else []
        try:
            with urllib.request.urlopen(req, timeout=timeout_s) as response:
                return _http_tuple_response(response, default_status=200)
        except urllib.error.HTTPError as error:
            return _http_tuple_response(error, default_status=error.code)
        except urllib.error.URLError as error:
            reason = rs.redact(str(getattr(error, "reason", error)), secrets)
            raise MaintenanceError(f"Network failure on {method} {url.split('?', 1)[0]}: {reason}") from None

    @staticmethod
    def _header(headers: dict, name_lower: str):
        for k, v in (headers or {}).items():
            if str(k).lower() == name_lower:
                return v
        return None

    def request_raw(self, method: str, path_or_url: str) -> tuple[int, dict, bytes]:
        """Send request with fixed headers and policy handling (retries only on safe transient classes)."""
        url = path_or_url if path_or_url.startswith(("https://", "http://")) else f"{self.api_base}{path_or_url}"
        clean_url_safe = url.split("?", 1)[0]
        headers = {
            "Accept": "application/vnd.github+json",
            "User-Agent": "heretical-package-maintenance/1.0",
            "X-GitHub-Api-Version": "2022-11-28",
        }
        if self.token:
            headers["Authorization"] = f"Bearer {self.token}"
        secrets = [self.token] if self.token else []
        self.calls_log.append((method, clean_url_safe))

        last_issue = "no response details"
        for attempt in range(1, self.max_retries + 1):
            status, hdr_raw, body = self._transport(method, url, dict(headers), None, self.timeout_s)
            status = int(status)
            hdr_lower = {str(k).lower(): str(v) for k, v in (hdr_raw or {}).items()}
            snippet = rs.redact((body or b"").decode("utf-8", errors="replace")[:1000], secrets).replace("\n", " ").strip()[:300]

            if 200 <= status < 300 or status == 404:
                return status, hdr_lower, body or b""

            if status == 401 or (status == 403 and "secondary rate limit" not in snippet.lower() and "retry-after" not in hdr_lower):
                raise PackagesAuthError(
                    f"GitHub Packages returned HTTP {status} on {method} {clean_url_safe}: {snippet or hdr_lower.get('x-oauth-scopes', '')}. "
                    "Aborting maintenance batch immediately (token invalid/scope insufficient)."
                )
            if status == 403 or status == 429 or status >= 500:
                last_issue = f"HTTP {status}: {snippet[:200]}"
                if attempt < self.max_retries:
                    retry_after = hdr_lower.get("retry-after")
                    delay_s = float(retry_after) if str(retry_after or "").strip().isdigit() else (2.0 ** (attempt - 1))
                    self.sleeper(min(10.0, max(0.1, delay_s)))
                    continue
                raise MaintenanceError(f"GitHub Packages repeated {status} after {self.max_retries} attempts on {clean_url_safe}: {snippet}")
            # Return 4xx policy/validation or conflict results to caller for structured handling.
            return status, hdr_lower, body or b""
        raise MaintenanceError(f"GitHub Packages transient loop exhausted on {clean_url_safe}: {last_issue}")

    def organization_packages_page0(self) -> tuple[int, dict, list]:
        """Small GET whose response headers provide classic PAT scope visibility."""
        owner_q = urllib.parse.quote(self.owner, safe="")
        status, headers, data = self.request_raw(
            "GET", f"/orgs/{owner_q}/packages?package_type=nuget&per_page=1&page=1"
        )
        parsed = [] if data in (None, b"") else json.loads(data.decode("utf-8"))
        if status == 200 and not isinstance(parsed, list):
            raise MaintenanceError("Expected a package listing array from GitHub Packages API.")
        return status, headers, parsed

    def assert_delete_scope_ready(self) -> None:
        status, headers, _ = self.organization_packages_page0()
        if status != 200:
            raise MaintenanceError(f"Scope pre-flight GET failed with HTTP {status}; refusing to delete versions.")
        scopes_header = self._header(headers, "x-oauth-scopes")
        if scopes_header is not None and str(scopes_header).strip() != "":
            scopes_set = {s.strip().lower() for s in str(scopes_header).split(",") if s.strip()}
            if "delete:packages" not in scopes_set:
                raise PackagesAuthError(
                    "Token `X-OAuth-Scopes` does NOT include `delete:packages` (observed scopes: "
                    f"{sorted(scopes_set)}). Refusing to delete on feed with insufficient token scopes."
                )

    def list_version_entries(self, package_id: str) -> list[VersionEntry]:
        """Return all published package versions as VersionEntry with integer server IDs."""
        package_id = rs.validate_package_id(package_id)
        owner_q = urllib.parse.quote(self.owner, safe="")
        pkg_q = urllib.parse.quote(package_id, safe="")
        collected: dict[int, VersionEntry] = {}
        name_to_id: dict[str, int] = {}
        finished = False
        for page in range(1, 201):
            status, _headers, body = self.request_raw(
                "GET",
                f"/orgs/{owner_q}/packages/nuget/{pkg_q}/versions?per_page=100&page={page}",
            )
            if status == 404:
                finished = True
                break
            data = json.loads(body.decode("utf-8"))
            if not isinstance(data, list):
                raise MaintenanceError(f"Expected array of version objects for {package_id}, got {type(data).__name__}.")
            for entry in data:
                if not isinstance(entry, dict):
                    raise MaintenanceError(f"Malformed version entry for {package_id}: {entry!r}")
                raw_id = entry.get("id")
                vname = entry.get("name")
                vid = None
                if isinstance(raw_id, int) and not isinstance(raw_id, bool):
                    vid = raw_id
                elif isinstance(raw_id, str) and raw_id.strip().isdigit():
                    vid = int(raw_id.strip())
                if vid is None or vid <= 0 or not isinstance(vname, str) or not vname.strip() or any(ch.isspace() for ch in vname):
                    raise MaintenanceError(f"Missing or invalid server integer version ID or version name for {package_id}: {entry!r}")
                name_norm = vname.strip()
                cf = name_norm.casefold()
                if cf in name_to_id and name_to_id[cf] != vid:
                    raise MaintenanceError(f"Ambiguous two different server version IDs {name_to_id[cf]} and {vid} share name {name_norm}; refusing to trim that package.")
                if vid not in collected:
                    name_to_id[cf] = vid
                    collected[vid] = VersionEntry(version_id=vid, name=name_norm)
            if len(data) < 100:
                finished = True
                break
        if not finished:
            raise MaintenanceError(f"Version pagination exceeded limit for {package_id}; refusing incomplete list.")
        return list(collected.values())

    def delete_version_entry(self, package_id: str, version_id: int) -> tuple[str, int, str]:
        """DELETE one exact version identified by server integer `id` (never string version name)."""
        if not isinstance(version_id, int) or isinstance(version_id, bool) or version_id <= 0:
            raise MaintenanceError(f"Refusing non-positive/non-integer version ID for DELETE: {version_id!r}")
        package_id = rs.validate_package_id(package_id)
        owner_q = urllib.parse.quote(self.owner, safe="")
        pkg_q = urllib.parse.quote(package_id, safe="")
        # Integer formatting makes last path segment strictly base-10 digits.
        url_path = f"/orgs/{owner_q}/packages/nuget/{pkg_q}/versions/{int(version_id)}"
        status, _headers, body = self.request_raw("DELETE", url_path)
        secrets = [self.token] if self.token else []
        text = rs.redact((body or b"").decode("utf-8", errors="replace"), secrets).replace("\n", " ").strip()
        if 200 <= status < 300:
            return "deleted", status, "OK"
        if status == 404:
            return "already_absent", status, "Already absent on feed"
        if status in (400, 409, 422, 423):
            raise VersionProtectedError(f"Version {version_id} of {package_id} protected/declined HTTP {status}: {text[:200]}")
        raise MaintenanceError(f"Unexpected DELETE HTTP {status} for {package_id} version ID {version_id}: {text[:200]}")


def precedence_sort_version_entries(entries: list[VersionEntry]) -> list[VersionEntry]:
    return sorted(
        entries,
        key=lambda e: (rs.semver_sort_key(e.name), e.name),
        reverse=True,
    )


def build_package_trim_plan(package_id: str, entries: list[VersionEntry], keep_count: int = 1) -> PackageTrimPlan:
    """Build deterministic N-latest version retention plan for one package and verify safety sets."""
    if not isinstance(keep_count, int) or isinstance(keep_count, bool) or keep_count < 1:
        raise MaintenanceError(f"keep_count must be a positive integer >= 1, got {keep_count!r}.")

    dedup_by_id: dict[int, VersionEntry] = {}
    cf_names = {}
    for entry in entries:
        if not isinstance(entry, VersionEntry) or not isinstance(entry.version_id, int) or entry.version_id <= 0 or not entry.name.strip():
            raise MaintenanceError(f"Invalid version entry for {package_id}: {entry!r}")
        cf = entry.name.strip().casefold()
        if cf in cf_names and cf_names[cf] != entry.version_id:
            raise MaintenanceError(f"Ambiguous duplicate version names {entry.name} in {package_id} with different IDs — refusing plan.")
        cf_names[cf] = entry.version_id
        dedup_by_id[entry.version_id] = VersionEntry(entry.version_id, entry.name.strip())

    unique_sorted = precedence_sort_version_entries(list(dedup_by_id.values()))
    plan = PackageTrimPlan(
        package_id=package_id,
        on_feed=list(unique_sorted),
        kept=unique_sorted[:keep_count],
        to_delete=unique_sorted[keep_count:],
    )
    if kept_has_legacy_or_prerelease(plan.kept):
        if plan.kept:
            warning_list = list(plan.warnings)
            warning_list.append(
                f"Highest retained version on feed is a pre-release version (`{plan.kept[0].name}`); older clean releases may be deleted "
                "while keeping pre-release. Consider bumping a clean Major.Minor.Patch version first if you want a numeric release kept."
            )
            plan.warnings = warning_list
    plan.assert_invariants()
    return plan


def kept_has_legacy_or_prerelease(entry_list: list[VersionEntry]) -> bool:
    if not entry_list or len(entry_list) == 0:
        return False
    name0 = entry_list[0].name
    # Simple SemVer string content check to detect pre-release tag of any kind.
    clean = name0.strip().partition("+")[0]
    return "-" in clean


def parse_positive_keep_count(value) -> int:
    try:
        keep_n = int(str(value).strip())
    except (ValueError, TypeError):
        raise ValueError(f"Invalid keep count {value!r}: pass a positive integer (>= 1).") from None
    if keep_n < 1:
        raise ValueError(f"keep count must be >= 1 (never allow deleting all versions of a package): {keep_n!r}")
    return keep_n


def _manifest_package_ids(repo_root: Path) -> list[str]:
    from per_package_publish import load_package_specs  # deferred to avoid runtime cycle

    specs, _ = load_package_specs(Path(repo_root))
    return [s.package_id for s in specs]


def select_manifest_package_ids(manifest_ids: list[str], requested_names=None) -> list[str]:
    """Validate selection against OWNED manifest packages; unknown IDs fail closed before calling feed."""
    lookup = {pid.lower(): pid for pid in manifest_ids}
    if not requested_names:
        return sorted(set(manifest_ids), key=str.lower)

    expanded: list[str] = []
    for item in requested_names:
        for token_part in str(item).split(","):
            s = token_part.strip()
            if s:
                expanded.append(s)
    if not expanded:
        raise MaintenanceError("Explicit package selection list came out empty; pass package IDs or omit selection for all manifest packages.")

    out = []
    for token_part in expanded:
        match = lookup.get(token_part.lower())
        if match is None:
            raise MaintenanceError(
                f"Refusing package cleanup request for {token_part!r}: it is NOT owned in this repository's release manifest "
                "(never trim unrelated packages on the shared GitHub Packages organization feed)."
            )
        if match.lower() not in [x.lower() for x in out]:
            out.append(match)
    return out


def compute_trim_plans(client, manifest_ids: list[str], keep_count: int, requested_names=None) -> list[PackageTrimPlan]:
    keep_num = parse_positive_keep_count(keep_count)
    chosen_ids = select_manifest_package_ids(manifest_ids, requested_names)
    plans = []
    for package_id in chosen_ids:
        entries = client.list_version_entries(package_id)
        plans.append(build_package_trim_plan(package_id, entries, keep_count=keep_num))
    return plans


def trim_plans_to_dict(plans: list[PackageTrimPlan], keep_count: int) -> dict:
    return {
        "schemaVersion": 1,
        "ownershipScope": "repository release-manifest packages only",
        "keepLatestCountPerPackage": keep_count,
        "statistics": {
            "packagesConsidered": len(plans),
            "packagesOnFeed": sum(1 for p in plans if p.on_feed),
            "totalVersionsOnFeed": sum(len(p.on_feed) for p in plans),
            "versionsKept": sum(len(p.kept) for p in plans),
            "versionsToDelete": sum(len(p.to_delete) for p in plans),
        },
        "plans": [
            {
                "packageId": p.package_id,
                "versionsOnFeedCount": len(p.on_feed),
                "keepVersionNames": [e.name for e in p.kept],
                "keepVersionIds": [e.version_id for e in p.kept],
                "deleteVersionNames": [e.name for e in p.to_delete],
                "deleteVersionIds": [e.version_id for e in p.to_delete],
                "warnings": list(p.warnings),
            }
            for p in plans
        ],
    }


def write_trim_artifact_json(repo_root: Path, filename: str, doc: dict) -> Path:
    clean_filename = re.sub(r"[^A-Za-z0-9._-]+", "-", filename).strip("-") or "report.json"
    if not clean_filename.endswith(".json"):
        clean_filename += ".json"
    shell_target = Path(repo_root) / "artifacts" / "package-cleanup" / clean_filename
    rs.atomic_write_text(shell_target, json.dumps(doc, indent=2, ensure_ascii=False) + "\n")
    return shell_target


def print_trim_summary(plans: list[PackageTrimPlan]) -> None:
    packages_on_feed = [p for p in plans if p.on_feed]
    del_total = sum(len(p.to_delete) for p in plans)
    keep_total = sum(len(p.kept) for p in plans)
    print(
        f"\nTrim plan summary: {len(plans)} manifest package(s) selected ({len(packages_on_feed)} present on feed) "
        f"— keeping {keep_total} version(s) total, planning to DELETE {del_total} old version(s).",
        flush=True,
    )
    for plan in plans:
        # Avoid massive console spam by listing up to 8 exact version names + overflow count; full listing saved to JSON.
        del_names = [e.name for e in plan.to_delete]
        shown = del_names[:8]
        overflow_note = f" (+{len(del_names) - len(shown)} more)" if len(del_names) > len(shown) else ""
        del_preview = ", ".join(shown) if shown else "(none to delete)"
        suffix_line = f"  {plan.package_id}:\n    KEEP: {plan.keep_version_str()}\n    DELETE ({len(del_names)}): {del_preview}{overflow_note}"
        print(suffix_line, flush=True)
        for warn in plan.warnings:
            print(f"    WARNING: {warn}", flush=True)


def execute_trim_with_fresh_package_snapshots(client, manifest_ids: list[str], keep_count: int, requested_names: list | None, repo_root: Path) -> dict:
    """Execute safe deletion by re-fetching package list immediately before each package's batch.

    Properties guaranteed:
    - Never attempt DELETE on any (version ID, version name) belonging to the `kept` set of `plan` computed
      immediately for this delete batch.
    - Any version uploaded AFTER `list_version_entries(package_id)` snapshot occurred is simply not present
      in `to_delete`, so it cannot receive a DELETE call.
    - Auth 401/403 aborts loop IMMEDIATELY (writing a partial report artifact for retry visibility).
    - Specific policy-protected versions (409/422/400) and other per-item non-auth failures are recorded
      and loop continues; caller reports overall failure count / exit code 1 when anything failed cleanup.
    """
    keep_num = parse_positive_keep_count(keep_count)
    chosen_ids = select_manifest_package_ids(manifest_ids, requested_names)

    # Initial pre-flight scope check performed BEFORE any DELETE is sent (caller also prechecks).
    deleted_items = []
    already_absent_items = []
    failed_items = []
    processed_packages = 0

    result_doc = {
        "schemaVersion": 1,
        "completed": False,
        "abortedOnAuthError": None,
        "deleted": deleted_items,
        "alreadyAbsent": already_absent_items,
        "failed": failed_items,
    }

    try:
        for package_id in chosen_ids:
            # Fresh listing per package — builds the snapshot we will derive both keep and delete lists from.
            fresh_entries = client.list_version_entries(package_id)
            item_plan = build_package_trim_plan(package_id, fresh_entries, keep_count=keep_num)
            item_plan.assert_invariants()
            keep_names_cf = {e.name.casefold() for e in item_plan.kept}
            keep_ids_set = {e.version_id for e in item_plan.kept}

            for candidate_entry in item_plan.to_delete:
                # Never ever touch anything kept by this snapshot, checked right before network call.
                if candidate_entry.version_id in keep_ids_set or candidate_entry.name.casefold() in keep_names_cf:
                    raise MaintenanceError(
                        f"Internal invariant halt: attempted to delete a version inside the KEEP set ({package_id} {candidate_entry.name})! Aborting."
                    )
                try:
                    outcome, status_c, desc = client.delete_version_entry(package_id, candidate_entry.version_id)
                    record_row = {
                        "packageId": package_id,
                        "versionId": candidate_entry.version_id,
                        "versionName": candidate_entry.name,
                        "httpStatus": status_c,
                    }
                    if outcome == "deleted":
                        deleted_items.append(record_row)
                    else:
                        already_absent_items.append(record_row)
                except PackagesAuthError:
                    raise
                except (VersionProtectedError, MaintenanceError) as item_error:
                    failed_items.append(
                        {
                            "packageId": package_id,
                            "versionId": candidate_entry.version_id,
                            "versionName": candidate_entry.name,
                            "error": rs.redact(str(item_error), [client.token] if client.token else [])[:300],
                        }
                    )
            processed_packages += 1

        result_doc["completed"] = True
        result_doc["packagesProcessedCount"] = processed_packages
        result_doc["counts"] = {
            "deleted": len(deleted_items),
            "alreadyAbsent": len(already_absent_items),
            "failed": len(failed_items),
        }
        return result_doc
    except PackagesAuthError as exc_auth:
        result_doc["abortedOnAuthError"] = rs.redact(str(exc_auth), [client.token] if client.token else [])[:400]
        result_doc["packagesFullyProcessedBeforeAbort"] = processed_packages
        result_doc["counts"] = {
            "deleted": len(deleted_items),
            "alreadyAbsent": len(already_absent_items),
            "failed": len(failed_items),
        }
        result_doc["abortedRemainingPackagesNeedRecheck"] = chosen_ids[processed_packages:]
        exc_auth.partial_report = result_doc
        raise


def run_trim_cli(root: Path, args, env: dict | None = None, client=None) -> int:
    env_map = os.environ if env is None else env
    keep_count = parse_positive_keep_count(args.keep or env_map.get("TRIM_KEEP") or 1)

    force_dryrun_override = (env_map.get("TRIM_DRY_RUN") or "").strip().lower() in ("1", "true", "yes")
    confirm_deletes = bool(args.confirm_delete_versions) and not force_dryrun_override
    if args.dry_run and args.confirm_delete_versions:
        raise ValueError("Conflicting flags: pass either --dry-run OR --confirm-delete-versions, not both.")
    confirm_deletes = confirm_deletes and not args.dry_run

    token = rs.load_token(required=False, environ=env_map)
    c = client if client is not None else GitHubPackagesAdminClient(
        owner=args.owner or rs.DEFAULT_OWNER,
        token=token,
        api_base=args.api_base or (env_map.get("PUBLISH_GITHUB_API_BASE") or rs.DEFAULT_GITHUB_API),
    )

    manifest_ids = _manifest_package_ids(root)
    req_names = args.packages if args.packages is not None else (env_map.get("TRIM_PACKAGES") if env_map.get("TRIM_PACKAGES") else None)
    # Validate package selection early (fail closed before any feed API call on invalid selection).
    select_manifest_package_ids(manifest_ids, req_names)

    token_present = bool(getattr(c, "token", None))
    if confirm_deletes and not token_present:
        raise PackagesAuthError("Token is required to delete published package versions. Set GITHUB_TOKEN with read:packages and delete:packages.")

    if confirm_deletes:
        # Pre-flight X-OAuth-Scopes check when header is supplied (classic PAT). Refuses BEFORE any DELETE.
        c.assert_delete_scope_ready()
        print(
            "[trim] Executing version pruning (confirmation mode): re-snapshotting each package immediately "
            "before its batch and keeping top SemVer versions...",
            flush=True,
        )
        # Wrap execute to persist partial report even on auth abort exception:
        try:
            report = execute_trim_with_fresh_package_snapshots(c, manifest_ids, keep_count, req_names, root)
        except PackagesAuthError as auth_call:
            partial_report = getattr(auth_call, "partial_report", None) or {"completed": False, "abortedOnAuthError": True, "error": rs.redact(str(auth_call), [c.token] if getattr(c, "token", None) else [])}
            write_trim_artifact_json(repo_root=Path(root), filename="trim-execution-report.json", doc=partial_report)
            raise
        out_artifact = write_trim_artifact_json(Path(root), "trim-execution-report.json", report)
        counts = report.get("counts", {})
        print(
            f"[trim] Cleanup completed: deleted={counts.get('deleted', 0)}, alreadyAbsent={counts.get('alreadyAbsent', 0)}, "
            f"failed={counts.get('failed', 0)}. Report: {out_artifact}",
            flush=True,
        )
        if counts.get("failed", 0) > 0:
            print(f"[trim] Returning non-zero exit (1) because {counts['failed']} target version(s) could not be deleted (e.g. protected versions).", file=sys.stderr, flush=True)
            return 1
        return 0

    # Pure dry-run planning:
    plans = compute_trim_plans(c, manifest_ids, keep_count, req_names)
    print_trim_summary(plans)
    report_doc = trim_plans_to_dict(plans, keep_count)
    out_json = write_trim_artifact_json(Path(root), "trim-plan.json", report_doc)
    run_utc_name = datetime.now(timezone.utc).strftime("trim-plan-%Y%m%dT%H%M%SZ.json")
    write_trim_artifact_json(Path(root), run_utc_name, report_doc)
    print(
        f"\nTRIM DRY RUN: no versions were deleted (zero DELETE requests sent). "
        f"Machine-readable plan saved to {out_json}. Pass --confirm-delete-versions to execute — package versions deleted via this feed are permanent.",
        flush=True,
    )
    return 0


def resolve_mark_selection_level_and_suffix(args, env: dict) -> tuple[str, str, list | None]:
    """Resolve level and explicit suffix label for the bump-request file (CLI > env > default)."""
    cli_b = getattr(args, "bump", None)
    env_b = (env.get("PUBLISH_BUMP") or "").strip().lower()
    level = cli_b or (env_b if env_b else "patch")
    rs.validate_bump_level(level)

    raw_suffix = getattr(args, "suffix", None)
    suffix_source = raw_suffix if raw_suffix is not None else env.get("PUBLISH_SUFFIX", "")
    label = rs.normalize_suffix(suffix_source)
    requested_pkg_ids = getattr(args, "packages", None)
    return level, label, requested_pkg_ids


def run_mark_cli(root: Path, args, env: dict | None = None) -> int:
    from publish_intent import (
        BUMP_REQUEST_PATH,
        BumpRequestError,
        build_mark_request,
        serialize_bump_request,
        commit_tree_changes_to_branch,
        _is_safe_branch_name,
    )
    import per_package_publish as pp

    root = Path(root).resolve()
    env_map = os.environ if env is None else env

    # Mark is safety-mark: default pure dry-run unless explicitly asked --write-local or --open-pr AND not dry-forced.
    dry_env_force = any(
        (env_map.get(k) or "").strip().lower() in ("1", "true", "yes")
        for k in ("PUBLISH_DRY_RUN", "MAINTENANCE_DRY_RUN", "MARK_DRY_RUN")
    )
    mode_is_dry = args.dry_run or dry_env_force or (not args.write_local and not args.open_pr)

    manifest_ids = _manifest_package_ids(root)
    # Validate targeting via subset selector or all manifest ids before building marker content.
    selected_targets = select_manifest_package_ids(manifest_ids, args.packages)
    level, suffix_label, req_names = resolve_mark_selection_level_and_suffix(args, env_map)
    canonical_pkg_list = None if not args.packages else selected_targets
    request_dict = build_mark_request(level=level, suffix=suffix_label, package_ids=canonical_pkg_list)
    serialized = serialize_bump_request(request_dict)
    target_marker_file = root / BUMP_REQUEST_PATH
    dry_result = {
        "action": "would-mark" if mode_is_dry else ("write-local" if args.write_local else "open-pr"),
        "bumpRequestFile": BUMP_REQUEST_PATH,
        "bumpLevel": level,
        "suffix": suffix_label,
        "markAllForBump": request_dict["markAllForBump"],
        "markedPackagesCount": len(selected_targets),
        "markedPackages": selected_targets,
        "trackedFileWouldChange": (not target_marker_file.is_file()) or target_marker_file.read_text(encoding="utf-8") != serialized,
    }

    if mode_is_dry:
        out_artifact = write_trim_artifact_json(root, "mark-all-preview.json", dry_result)
        print("\n=== MARK PACKAGES FOR BUMP (DRY RUN — no tracked file changes, no packages published) ===", flush=True)
        print(f"Would write {BUMP_REQUEST_PATH} marking {len(selected_targets)} package(s): level={level}, suffix={repr(suffix_label) or '(empty/no suffix)'!r}", flush=True)
        shown_ids = selected_targets[:30]
        for pid in shown_ids:
            print(f"  - {pid}", flush=True)
        if len(selected_targets) > len(shown_ids):
            print(f"  ... and {len(selected_targets) - len(shown_ids)} more package(s) (full list in {out_artifact}).", flush=True)
        print(
            f"Next normal `publish` run consumes {BUMP_REQUEST_PATH} once (once merged to allowed branch and run on it): bumping all marked packages "
            "and removing this marker in the publish bookkeeping PR.\n",
            flush=True,
        )
        return 0

    if args.write_local:
        rs.atomic_write_text(target_marker_file, serialized)
        print(
            f"Applied {BUMP_REQUEST_PATH} marking {len(selected_targets)} package(s) for bump (uncommitted local working tree file).\n"
            "Next standard publish (--confirm-publish or CI publish-pipeline) will consume it once; "
            "review commit before merging to master.",
            flush=True,
        )
        return 0

    # Remaining option: --open-pr — does NOT write into working tree (plumbing branch commit only), leaves tree clean.
    if args.dry_run:
        raise ValueError("Internal: should have returned dry-run when --dry-run.")
    branch_name_current = pp._local_branch_name(root)
    allowed_branches = pp.parse_branch_list(args.allowed_branches or env_map.get("PUBLISH_ALLOWED_BRANCHES") or "master")
    if allowed_branches and branch_name_current not in allowed_branches:
        raise MaintenanceError(
            f"Refusing mark --open-pr from branch {branch_name_current or '<detached>'!r}; allowed branches {allowed_branches}."
        )

    porcelain_status = rs.run_git(root, ["status", "--porcelain"], check=True)
    if porcelain_status.strip() and not args.allow_dirty:
        raise MaintenanceError(
            f"Refusing mark --open-pr on a dirty working tree. Commit/stash unrelated changes or pass --allow-dirty locally. Dirty files:\n{porcelain_status[:600]}"
        )

    token = rs.load_token(required=True, environ=env_map)

    # Identical marker content already on disk at HEAD => no change needed, avoid spamming duplicate PR commits.
    if target_marker_file.is_file() and target_marker_file.read_text(encoding="utf-8") == serialized:
        print(f"Marker {BUMP_REQUEST_PATH} already contains identical SemVer bump intent — no duplicate PR needed.")
        return 0

    import hashlib as _hash_mod
    hex_digest_short = _hash_mod.sha256(serialized.encode("utf-8")).hexdigest()[:6]
    branch_name_requested = args.branch_name or (
        "automation/mark-all-bump-"
        + datetime.now(timezone.utc).strftime("%Y%m%dT%H%M%SZ")
        + "-"
        + hex_digest_short
    )
    if not _is_safe_branch_name(branch_name_requested):
        raise BumpRequestError(f"Branch name {branch_name_requested!r} is not safe for automatic push (only [A-Za-z0-9._/-] segments allowed, not master/main).")

    commit_sha, branch_extended = commit_tree_changes_to_branch(
        root,
        {BUMP_REQUEST_PATH: serialized},
        branch_name=branch_name_requested,
        commit_message="chore: mark packages for SemVer version bump",
        token=token,
    )
    if commit_sha is None:
        print("Branch tree matches base commit HEAD — determined no marker diff to commit, no PR opened.")
        return 0

    summary_listing = (
        f"All {len(selected_targets)} manifest packages are marked for bump (`markAllForBump: true`)."
        if request_dict["markAllForBump"]
        else f"{len(selected_targets)} specific marked packages: {', '.join(selected_targets)}"
    )
    body_markdown = f"""## Bump request: mark packages to be bumped (no packages published in this PR)

This PR only writes `{BUMP_REQUEST_PATH}` (contains no code/package uploads itself).

### Bump intent recorded
- {summary_listing}
- Bump level: `{level}` (when next publish runs without a higher-priority conflicting CLI override; `--patch`==`{level}` semantic).
- Suffix label: `{suffix_label if suffix_label else '(none — bare Major.Minor.Patch)'}`.

### How to apply and consume the marker
1. Review and merge this PR into `{branch_name_current if branch_name_current in allowed_branches else 'master'}`.
2. Manually trigger the normal **`publish`** pipeline (with no contradicting `--package` subset flags while `markAllForBump: true`).
   The publisher consumes `packaging/bump-request.json`, computes clean SemVer targets (skipping immutable existing versions),
   packs and inspects **all** marked packages before any upload, and uploads in ProjectReference order.
3. After publish completes, the publisher's automated bookkeeping PR removes/consumes `packaging/bump-request.json` so it does
   not re-bump on later ordinary publish runs (you can also pass `--ignore-bump-request` / `PUBLISH_IGNORE_BUMP_REQUEST=1` if needed).

### Safety
- Markings here never overwrite or delete immutable versions on GitHub Packages.
- Running Trim BEFORE bumping can still leave a pre-release version as highest when no clean release is published yet; run Bump/Publish first to
  publish clean successors, then use the `trim` pipeline to remove old versions.
"""
    pr_url = pp.open_bookkeeping_pull_request(
        repo_root=root,
        branch_name=branch_extended,
        base_branch=branch_name_current or "master",
        title=f"chore: mark {len(selected_targets)} package(s) for SemVer bump",
        body_markdown=body_markdown,
        token=token,
    )
    print(
        f"Marked packages record pushed to branch '{branch_extended}' (commit {commit_sha[:12]}). Branch PR URL: {pr_url}\n"
        "No package upload was performed.",
        flush=True,
    )
    return 0


def _argparse_positive_keep_count(raw_text: str) -> int:
    import argparse as _argp
    try:
        return parse_positive_keep_count(raw_text)
    except ValueError as error:
        raise _argp.ArgumentTypeError(str(error)) from None


def _build_cli_parser():
    import argparse as _argparse_module

    parser = _argparse_module.ArgumentParser(
        description="Repository package SemVer bump-marking and published-version trimming tool (dry-run safe by default)."
    )
    parser.add_argument(
        "--repo-root", default=None,
        help="Repository root directory (default folder containing eng/). Wrappers pass --repo-root explicitly.",
    )
    sub = parser.add_subparsers(dest="command", required=True)

    mark_p = sub.add_parser(
        "mark",
        help="Mark all (or specified) manifest packages as needing a SemVer version bump on next publish (via review PR or local file; no package publication).",
    )
    level_grp = mark_p.add_mutually_exclusive_group()
    level_grp.add_argument("--patch", dest="bump", action="store_const", const="patch", default=None, help="Target default bump level patch for marked packages (also default when omitted).")
    level_grp.add_argument("--minor", dest="bump", action="store_const", const="minor", default=None, help="Target default bump level minor (resets patch to 0).")
    level_grp.add_argument("--major", dest="bump", action="store_const", const="major", default=None, help="Target default bump level major (resets minor and patch to 0).")
    mark_p.add_argument(
        "--suffix", default=None, metavar="LABEL",
        help="Default pre-release suffix for marked packages (e.g. --suffix alpha; '' for plain Major.Minor.Patch; default no suffix unless PUBLISH_SUFFIX env set).",
    )
    mark_p.add_argument(
        "--package", "--packages", dest="packages", action="append", default=None, metavar="IDS",
        help="Mark only specified packages from release manifest (default -- without --package is mark ALL manifest packages).",
    )
    mode_grp = mark_p.add_mutually_exclusive_group()
    mode_grp.add_argument(
        "--dry-run", action="store_true",
        help="Explicit preview (also default when no mode flag supplied): print what would be marked, modify NO tracked files or feed.",
    )
    mode_grp.add_argument(
        "--write-local", action="store_true",
        help="Write packaging/bump-request.json uncommitted into working tree (local developer review).",
    )
    mode_grp.add_argument(
        "--open-pr", action="store_true",
        help="Commit packaging/bump-request.json to an isolated branch via git tree plumbing (leaves normal git index and worktree untouched), push branch and open a PR via GitHub API.",
    )
    mark_p.add_argument("--branch-name", default=None, metavar="BRANCH", help="Optional explicit branch name for --open-pr (never master or main).")
    mark_p.add_argument("--allowed-branches", default=None, metavar="LIST", help="Allowed current/base branches for --open-pr (default master or PUBLISH_ALLOWED_BRANCHES).")
    mark_p.add_argument("--allow-dirty", action="store_true", help="Allow --open-pr to run from a dirty local worktree (testing/local explicit override only).")
    mark_p.add_argument("--owner", default=rs.DEFAULT_OWNER, help="Owner org name metadata (default Heretical-Solutions).")

    trim_p = sub.add_parser(
        "trim",
        help="Trim published versions of repository-manifest package IDs on GitHub Packages (default dry-run; keeps top N latest versions, default 1).",
    )
    tmode = trim_p.add_mutually_exclusive_group()
    tmode.add_argument("--dry-run", action="store_true", help="Print full per-package keep/delete plan and write ignored JSON report; sends ZERO DELETE requests.")
    tmode.add_argument(
        "--confirm-delete-versions", action="store_true",
        help="Explicitly execute real permanent GitHub Packages version deletions after scope check and plan invariants passes.",
    )
    trim_p.add_argument(
        "--keep", type=_argparse_positive_keep_count, default=None, metavar="N",
        help="Number of highest SemVer-precedence versions to keep per package (default 1 = only the latest version; never 0). Env: TRIM_KEEP.",
    )
    trim_p.add_argument(
        "--package", "--packages", dest="packages", action="append", default=None, metavar="IDS",
        help="Trim only selected package IDs from this repo's release manifest (default all manifest package IDs; non-manifest IDs fail closed). Env: TRIM_PACKAGES.",
    )
    trim_p.add_argument("--owner", default=rs.DEFAULT_OWNER, help="GitHub Packages owner organization slug (default Heretical-Solutions).")
    trim_p.add_argument("--api-base", default=None, help="Optional GitHub REST API base URL (default env PUBLISH_GITHUB_API_BASE, then https://api.github.com).")

    return parser


def main(argv: list[str] | None = None, environ: dict | None = None) -> int:
    parser = _build_cli_parser()
    args = parser.parse_args(argv)
    env_map = os.environ if environ is None else environ

    if args.repo_root:
        root = Path(args.repo_root).resolve()
    else:
        root = Path(__file__).resolve().parents[1]

    try:
        if args.command == "mark":
            return int(run_mark_cli(root, args, env=env_map) or 0)
        if args.command == "trim":
            return int(run_trim_cli(root, args, env=env_map, client=None) or 0)
        parser.error(f"Unsupported command: {args.command!r}")
        return 2
    except (PackagesAuthError, rs.FeedAuthError) as exc_auth:
        clean_msg = rs.redact(str(exc_auth), [env_map.get("GITHUB_TOKEN"), rs.load_token(required=False, environ=env_map)])
        print(f"error: {clean_msg}", file=sys.stderr, flush=True)
        return 3
    except ValueError as exc_value:
        clean_msg = rs.redact(str(exc_value), [env_map.get("GITHUB_TOKEN"), rs.load_token(required=False, environ=env_map)])
        print(f"error: {clean_msg}", file=sys.stderr, flush=True)
        return 2
    except (MaintenanceError, rs.ReleaseError, rc.ChangelogError) as exc_other:
        clean_msg = rs.redact(str(exc_other), [env_map.get("GITHUB_TOKEN"), rs.load_token(required=False, environ=env_map)])
        print(f"error: {clean_msg}", file=sys.stderr, flush=True)
        return 1


if __name__ == "__main__":
    sys.exit(main())
