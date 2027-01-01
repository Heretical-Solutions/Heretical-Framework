#!/usr/bin/env bash
# Write an isolated NuGet.Config inside this checkout's gitignored
# `artifacts/credentials/` directory (directory mode 0700, file mode 0600).
#
# Never writes `<ClearTextPassword>` into `$HOME/.nuget/NuGet.Config` (which many
# CI volume mounts persist between jobs). Atomic writes use 0600 temp files inside
# a 0700 directory; XML is built via an XML parser so values are XML-escaped.
# Consume via `-p:RestoreConfigFile=<path>` (dotnet restore / dotnet pack) and
# `--configfile <path>` (dotnet nuget push).
set -euo pipefail
export PYTHONDONTWRITEBYTECODE=1

ROOT="$(cd -- "$(dirname -- "${BASH_SOURCE[0]}")/.." && pwd -P)"

python3 -B - "$ROOT" <<'PY'
import os
from pathlib import Path
import sys
import xml.etree.ElementTree as ET

root = Path(sys.argv[1]).resolve()
sys.path.insert(0, str(root / "eng"))
import release_semver as rs

token = os.environ.get("GITHUB_TOKEN") or os.environ.get("GH_PACKAGES_PAT")
token = token.strip("\r\n") if token else None
if not token or any(ch.isspace() for ch in token):
    raise SystemExit("error: GITHUB_TOKEN (or GH_PACKAGES_PAT) is empty, unset, or contains whitespace")

username = os.environ.get("GITHUB_ACTOR") or "heretical-ci"
if not username or any(ch.isspace() for ch in username):
    raise SystemExit("error: GITHUB_ACTOR is missing or contains whitespace")

repo_xml = None
source_url = rs.DEFAULT_NUGET_FEED
for candidate in ("NuGet.config", "NuGet.Config", "nuget.config"):
    cfg_path = root / candidate
    if cfg_path.is_file():
        repo_xml = cfg_path.read_text(encoding="utf-8")
        try:
            doc = ET.fromstring(repo_xml)
            for elem in doc.iter():
                if isinstance(elem.tag, str) and elem.tag.rsplit("}", 1)[-1] == "add":
                    value = elem.attrib.get("value", "")
                    if "nuget.pkg.github.com" in value:
                        source_url = value
                        break
        except ET.ParseError as error:
            raise SystemExit(f"error: repository config {cfg_path} is not valid XML: {error}")
        break

if not source_url.endswith("index.json"):
    source_url = source_url.rstrip("/")

config_bytes = rs._compose_nuget_config(
    repo_config_xml=repo_xml,
    source_url=source_url,
    token=token,
    username=username,
)

cred_dir = root / "artifacts" / "credentials"
cred_dir.mkdir(parents=True, exist_ok=True)
os.chmod(cred_dir, 0o700)
destination = cred_dir / "nuget.config"
rs.atomic_write_text(destination, config_bytes.decode("utf-8"))
os.chmod(destination, 0o600)
print(f"private CI NuGet.Config written to {destination} (dir mode 0700, file mode 0600); ~/.nuget unchanged")
PY
