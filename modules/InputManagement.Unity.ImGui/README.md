# InputManagement.Unity.ImGui — UPM adapter module (Unity 7 CoreCLR profile)

Port of the `Input managementV2.UI` Dear ImGui debug UI into a Git-installable UPM
**source** package, in the standard module layout:

```text
modules/InputManagement.Unity.ImGui/
├── migration.json                 # provenance: source pin, hashes, authored files
├── README.md                      # this file
└── src/
    └── com.hereticalsolutions.inputmanagement.unity.imgui/   # the actual UPM package root
        ├── package.json
        ├── LICENSE.md, README.md
        ├── Runtime.meta
        └── Runtime/
            ├── Heretical.InputManagement.Unity.ImGui.CoreCLR.asmdef
            ├── Debug.meta                       # pinned source folder GUID retained
            └── Debug/                           # the ported debug UI (pinned GUIDs)
                ├── InputDebugOverlay.cs
                ├── InputDebugWindow.cs
                ├── InputDebugWindow_BindingEditor.cs
                ├── InputDebugWindow_Outputs.cs
                └── InputDebugWindow_Playground.cs
```

The UPM package root is the nested folder containing `package.json` — NOT the module
folder — so module documentation and provenance never mix into the published package
payload. The `Runtime/Debug/` subfolder mirrors the source folder's own `Debug/` layout,
the same mirroring the landed sibling `modules/InputManagement.Unity` applies to its
`Backend/`/`Host/` subfolders.

## Distribution model (Option C: project-level NuGet first, then UPM adapter)

The agnostic Input Management core is NOT vendored and NOT a NuGet-backed UPM dependency.
The consuming project installs the framework NuGet packages at the project level first
(native MSBuild NuGet), then this adapter:

- `HereticalSolutions.InputManagement.Interfaces` `0.1.0-alpha.1`
- `HereticalSolutions.InputManagement` `0.1.0-alpha.1`
- `HereticalSolutions.DearImGui` `0.1.0-alpha.1` (with the `ImGui.NET` `1.91.6.1` closure)
  — arrives through the co-install adapter below

This package declares two co-install UPM dependencies —
`com.hereticalsolutions.dearimgui.unity.coreclr` (the Dear ImGui adapter;
`AImGuiScreenspaceOverlayRenderer` / `IImGuiWindowDrawable` / `EImGuiRenderMode`) and
`com.hereticalsolutions.inputmanagement.unity.coreclr` (the sibling Input Management
adapter; `InputManagerHost`) — because the single runtime asmdef references both
assemblies. The asmdef `precompiledReferences` (bare `.dll` names) resolve against the
project-provided DLLs via the generated ReferencePath bridge
(`eng/unity-nuget-reference-path.py`; `docs/migration/upm-distribution.md` §9). No
NuGetForUnity TFM trimming, no runtime downloads, no vendored DLLs (owner rule
2026-12-12, D-105).

## Provenance

- Source: `Assets/Scripts/Framework/Input managementV2.UI/` at pin
  `e095e8099479b0028f83e968934f43380af4cd0d` (read-only). The five `.cs` files land
  transformed (generation-suffix namespace/class/file strip; `InputManagerV2` →
  `InputManager`; a DTO namespace retarget; consumer-facing string/doc cleanup — all
  recorded in `migration.json`); the five `.cs.meta` files and the `Debug/` folder
  sidecar retain their pinned Unity-generated GUIDs byte-identically. Authored files use
  deterministic path-based GUIDs from the projection tool's scheme
  (`eng/pack-unity-dependencies.py`); all GUIDs were verified unique across the product.
  See `docs/migration/modules/inputmanagement-unity-imgui.md`.
- The source folder carries **no asmdef** at the pin (its code compiled into the discarded
  `Framework.asmdef` Core umbrella — the same situation as the landed sibling
  `modules/InputManagement.Unity`); the CoreCLR asmdef is authored fresh. The umbrella's
  GUID is never reused.
- The source `PROGRESS.md` is a process document and is excluded.
- `Input managementV2.Unity` (the sibling Input Management adapter) landed as
  `modules/InputManagement.Unity` and is consumed here as a co-install UPM dependency;
  `InputManagement`/`InputManagement.Interfaces` landed as `modules/InputManagement` /
  `modules/InputManagement.Interfaces` and are consumed as project-level NuGet packages.
  This module supersedes the family's UI exclusion note (see the dossier).

## Build/test boundary

This module has **no** dotnet project, NuGet package, or CI verification step in this
landing (it is a UPM source package, like the landed adapters). Its local validation is
packaging structure, GUID uniqueness, provenance hashes
(`eng/import-module.py --verify`), and the Option-C bridge consistency with the landed
adapters. Unity-side verification (compile, debug-window smoke test with a real/virtual
gamepad, consumer install) is a pending owner action. Do not install a legacy Mono
`.unity` profile alongside this CoreCLR profile — they expose duplicate public types
(none is authored in this phase).
