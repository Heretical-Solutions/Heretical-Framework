#!/usr/bin/env bash
# Create/update a local ignored NuGet credential configuration without storing tokens in Git.
# The PAT is read from stdin; no token is echoed or printed.
set -euo pipefail
ROOT="$(cd -- "$(dirname -- "${BASH_SOURCE[0]}")/.." && pwd -P)"
CONFIG="${1:-$ROOT/artifacts/credentials/github-nuget.config}"
ACCOUNT="${2:-${GITHUB_USERNAME:-}}"
if [[ -z "$ACCOUNT" ]]; then
  printf 'Provide the GitHub account as the second argument or GITHUB_USERNAME\n' >&2
  exit 2
fi
printf 'Paste the GitHub PAT for this local configuration, then press Enter (input is hidden): '
read -rs TOKEN
printf '\n'
[[ -n "$TOKEN" ]] || { printf 'error: empty token\n' >&2; exit 2; }
mkdir -p -- "$(dirname -- "$CONFIG")"
chmod 700 -- "$(dirname -- "$CONFIG")"
python3 -c 'import pathlib,sys,xml.etree.ElementTree as ET; path=pathlib.Path(sys.argv[1]); account=sys.argv[2]; token=sys.stdin.read().strip(); config=ET.Element("configuration"); sources=ET.SubElement(config,"packageSources"); ET.SubElement(sources,"clear"); source=ET.SubElement(sources,"add"); source.set("key","Heretical-Solutions"); source.set("value","https://nuget.pkg.github.com/Heretical-Solutions/index.json"); source.set("protocolVersion","3"); credentials=ET.SubElement(config,"packageSourceCredentials"); group=ET.SubElement(credentials,"Heretical-Solutions"); username=ET.SubElement(group,"add"); username.set("key","Username"); username.set("value",account); password=ET.SubElement(group,"add"); password.set("key","ClearTextPassword"); password.set("value",token); ET.ElementTree(config).write(path,encoding="utf-8",xml_declaration=True); print("Wrote local ignored NuGet config; token is not printed")' "$CONFIG" "$ACCOUNT" <<< "$TOKEN"
chmod 600 -- "$CONFIG"
