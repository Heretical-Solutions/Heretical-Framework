# Animation.Unity — UPM adapter module (Unity 7 CoreCLR profile)

Port of the engine-boundary animation bridges (`Animation.Unity`) into a
Git-installable UPM **source** package, in the standard module layout:

```text
modules/Animation.Unity/
├── migration.json                 # provenance: source pin, hashes, authored files
├── README.md                      # this file
└── src/
    └── com.hereticalsolutions.animation.unity.coreclr/   # the actual UPM package root
        ├── package.json
        ├── LICENSE.md, README.md
        ├── Runtime/               # asmdef + the 3 ported runtime sources (retained GUIDs)
        ├── Editor/                # editor asmdef + the 5 ported editor sources (retained GUIDs)
        └── (folder .meta files)
```

The UPM package root is the nested folder containing `package.json` — NOT the module folder —
so module documentation and provenance never mix into the published package payload.

## Distribution model (Option C: project-level NuGet first, then UPM adapter)

The agnostic cores are NOT vendored and NOT UPM dependencies. The consuming project installs the
framework NuGet packages at the project level first (native MSBuild NuGet), then this adapter:

- `HereticalSolutions.Animation.Interfaces` `0.1.0-alpha.1`
- `HereticalSolutions.Animation` `0.1.0-alpha.1`
- `HereticalSolutions.Math` `0.1.0-alpha.1`

The asmdef `precompiledReferences` (bare `.dll` names) resolve against the project-provided
DLLs via the generated ReferencePath bridge (`eng/unity-nuget-reference-path.py`;
`docs/migration/upm-distribution.md` §9). No NuGetForUnity TFM trimming, no runtime downloads,
no vendored DLLs (owner rule 2026-12-12, D-105). One UPM co-install dependency is declared:
`com.hereticalsolutions.math.unity.coreclr` (the Unity <-> System.Numerics conversions). Both
authored asmdefs additionally reference `Heretical.Math.Unity.CoreCLR` + `Unity.Mathematics`
per the D-111 extension-group completeness rule (the Splines.Unity #241 lesson): the
shared-namespace `UnityConversions` + `MathematicsConversions` group's binding closure spans
`HereticalSolutions.Math.dll` (enforced — control-compile CS0012) and the Unity.Mathematics
types (provided by the Unity 7 engine's `MathematicsModule`; the reference is carried for the
source-asmdef lineage and sibling-shape parity).

## Provenance

- Source: `Assets/Scripts/Framework/Animation.Unity/` at pin
  `e095e8099479b0028f83e968934f43380af4cd0d` (read-only). 8 of the 10 `.cs` files land
  (3 runtime + 5 editor) with the recorded D-049 doc rewrites and per-file hashes in
  `migration.json`; the two empty placeholder namespace files
  (`AnimationUnityPlaceholder.cs`, `AnimationUnityEditorPlaceholder.cs`) are dropped — no
  public API, and their "implementations land in later stages" comments are migration-stage
  text that is stale once the implementations land (sibling adapters port none). The 8
  ported `.cs.meta` files retain their pinned Unity-generated GUIDs byte-identical; authored
  files use deterministic path-based GUIDs from the projection tool's scheme
  (`eng/pack-unity-dependencies.py`); all GUIDs verified unique across the product and the
  source pin.
- Naming: the source family is unversioned (`Animation.Unity`; zero `V[0-9]` token residue at
  the pin, verified by token-level scan), so no generation-token strip applies (D-015 is a
  no-op here): package id `com.hereticalsolutions.animation.unity.coreclr`, assemblies
  `Heretical.Animation.Unity.CoreCLR` / `Heretical.Animation.Unity.Editor.CoreCLR` (the
  sibling `.CoreCLR` suffix convention), namespaces `HereticalSolutions.Animation.Unity` /
  `HereticalSolutions.Animation.Unity.EditorTools`.
- Deferred seams: the source `Animation.Unity.asmdef` / `Editor/Animation.Unity.Editor.asmdef`
  and the folder sidecar metas are excluded — the CoreCLR asmdefs are authored fresh per
  D-095. The `Animation.Tests` UNITY_EDITOR-guarded UnityBridges fixtures (which pin
  `AnimationCurveInterop`, `AnimationClipAssetWriter`, `AnimationModeSampler`, and
  `PlayableGraphSampler`) stay unlanded — a candidate follow-up now that their subjects
  exist. See `docs/migration/modules/animation-unity.md`.

## Build/test boundary

This module has **no** dotnet project, NuGet package, or CI verification step in this landing
(it is a UPM source package, like the landed Math/Logging/FSM/WorldStreaming/Physics.Jolt/IK
adapters). Its local validation is packaging structure, GUID uniqueness, provenance hashes,
compile-level reference verification, and the Option-C bridge consistency with the landed
adapters. Unity-side verification (compile, EditMode run, consumer install) is a pending owner
action. Do not install a legacy Mono `.unity` profile alongside this CoreCLR profile — they
would expose duplicate public types (none is authored in this phase).