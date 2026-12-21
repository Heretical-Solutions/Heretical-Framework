# IKV2.Unity — UPM adapter module (Unity 7 CoreCLR profile)

Port of the engine-boundary inverse kinematics adapter (`IKV2.Unity`) into a
Git-installable UPM **source** package, in the standard module layout:

```text
modules/IKV2.Unity/
├── migration.json                 # provenance: source pin, hashes, authored files
├── README.md                      # this file
└── src/
    └── com.hereticalsolutions.ik.unity.coreclr/   # the actual UPM package root
        ├── package.json
        ├── LICENSE.md, README.md
        ├── Runtime/               # asmdef + 8 ported adapter sources (retained GUIDs)
        │                          #   + the authored TwoBoneSolverComponent (2026-12-20 extension)
        ├── Editor/                # editor asmdef + the 2 ported editor tools (retained GUIDs)
        └── (folder .meta files)
```

The UPM package root is the nested folder containing `package.json` — NOT the module folder —
so module documentation and provenance never mix into the published package payload.

## Distribution model (Option C: project-level NuGet first, then UPM adapter)

The agnostic core is NOT vendored and NOT a UPM dependency. The consuming project installs the
framework NuGet packages at the project level first (native MSBuild NuGet), then this adapter:

- `HereticalSolutions.IK.Interfaces` `0.1.0-alpha.1`
- `HereticalSolutions.IK` `0.1.0-alpha.1`
- `HereticalSolutions.Math` `0.1.0-alpha.1`
- `HereticalSolutions.Synchronization.Interfaces` `0.1.0-alpha.1`

The asmdef `precompiledReferences` (bare `.dll` names) resolve against the project-provided
DLLs via the generated ReferencePath bridge (`eng/unity-nuget-reference-path.py`;
`docs/migration/upm-distribution.md` §9). No NuGetForUnity TFM trimming, no runtime downloads,
no vendored DLLs (owner rule 2026-12-12, D-105). One UPM co-install dependency is declared:
`com.hereticalsolutions.math.unity.coreclr` (the Unity <-> System.Numerics conversions).

## Provenance

- Source: `Assets/Scripts/Framework/IKV2.Unity/` at pin
  `e095e8099479b0028f83e968934f43380af4cd0d` (read-only). 10 `.cs` files land; all carry the
  documented D-015 `IK.V2` -> `IK` namespace/menu strip, `AIKSolverComponent.cs` and
  `EIKDriveMode.cs` additionally carry the `Synchronization.V2` -> `Synchronization`
  strip/cref rewrite, and the editor tools carry consumer-facing doc rewrites (recorded with
  per-file hashes in `migration.json`). Imported `.meta` files retain their pinned
  Unity-generated GUIDs; authored files use deterministic path-based GUIDs from the
  projection tool's scheme (`eng/pack-unity-dependencies.py`); all GUIDs were verified unique
  across the product and the source pin.
- Naming: the module directory keeps the source folder name (`IKV2.Unity`) for provenance
  clarity; every product identifier (package id, assembly, namespace) removes the generation
  suffix per D-015 and the landed `FSM.Unity` precedent (`FSMV2.Unity` -> `com.hereticalsolutions.fsm.unity.coreclr`).
- Deferred seams: `IKV2.Tests/UnityIntegrationTests.cs` stays deferred (out of this batch's
  scope declaration); the source `IKV2.Unity.asmdef` / `Editor/IKV2.Unity.Editor.asmdef` and
  the folder sidecar metas are excluded — the CoreCLR asmdefs are authored fresh per D-095.
  See `docs/migration/modules/ikv2-unity.md`.
- Additive extension (owner-approved 2026-12-20): `Runtime/TwoBoneSolverComponent.cs` is
  **authored fresh** (not ported — the pin's `IKV2.Unity` folder carries no TwoBone component)
  and wraps the landed engine-independent `HereticalSolutions.IK.TwoBoneSolver`, mirroring the
  landed thin solver-component pattern. No asmdef change (the runtime asmdef already references
  `HereticalSolutions.IK.dll`). Recorded in `migration.json`
  (`additiveSolverComponentExtension`) and the dossier.

## Build/test boundary

This module has **no** dotnet project, NuGet package, or CI verification step in this landing
(it is a UPM source package, like the landed Math/Logging/FSM/WorldStreaming/Physics.Jolt
adapters). Its local validation is packaging structure, GUID uniqueness, provenance hashes
(`eng/import-module.py --verify`), and the Option-C bridge consistency with the landed
adapters. Unity-side verification (compile, EditMode run, consumer install) is a pending owner
action. Do not install a legacy Mono `.unity` profile alongside this CoreCLR profile — they
would expose duplicate public types (none is authored in this phase).
