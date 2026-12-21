# AllocationsV2.Unity — UPM adapter module (Unity 7 CoreCLR profile)

Port of the Unity-facing AllocationsV2.Unity folder into a Git-installable UPM **source**
package, in the standard module layout:

```text
modules/AllocationsV2.Unity/
├── migration.json                 # provenance: source pin, hashes, authored files
├── README.md                      # this file
└── src/
    └── com.hereticalsolutions.allocationsv2.unity.coreclr/   # the actual UPM package root
        ├── package.json
        ├── LICENSE.md, README.md
        ├── Runtime/               # asmdef + the ported adapter sources (retained GUIDs)
        └── (folder .meta files)
```

The UPM package root is the nested folder containing `package.json` — NOT the module folder —
so module documentation and provenance never mix into the published package payload.

## Dependencies

This package declares **no dependencies at all**: the landed body uses only UnityEngine types
(`GameObject`, `Transform`, `Component`, `Object.Instantiate`) supplied by the editor. No
framework NuGet package is required by this adapter, and the asmdef carries no
`precompiledReferences` (declare-what-you-use). A consuming project installs the
`HereticalSolutions.Allocations*` packages at the project level only when it consumes the
allocation pipeline itself — outside this adapter's scope.

## Provenance

- Source: `Assets/Scripts/Framework/AllocationsV2.Unity/` at pin
  `e095e8099479b0028f83e968934f43380af4cd0d` (read-only). The `.cs` files land with the
  **D-015 namespace normalisation** (`V2` stripped; the namespace declaration line is the only
  delta per file — bodies are logic-identical). Imported `.cs.meta` files and folder sidecars
  retain their pinned Unity-generated GUIDs; authored files use deterministic path-based GUIDs
  from the projection tool's scheme (`eng/pack-unity-dependencies.py`); all GUIDs were verified
  unique across the product. See `docs/migration/modules/allocationsv2-unity.md`.
- Excluded: the Framework-level `AllocationsV2.Unity.meta` folder sidecar (a UPM package root is not an
  Assets folder).
  Full records in `migration.json` and the dossier.

## Build/test boundary

This module has **no** dotnet project, NuGet package, or CI verification step in this landing
(it is a UPM source package, like Math.Unity/Logging.Unity/FSM.Unity/WorldStreaming.Unity/
Physics.Jolt.Unity). Its local validation is packaging structure, GUID uniqueness, provenance
hashes (`eng/import-module.py --verify`), and the Option-C bridge consistency with the landed
adapters. Unity-side verification (compile, EditMode run, consumer install) is a pending owner
action. Do not install a legacy Mono `.unity` profile alongside this CoreCLR profile — they
expose duplicate public types (none is authored in this phase).
