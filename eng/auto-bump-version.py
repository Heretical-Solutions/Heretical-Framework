#!/usr/bin/env python3
"""Preview a SemVer version string from the repository's current manifest/summary version.

Pure preview: never writes source files, never runs `git commit`/`git tag`/`git push`.
Flags: default patch (`--patch`), `--minor`, `--major`, `--suffix LABEL`, `--version X.Y.Z`.
"""
from pathlib import Path
import json
import sys

sys.dont_write_bytecode = True
ROOT = Path(__file__).resolve().parents[1]
sys.path.insert(0, str(Path(__file__).resolve().parent))
import release_semver as rs


def main() -> int:
    import argparse
    parser = argparse.ArgumentParser()
    rs.add_semver_policy_arguments(parser)
    parser.add_argument("--if-changed", action="store_true", help="Kept for compatibility; remains a pure stdout preview.")
    args = parser.parse_args()
    policy = rs.resolve_version_policy(args)
    manifest = json.loads((ROOT / "packaging/release-manifest.json").read_text(encoding="utf-8"))
    base = manifest.get("version", "0.1.0")
    out = policy.explicit_version or rs.bump_semver(base, policy.level, policy.suffix)
    print(out)
    return 0


if __name__ == "__main__":
    sys.exit(main())
