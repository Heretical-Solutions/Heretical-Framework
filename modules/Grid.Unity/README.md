# GridV2.Unity — UPM adapter module (Unity 7 CoreCLR profile)

Port of the Unity-facing GridV2.Unity folder into a Git-installable UPM **source**
package, in the standard module layout:

```text
modules/GridV2.Unity/
├── migration.json                 # provenance: source pin, hashes, authored files
├── README.md                      # this file
└── src/
    └── com.hereticalsolutions.gridv2.unity.coreclr/   # the actual UPM package root
        ├── package.json
        ├── LICENSE.md, README.md
        ├── Runtime/               # asmdef + the ported adapter sources (retained GUIDs)
        └── (folder .meta files)
```

The UPM package root is the nested folder containing `package.json` — NOT the module folder —
so module documentation and provenance never mix into the published package payload.

## Dependencies (Option C)

This package declares **no NuGet-backed dependencies**: a UPM package cannot resolve its own
dependencies. The consuming project installs the framework NuGet packages at the project level
first (native MSBuild NuGet), then this adapter:

- `HereticalSolutions.Grid.Interfaces` `0.1.0-alpha.1`

The asmdef `precompiledReferences` are bare `.dll` names resolved against the project-provided
DLLs via the generated ReferencePath bridge (`eng/unity-nuget-reference-path.py`,
`docs/migration/upm-distribution.md` section 9). `UnityEngine` is provided by the editor and
needs no reference.

## Provenance

- Source: `Assets/Scripts/Framework/GridV2.Unity/` at pin
  `e095e8099479b0028f83e968934f43380af4cd0d` (read-only). The `.cs` files land with the
  **D-015 namespace normalisation** (`V2` stripped; the namespace declaration line is the only
  delta per file — bodies are logic-identical). Imported `.cs.meta` files and folder sidecars
  retain their pinned Unity-generated GUIDs; authored files use deterministic path-based GUIDs
  from the projection tool's scheme (`eng/pack-unity-dependencies.py`); all GUIDs were verified
  unique across the product. See `docs/migration/modules/gridv2-unity.md`.
- Excluded: the Framework-level `GridV2.Unity.meta` folder sidecar (a UPM package root is not an
  Assets folder), the `Samples/` folder (standing rule: samples land as separate modules), and the source `GridV2.Unity.asmdef` (source-project assembly names).
  Full records in `migration.json` and the dossier.

## Build/test boundary

This module has **no** dotnet project, NuGet package, or CI verification step in this landing
(it is a UPM source package, like Math.Unity/Logging.Unity/FSM.Unity/WorldStreaming.Unity/
Physics.Jolt.Unity). Its local validation is packaging structure, GUID uniqueness, provenance
hashes (`eng/import-module.py --verify`), and the Option-C bridge consistency with the landed
adapters. Unity-side verification (compile, EditMode run, consumer install) is a pending owner
action. Do not install a legacy Mono `.unity` profile alongside this CoreCLR profile — they
expose duplicate public types (none is authored in this phase).
