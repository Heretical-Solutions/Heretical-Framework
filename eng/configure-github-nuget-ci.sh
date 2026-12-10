#!/usr/bin/env bash
# Generate a temporary ignored NuGet configuration for the authorized CI publish/consumer job.
# dotnet nuget push has no --configfile option. NuGet reads the user config.
# Never prints the token or includes it in a URL.
set -euo pipefail
ROOT="$(cd -- "$(dirname -- "${BASH_SOURCE[0]}")/.." && pwd -P)"
# dotnet nuget push has no --configfile option. NuGet reads the user config.
if [[ -n "${NUGET_CONFIG_FILE:-}" ]]; then
  export CONFIG="$NUGET_CONFIG_FILE"
elif [[ -n "${HOME:-}" && -d "$HOME/.nuget/NuGet" ]]; then
  export CONFIG="$HOME/.nuget/NuGet/NuGet.Config"
elif [[ -n "${HOME:-}" && -d "$HOME/.config/NuGet" ]]; then
  export CONFIG="$HOME/.config/NuGet/NuGet.Config"
else
  export CONFIG="$HOME/.nuget/NuGet/NuGet.Config"
fi
: "${GITHUB_TOKEN:?Provide the protected GitHub Packages PAT as GITHUB_TOKEN}"
: "${GITHUB_ACTOR:?Provide the publishing GitHub account as GITHUB_ACTOR}"
mkdir -p -- "$(dirname -- "$CONFIG")"
chmod 700 -- "$(dirname -- "$CONFIG")"
python3 -c 'import os,pathlib,xml.etree.ElementTree as ET; path=pathlib.Path(os.environ["CONFIG"]); config=ET.Element("configuration"); sources=ET.SubElement(config,"packageSources"); ET.SubElement(sources,"clear"); source=ET.SubElement(sources,"add"); source.set("key","Heretical-Solutions"); source.set("value","https://nuget.pkg.github.com/Heretical-Solutions/index.json"); source.set("protocolVersion","3"); credentials=ET.SubElement(config,"packageSourceCredentials"); group=ET.SubElement(credentials,"Heretical-Solutions"); username=ET.SubElement(group,"add"); username.set("key","Username"); username.set("value",os.environ["GITHUB_ACTOR"]); password=ET.SubElement(group,"add"); password.set("key","ClearTextPassword"); password.set("value",os.environ["GITHUB_TOKEN"]); ET.ElementTree(config).write(path,encoding="utf-8",xml_declaration=True)'
chmod 600 -- "$CONFIG"
