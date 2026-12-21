# MSDF.Unity.ImGui — UPM adapter module (Unity 7 CoreCLR profile)

Port of the `MSDFV2.Unity.ImGui` Dear ImGui inspector adapter into a Git-installable
UPM **source** package, in the standard module layout:

```text
modules/MSDF.Unity.ImGui/
├── migration.json                 # provenance: source pin, hashes, authored files
├── README.md                      # this file
└── src/
    └── com.hereticalsolutions.msdf.unity.imgui/   # the actual UPM package root
        ├── package.json
        ├── LICENSE.md, README.md
        ├── Runtime.meta
        ├── Runtime/               # asmdef + the ported inspector content (pinned GUID)
        │   ├── MSDFAtlasInspectorContent.cs
        │   └── Heretical.MSDF.Unity.ImGui.CoreCLR.asmdef
        ├── Editor.meta            # pinned folder GUID retained
        └── Editor/                # asmdef + the ported editor window (pinned GUID)
            ├── MSDFAtlasInspectorWindow.cs
            └── Heretical.MSDF.Unity.ImGui.Editor.CoreCLR.asmdef
```

The UPM package root is the nested folder containing `package.json` — NOT the module
folder — so module documentation and provenance never mix into the published package
payload.

## Distribution model (Option C: project-level NuGet first, then UPM adapter)

The agnostic MSDF core is NOT vendored and NOT a NuGet-backed UPM dependency. The
consuming project installs the framework NuGet packages at the project level first
(native MSBuild NuGet), then this adapter:

- `HereticalSolutions.MSDF.Interfaces` `0.1.0-alpha.1`
- `HereticalSolutions.MSDF` `0.1.0-alpha.1`
- `ImGui.NET` (via the `HereticalSolutions.DearImGui` closure the co-install adapter
  brings in)

This package declares two co-install UPM dependencies —
`com.hereticalsolutions.msdf.unity.coreclr` (the sibling MSDF adapter; `MSDFFontAsset`)
and `com.hereticalsolutions.dearimgui.unity.coreclr` (the Dear ImGui adapter;
`IImGuiDrawable` / `AImGuiSDLEditorWindow`) — because both asmdefs reference their
assemblies. The asmdef `precompiledReferences` (bare `.dll` names) resolve against the
project-provided DLLs via the generated ReferencePath bridge
(`eng/unity-nuget-reference-path.py`; `docs/migration/upm-distribution.md` §9). No
NuGetForUnity TFM trimming, no runtime downloads, no vendored DLLs (owner rule
2026-12-12, D-105).

## Provenance

- Source: `Assets/Scripts/Framework/MSDFV2.Unity.ImGui/` at pin
  `e095e8099479b0028f83e968934f43380af4cd0d` (read-only). The two `.cs` files land
  transformed (generation-suffix namespace strip; menu-path strip; two namespace
  retargets — all recorded in `migration.json`); the two `.cs.meta` files and the
  `Editor.meta` folder sidecar retain their pinned Unity-generated GUIDs
  byte-identically. Authored files use deterministic path-based GUIDs from the
  projection tool's scheme (`eng/pack-unity-dependencies.py`); all GUIDs were verified
  unique across the product. See `docs/migration/modules/msdfv2-unity-imgui.md`.
- The source `MSDFV2.Unity.ImGui.asmdef` and `Editor/MSDFV2.Unity.ImGui.Editor.asmdef`
  are excluded (their references name the source project's assemblies, including two
  GUID references resolved in the dossier: the DearImGui editor asmdef and the legacy
  `Framework.asmdef` umbrella; the CoreCLR asmdefs are authored fresh). The excluded
  asmdefs' GUIDs are never reused.
- `MSDFV2.Unity` (the sibling MSDF adapter) landed as `modules/MSDF.Unity` (batch 10)
  and is consumed here as a co-install UPM dependency; `MSDFV2`/`MSDFV2.Interfaces`
  landed as `modules/MSDF` / `modules/MSDF.Interfaces` (batch 9) and are consumed as
  project-level NuGet packages.

## Build/test boundary

This module has **no** dotnet project, NuGet package, or CI verification step in this
landing (it is a UPM source package, like the landed adapters). Its local validation is
packaging structure, GUID uniqueness, provenance hashes
(`eng/import-module.py --verify`), and the Option-C bridge consistency with the landed
adapters. Unity-side verification (compile, inspector-window smoke test, consumer
install) is a pending owner action. Do not install a legacy Mono `.unity` profile
alongside this CoreCLR profile — they expose duplicate public types (none is authored
in this phase).
