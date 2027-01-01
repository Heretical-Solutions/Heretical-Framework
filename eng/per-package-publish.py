#!/usr/bin/env python3
"""Compatibility entry point delegating to unified per_package_publish.py (safe dry-run default)."""
from pathlib import Path
import sys

sys.dont_write_bytecode = True
ROOT = Path(__file__).resolve().parents[1]
sys.path.insert(0, str(ROOT / "eng"))
import per_package_publish as canonical

if __name__ == "__main__":
    print("note: delegating to eng/per_package_publish.py (SemVer + description-diff changelog rules).", file=sys.stderr, flush=True)
    raise SystemExit(canonical.main(sys.argv[1:]))
