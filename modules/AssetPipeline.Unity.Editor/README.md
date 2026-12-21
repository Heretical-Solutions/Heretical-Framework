# AssetPipeline.Unity.Editor — UPM adapter module (Unity 7 CoreCLR profile)

Port of the engine-boundary asset pipeline editor tooling
(`AssetPipelineV3.Unity.Editor`) into a Git-installable UPM **source** package, in
the standard module layout:

```text
modules/AssetPipeline.Unity.Editor/
├── migration.json                 # provenance: source pin, hashes, authored files
├── README.md                      # this file
└── src/
    └── com.hereticalsolutions.assetpipeline.unity.editor/   # the actual UPM package root
        ├── package.json
        ├── LICENSE.md, README.md
        ├── Editor/                # asmdef + the 21 ported editor sources (retained GUIDs)
        ├── Tests/EditMode/        # the 5 Unity-editor fixtures + test asmdef
        └── (folder .meta files)
```

The UPM package root is the nested folder containing `package.json` — NOT the module
folder — so module documentation and provenance never mix into the published package
payload.

## Distribution model (Option C: project-level NuGet first, then UPM adapter)

The agnostic core is NOT vendored and NOT a UPM dependency. The consuming project
installs the framework NuGet packages at the project level first (native MSBuild
NuGet), then this adapter:

- `HereticalSolutions.AssetPipeline.Interfaces` `0.1.0-alpha.1`
- `HereticalSolutions.AssetPipeline.Archives` `0.1.0-alpha.1`
- `HereticalSolutions.AssetPipeline.Tracking` `0.1.0-alpha.1`
- `HereticalSolutions.AssetPipeline.Processing` `0.1.0-alpha.1`
- `HereticalSolutions.AssetPipeline.Baking` `0.1.0-alpha.1`

No UPM co-install dependency: the editor body references no type from the runtime
adapter (`com.hereticalsolutions.assetpipeline.unity.coreclr`) — the source asmdef's
`AssetPipelineV3.Unity` reference has zero body references (declare-what-you-use,
D-005). The asmdef `precompiledReferences` (bare `.dll` names) resolve against the
project-provided DLLs via the generated ReferencePath bridge
(`eng/unity-nuget-reference-path.py`; `docs/migration/upm-distribution.md` §9). No
vendored DLLs (owner rule 2026-12-12, D-105).

## Provenance

- Source: `Assets/Scripts/Framework/AssetPipelineV3.Unity.Editor/` (+ the five
  Unity-editor EditMode fixtures from the family's `AssetPipelineV3.Tests/` folder,
  per the family's recorded ownership of its Unity test folders) at pin
  `e095e8099479b0028f83e968934f43380af4cd0d` (read-only). 26 `.cs` files land; all
  carry the documented D-015 namespace strip, the `AssetPipelineV3Settings` →
  `AssetPipelineSettings` / `AssetPipelineV3SettingsProvider` →
  `AssetPipelineSettingsProvider` type+file renames, and the generation-token
  cleanup (menu paths, settings page, window titles, log tags, file/cache/stash
  names; recorded with per-file hashes in `migration.json`). Imported `.meta` files
  retain their pinned Unity-generated GUIDs (renamed alongside the two renamed
  source files); authored files use deterministic path-based GUIDs from the
  projection tool's scheme (`eng/pack-unity-dependencies.py`); all GUIDs were
  verified unique across the product.
- Naming: the batch-10 assignment proposed `modules/AssetPipelineV3.Unity.Editor/`;
  the module landed as `modules/AssetPipeline.Unity.Editor/` per D-015 and the
  landed `AssetPipeline.Runtime` precedent.
- Deferred seams: none — all six dependency families landed in batch 8/9. See
  `docs/migration/modules/assetpipeline-unity-editor.md`.

## Build/test boundary

This module has **no** dotnet project, NuGet package, or CI verification step in
this landing (it is a UPM source package, like Math.Unity/Logging.Unity/FSM.Unity/
WorldStreaming.Unity/WorldStreaming.Unity.Editor/Physics.Jolt.Unity). Its local
validation is packaging structure, GUID uniqueness, provenance hashes
(`eng/import-module.py --verify`), and the Option-C bridge consistency with the
landed adapters. Unity-side verification (compile, EditMode run, menu/settings/
windows smoke, build-hook behavior, consumer install) is a pending owner action. Do
not install a legacy Mono `.unity` profile alongside this CoreCLR profile — they
expose duplicate public types (none is authored in this phase).