# AssetPipeline.Unity — UPM adapter module (Unity 7 CoreCLR profile)

Port of the engine-boundary asset pipeline runtime adapter (`AssetPipelineV3.Unity`)
into a Git-installable UPM **source** package, in the standard module layout:

```text
modules/AssetPipeline.Unity/
├── migration.json                 # provenance: source pin, hashes, authored files
├── README.md                      # this file
└── src/
    └── com.hereticalsolutions.assetpipeline.unity.coreclr/   # the actual UPM package root
        ├── package.json
        ├── LICENSE.md, README.md
        ├── Runtime/               # asmdef + the 6 ported adapter sources (retained GUIDs)
        ├── Tests/PlayMode/        # the sibling fixture + test asmdef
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
- `HereticalSolutions.AssetPipeline.Runtime` `0.1.0-alpha.1`
- `HereticalSolutions.AssetPipeline.Processing` `0.1.0-alpha.1`

The asmdef `precompiledReferences` (bare `.dll` names) resolve against the
project-provided DLLs via the generated ReferencePath bridge
(`eng/unity-nuget-reference-path.py`; `docs/migration/upm-distribution.md` §9). No
NuGetForUnity TFM trimming, no runtime downloads, no vendored DLLs (owner rule
2026-12-12, D-105).

## Provenance

- Source: `Assets/Scripts/Framework/AssetPipelineV3.Unity/` (+ the sibling
  `AssetPipelineV3.Tests.PlayMode/` fixture, per the family's recorded ownership of
  its Unity test folders) at pin
  `e095e8099479b0028f83e968934f43380af4cd0d` (read-only). 7 `.cs` files land; all
  carry the documented D-015 namespace strip + generation-token cleanup (recorded
  with per-file hashes in `migration.json`). Imported `.meta` files retain their
  pinned Unity-generated GUIDs; authored files use deterministic path-based GUIDs
  from the projection tool's scheme (`eng/pack-unity-dependencies.py`); all GUIDs
  were verified unique across the product.
- Naming: the batch-10 assignment proposed `modules/AssetPipelineV3.Unity/`; the
  module landed as `modules/AssetPipeline.Unity/` per D-015 and the landed
  `AssetPipeline.Runtime` precedent (same correction recorded there).
- Deferred seams: none — the adapter's four dependency families all landed in
  batch 8/9. See `docs/migration/modules/assetpipeline-unity.md`.

## Build/test boundary

This module has **no** dotnet project, NuGet package, or CI verification step in
this landing (it is a UPM source package, like Math.Unity/Logging.Unity/FSM.Unity/
WorldStreaming.Unity/Physics.Jolt.Unity). Its local validation is packaging
structure, GUID uniqueness, provenance hashes (`eng/import-module.py --verify`), and
the Option-C bridge consistency with the landed adapters. Unity-side verification
(compile, PlayMode run, consumer install) is a pending owner action. Do not install
a legacy Mono `.unity` profile alongside this CoreCLR profile — they expose
duplicate public types (none is authored in this phase).