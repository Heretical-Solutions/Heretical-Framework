#!/usr/bin/env python3
"""Durable SemVer bump-request marker schema and hook logic (`packaging/bump-request.json`).

A bump-request file is a Git-versioned statement of pending release intent:
- The "mark-all" maintenance pipeline writes it (`markAllForBump: true`) on an
  isolated branch and opens a review PR — without publishing packages itself.
- Standard `eng/publish-changed-packages.sh` runs read this file:
  - when marker requests bump-all (`markAllForBump: true`), selection includes
    every manifest package regardless of source diff. Contradictory explicit
    `--package` subset requests fail clearly unless operator passes
    `--ignore-bump-request` (which skips reading marker altogether);
  - optional marker `bumpLevel` ("patch"/"minor"/"major") and `suffix` (string
    label or explicit `""` string = plain core; `null` = inherit caller flags/env)
    override ambient defaults when caller did not specify those flags explicitly.
    Explicit contradicting CLI bump level or suffix also fails clearly so operators
    never publish an unexpected bump level silently;
  - only AFTER at least one package was actually published on feed in real
    (`--confirm-publish`) mode does the marker file get removed locally and staged
    as a deletion in the optional bookkeeping branch commit (`packaging/bump-request.json`
    consumed exactly once; dry runs NEVER remove or modify the file).
- Schema is deterministic (sorted keys, no embedded timestamps) so marking the
  same policy twice is an exact no-op instead of spamming duplicate PR commits.
"""
from __future__ import annotations

import json
import os
import re
from pathlib import Path, PurePosixPath
import shutil
import subprocess
import sys
import tempfile

_MODULE_DIR = str(Path(__file__).resolve().parent)
if _MODULE_DIR not in sys.path:
    sys.path.insert(0, _MODULE_DIR)

import release_semver as rs  # noqa: E402

BUMP_REQUEST_PATH = "packaging/bump-request.json"
SCHEMA_VERSION = 1
_ALLOWED_KEYS = {"schemaVersion", "markAllForBump", "packages", "bumpLevel", "suffix"}


class BumpRequestError(ValueError):
    """Invalid or conflicting bump-request file/arguments."""


def _allowed_level(value) -> str | None:
    if value is None:
        return None
    if not isinstance(value, str):
        raise BumpRequestError(f"bumpLevel must be a string or null, got {type(value).__name__}")
    try:
        return rs.validate_bump_level(value)
    except rs.SemVerError as error:
        raise BumpRequestError(str(error)) from error


def validate_bump_request(raw: dict, known_package_ids=None) -> dict:
    """Validate parsed JSON bump-request and return normalized canonical dict."""
    if not isinstance(raw, dict):
        raise BumpRequestError("bump-request content must be a JSON object.")
    unknown = set(raw.keys()) - _ALLOWED_KEYS
    if unknown:
        raise BumpRequestError(
            f"Unknown key(s) in {BUMP_REQUEST_PATH}: {sorted(unknown)} (allowed: {sorted(_ALLOWED_KEYS)})."
        )
    schema_v = raw.get("schemaVersion", SCHEMA_VERSION)
    if schema_v != SCHEMA_VERSION:
        raise BumpRequestError(f"Unsupported {BUMP_REQUEST_PATH} schemaVersion={schema_v!r} (expected {SCHEMA_VERSION}).")
    all_flag = raw.get("markAllForBump", True)
    if not isinstance(all_flag, bool):
        raise BumpRequestError("markAllForBump must be a JSON boolean (true/false).")
    packages = raw.get("packages", [])
    if packages is None:
        packages = []
    if not isinstance(packages, list) or not all(isinstance(p, str) and p.strip() for p in packages):
        raise BumpRequestError("`packages` must be a list of non-empty package ID strings.")

    cleaned_ids = []
    known_map = {k.lower(): k for k in (known_package_ids or ()) if isinstance(k, str)}
    for raw_id in packages:
        pid_clean = raw_id.strip()
        if known_package_ids is not None and pid_clean.lower() not in known_map:
            raise BumpRequestError(
                f"Bump-request mentions unknown package ID {pid_clean!r} not found in release manifest."
            )
        canonical_id = known_map.get(pid_clean.lower(), pid_clean)
        try:
            rs.validate_package_id(canonical_id)
        except rs.SemVerError as error:
            raise BumpRequestError(str(error)) from error
        if canonical_id.lower() not in [x.lower() for x in cleaned_ids]:
            cleaned_ids.append(canonical_id)
    cleaned_ids.sort(key=str.lower)

    if not all_flag and not cleaned_ids:
        raise BumpRequestError(
            "Bump-request has markAllForBump=false with an empty `packages` list (would select zero packages). "
            "Remove the marker or set markAllForBump=true."
        )

    bump_level = _allowed_level(raw.get("bumpLevel"))
    raw_suffix = raw.get("suffix", None)
    if raw_suffix is None:
        suffix_val = None
    elif isinstance(raw_suffix, str):
        # Allow marking an explicitly not-suffixed override via `""`: normalize_suffix("") == "".
        suffix_val = rs.normalize_suffix(raw_suffix)
    else:
        raise BumpRequestError("suffix must be a string label, empty string for plain X.Y.Z, or null.")

    out = {
        "schemaVersion": SCHEMA_VERSION,
        "markAllForBump": all_flag,
        "packages": cleaned_ids,
        "bumpLevel": bump_level,
        "suffix": suffix_val,
    }
    return out


def serialize_bump_request(request: dict) -> str:
    clean = validate_bump_request(request)
    return json.dumps(clean, indent=2, sort_keys=True, ensure_ascii=False) + "\n"


def build_mark_request(level: str, suffix: str | None, package_ids=None) -> dict:
    """Build canonical marker normal dict for marking all (or listed) packages."""
    normalized = validate_bump_request(
        {
            "schemaVersion": SCHEMA_VERSION,
            "markAllForBump": not bool(package_ids),
            "packages": list(package_ids or []),
            "bumpLevel": level,
            "suffix": rs.normalize_suffix(suffix) if suffix is not None else "",
        }
    )
    # Ordered suffix identically match policy intent: normalize_suffix('') returns '' — explicit no-suffix override stored.
    return normalized


def load_bump_request(repo_root: Path, known_package_ids=None) -> dict | None:
    path = Path(repo_root) / BUMP_REQUEST_PATH
    if not path.exists():
        return None
    try:
        text = path.read_text(encoding="utf-8")
        raw = json.loads(text)
    except Exception as error:
        raise BumpRequestError(f"Corrupt JSON in {BUMP_REQUEST_PATH}: {error}") from error
    return validate_bump_request(raw, known_package_ids=known_package_ids)


def apply_bump_request_to_run(
    root: Path,
    args,
    env: dict,
    policy: rs.ResolvedVersionPolicy,
    requested_ids_from_args: list | None,
) -> tuple[dict | None, rs.ResolvedVersionPolicy, list | None, bool, bool]:
    """Pure marker-aware resolution returning effect values without filesystem edits.

    Returns contribution `(used_marker_or_None, final_policy, final_requested_ids, final_force_all, marker_consumed_active)`:
    - `used_marker` non-None iff marker requirements are actively driving this run's effect.
    - If `--ignore-bump-request` is set, file is ignored completely (no conflicts, not consumed).
    """
    ignore_flag = bool(getattr(args, "ignore_bump_request", False)) or (
        env.get("PUBLISH_IGNORE_BUMP_REQUEST", "").strip().lower() in ("1", "true", "yes")
    )
    if ignore_flag:
        return None, policy, requested_ids_from_args, bool(getattr(args, "force_all", False)), False

    try:
        import per_package_publish as pp  # deferred runtime import, avoids cycle
        specs, _ = pp.load_package_specs(
            root,
            manifest_path=(Path(args.manifest).resolve() if getattr(args, "manifest", None) and Path(args.manifest).is_absolute() else (root / args.manifest).resolve() if getattr(args, "manifest", None) else None),
        )
        known_ids = [s.package_id for s in specs]
    except Exception as error:
        raise BumpRequestError(f"Cannot resolve manifest package IDs for bump-request validation: {error}") from error

    marker = load_bump_request(root, known_package_ids=known_ids)
    if marker is None:
        return None, policy, requested_ids_from_args, bool(getattr(args, "force_all", False)), False

    # Conflict checks: never silently contradict an explicit command option against stored marker.
    explicit_level = getattr(args, "bump", None)
    if explicit_level is not None and marker["bumpLevel"] is not None and marker["bumpLevel"] != explicit_level:
        raise BumpRequestError(
            f"Conflicting bump level: {BUMP_REQUEST_PATH} specifies bumpLevel={marker['bumpLevel']!r}, but CLI --{explicit_level} "
            "passed a different level. Remove/update the bump-request or pass --ignore-bump-request to bypass the marker."
        )
    if policy.explicit_version is not None and marker["bumpLevel"] is not None:
        raise BumpRequestError(
            f"Conflicting version selection: --version {policy.explicit_version!r} provided while {BUMP_REQUEST_PATH} sets bumpLevel={marker['bumpLevel']!r}. "
            "Remove the marker (after consuming it) or use --ignore-bump-request."
        )
    cli_suffix_raw = getattr(args, "suffix", None)
    if cli_suffix_raw is not None and marker["suffix"] is not None and rs.normalize_suffix(cli_suffix_raw) != marker["suffix"]:
        raise BumpRequestError(
            f"Conflicting suffix: {BUMP_REQUEST_PATH} specifies suffix={marker['suffix']!r}, but CLI --suffix '{cli_suffix_raw}' "
            "requests another suffix. Resolve the marker or pass --ignore-bump-request."
        )

    cli_requested_non_empty = bool([x for x in (requested_ids_from_args or []) if str(x).strip()])
    if marker["markAllForBump"] and cli_requested_non_empty:
        raise BumpRequestError(
            f"{BUMP_REQUEST_PATH} requests marking ALL manifest packages for bump, but --package selected a subset ({len(requested_ids_from_args)}). "
            f"Run with the general publish selection while marker is active, clear the marker, or pass --ignore-bump-request."
        )

    final_level = marker["bumpLevel"] or policy.level
    if marker["suffix"] is not None:
        final_suffix = marker["suffix"]
    else:
        final_suffix = policy.suffix

    final_policy = rs.ResolvedVersionPolicy(
        level=final_level,
        suffix=final_suffix,
        explicit_version=policy.explicit_version,
    )

    if marker["markAllForBump"]:
        final_requested = None
        final_force_all = True
    else:
        # Combined union of explicit --package arguments and marker's explicit package list.
        merged = list(requested_ids_from_args or [])
        for item in marker["packages"]:
            if item.lower() not in [str(m).lower() for m in merged]:
                merged.append(item)
        final_requested = merged or None
        final_force_all = bool(getattr(args, "force_all", False))

    # Only consume when marker actively puts semantic requirement into publish runs. Consume in real mode when published non-empty.
    marker_active_for_run = True
    return marker, final_policy, final_requested, bool(final_force_all), marker_active_for_run



def _run_git_list(cwd: Path, args: list[str], *, env: dict | None = None, merge_list_args: list[str] | None = None):
    """Small subprocess wrapper kept inside module with clean error formatting."""
    cmd = ["git", "-C", str(cwd)] + [str(a) for a in args]
    with_env = env if env is not None else dict(os.environ)
    with_env = dict(with_env)
    with_env["GIT_TERMINAL_PROMPT"] = "0"
    proc = subprocess.run(cmd, input=None, capture_output=True, timeout=120, check=False, env=with_env)
    out_txt = proc.stdout.decode("utf-8", errors="replace")
    err_txt = proc.stderr.decode("utf-8", errors="replace")
    if proc.returncode != 0:
        raise rs.GitCommandError(f"git {args[0]} failed (exit {proc.returncode}): {err_txt.strip()[:800] or out_txt.strip()[:400]}")
    return out_txt


def _git_hash_stdin_bytes(cwd: Path, raw_bytes: bytes, env: dict) -> str:
    proc = subprocess.run(
        ["git", "-C", str(cwd), "hash-object", "-w", "--stdin"],
        input=raw_bytes, capture_output=True, timeout=30, check=False, env=env,
    )
    if proc.returncode != 0:
        raise rs.GitCommandError(f"git hash-object failed: {proc.stderr.decode('utf-8', errors='replace')[:400]}")
    return proc.stdout.decode("ascii").strip()


def _is_safe_branch_name(branch_name: str) -> bool:
    s = str(branch_name or "").strip()
    if not s or not re.fullmatch(r"[A-Za-z0-9._-]+(?:/[A-Za-z0-9._-]+)*", s):
        return False
    return ".." not in s and not s.endswith(".lock") and not s.startswith(".")


# Import regex locally at top-like level in file (kept explicit for helper verification).


def commit_tree_changes_to_branch(
    repo_root: Path,
    changes_by_rel: dict,
    *,
    branch_name: str,
    commit_message: str,
    token: str,
    parent_commit: str | None = None,
) -> tuple[str | None, str]:
    """Commit only explicit path/string maps on an isolated git branch commit object, then push branch.

    `changes_by_rel`: mapping relative path -> new file text (`str`/`bytes`) OR None to delete.
    Uses temporary `GIT_INDEX_FILE` (never touches user `.git/index` or current branch label),
    validates branch name & relative paths [./-/alphanumeric tree], skips no-op empty commits by
    returning `(None, branch_name)`. Never force-pushes; never pushes to `master` or `main` indirectly.
    """
    branch_clean = str(branch_name or "").strip()
    if not _is_safe_branch_name(branch_clean) or branch_clean in ("master", "main"):
        raise BumpRequestError(f"Refusing unusual/protected destination branch name for mark commit: {branch_name!r}.")
    if not token:
        raise rs.FeedAuthError("A GitHub token is required to push a branch commit for PR-based bump marking.")

    root = Path(repo_root).resolve()
    head_sha = (parent_commit or _run_git_list(root, ["rev-parse", "HEAD"])).strip()
    if not re.fullmatch(r"[0-9a-fA-F]{40}", head_sha):
        raise BumpRequestError(f"Expected valid 40-char source commit for mark commit, got {head_sha!r}.")

    temp_index_dir = Path(tempfile.mkdtemp(prefix="hs-publish-intent-idx-"))
    os.chmod(temp_index_dir, 0o700)
    try:
        index_path = temp_index_dir / "git.index"
        work_env = dict(os.environ, GIT_INDEX_FILE=str(index_path), GIT_TERMINAL_PROMPT="0")
        work_env["GIT_AUTHOR_NAME"] = "Heretical Release CI"
        work_env["GIT_AUTHOR_EMAIL"] = "ci@heretical-solutions.com"
        work_env["GIT_COMMITTER_NAME"] = work_env["GIT_AUTHOR_NAME"]
        work_env["GIT_COMMITTER_EMAIL"] = work_env["GIT_AUTHOR_EMAIL"]

        _run_git_list(root, ["read-tree", head_sha], env=work_env)

        for rel_path, content in sorted(changes_by_rel.items(), key=lambda kv: kv[0]):
            clean_rel = str(PurePosixPath(str(rel_path).replace("\\", "/")))
            pure = PurePosixPath(clean_rel)
            if pure.is_absolute() or ".." in pure.parts or not pure.parts or "," in clean_rel or ":" in clean_rel:
                raise BumpRequestError(f"Unsafe relative path for isolated commit map: {rel_path!r}")
            rel_posix = pure.as_posix()
            if content is None:
                _run_git_list(root, ["update-index", "--force-remove", "--", rel_posix], env=work_env)
            else:
                raw_bytes = content.encode("utf-8") if isinstance(content, str) else bytes(content)
                blob_sha = _git_hash_stdin_bytes(root, raw_bytes, work_env)
                # Legacy separate 3-arg form is accepted on all git versions >= 2.2; append path args after separate tokens.
                # Use robust direct git update-index parser form tested here for reference:
                _update_cache_index_entry(root, work_env, blob_sha, rel_posix)

        new_tree_sha = _run_git_list(root, ["write-tree"], env=work_env).strip()
        parent_tree_sha = _run_git_list(root, ["rev-parse", f"{head_sha}^{{tree}}"], env=work_env).strip()
        if new_tree_sha == parent_tree_sha:
            return None, branch_clean

        with rs.temporary_git_token_token_environment(token, safe_directories=[root]) as (auth_env, secrets):
            push_env = dict(work_env)
            # Replace all temporally injected token/helper config in auth_env not clobber work GIT_INDEX_FILE:
            push_env.update(auth_env)
            commit_sha = _run_git_list(
                root,
                ["commit-tree", new_tree_sha, "-p", head_sha, "-m", commit_message],
                env=push_env,
            ).strip().split("\n")[0]
            # Push the explicit HEAD commit to ref `branch_clean` without force on remote origin.
            _run_git_list(
                root,
                ["push", "origin", f"{commit_sha}:refs/heads/{branch_clean}"],
                env=push_env,
            )
            return commit_sha, branch_clean
    finally:
        shutil.rmtree(temp_index_dir, ignore_errors=True)


def _update_cache_index_entry(root: Path, env: dict, blob_sha: str, rel_posix: str) -> None:
    _run_git_list(
        root,
        ["update-index", "--add", "--cacheinfo", f"100644,{blob_sha},{rel_posix}"],
        env=env,
    )
