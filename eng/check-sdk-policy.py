#!/usr/bin/env python3
"""Verify the shared SDK selection and current CI image provenance."""
import json
from pathlib import Path
import subprocess
import sys

ROOT = Path(__file__).resolve().parent.parent
sdk = json.loads((ROOT / "global.json").read_text(encoding="utf-8"))["sdk"]
image = json.loads((ROOT / "packaging/ci-image.json").read_text(encoding="utf-8"))
minimum = tuple(map(int, sdk["version"].split(".")))
actual = subprocess.check_output(["dotnet", "--version"], text=True).strip()
actual_tuple = tuple(map(int, actual.split(".")))

if sdk.get("rollForward") != "latestFeature":
    raise SystemExit("global.json must use rollForward:latestFeature for the selected SDK policy")
if actual_tuple < minimum:
    raise SystemExit(f"Selected SDK {actual} is older than the minimum {sdk['version']}")
if actual_tuple[0] < 10:
    raise SystemExit(f"Selected SDK {actual} is too old to build the net10.0 test hosts")

if len(sys.argv) > 1 and sys.argv[1] == "--ci":
    if actual != image["dotnetVersion"]:
        raise SystemExit(
            f"CI SDK {actual} must exactly match the pinned image {image['dotnetVersion']}"
        )
print(
    f"SDK policy verified: minimum {sdk['version']}, rollForward latestFeature; "
    f"selected {actual}; CI image {image['image']}"
)
