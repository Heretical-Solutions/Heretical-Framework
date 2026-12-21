# ExtensionsHelpers.Unity — UPM adapter module (Unity 7 CoreCLR profile)

Port of the Unity-coupled extensions/helpers surface (`Extensions and helpers.Unity`)
into a Git-installable UPM **source** package, in the standard module layout:

```text
modules/ExtensionsHelpers.Unity/
├── migration.json                 # provenance: source pin, hashes, authored files
├── README.md                      # this file
└── src/
    └── com.hereticalsolutions.extensionshelpers.unity.coreclr/   # the actual UPM package root
        ├── package.json
        ├── Runtime/               # asmdef + the ported MathHelpersUnity source (retained GUID)
        ├── Tests/EditMode/        # EditMode helper tests + test asmdef
        └── LICENSE.md, README.md
```

The UPM package root is the nested folder containing `package.json` — NOT the module folder —
so module documentation and provenance never mix into the published package payload.

## Distribution model (self-contained Option-C adapter)

This module follows the landed Option-C UPM adapter pattern (owner rule 2026-12-12, D-105):
no UPM `dependencies`, no vendored DLLs. Unlike the Math/Logging/FSM/WorldStreaming
adapters, its dependency closure is **empty** — `MathHelpersUnity` uses only `UnityEngine`
(editor-provided) and the BCL (`System.Numerics`) — so the consuming project needs **no**
project-level NuGet import before installing this adapter; the Git-URL install is the whole
consumer step. The asmdef carries no `precompiledReferences` (nothing for the ReferencePath
bridge to resolve).

## Provenance

- Source: `Assets/Scripts/Framework/Extensions and helpers.Unity/` at pin
  `e095e8099479b0028f83e968934f43380af4cd0d` (read-only). The single source file
  `MathHelpersUnity.cs` lands **byte-identical**; its `.meta` retains the pinned
  Unity-generated GUID byte-identically. Authored files use deterministic path-based GUIDs
  from the projection tool's scheme (`eng/pack-unity-dependencies.py`); all GUIDs were
  verified unique across the product.
- This is the engine-coupled half of the `Extensions and helpers` family split: the
  engine-independent files landed earlier as `modules/ExtensionsHelpers/`
  (owner-approved 2026-12-17), where the sibling `MathHelpers.cs` was excluded because its
  numeric-helper domain is covered by the landed `HereticalSolutions.Math.Helpers` (D-056);
  the live Unity-coupled `MathHelpersUnity` helper surface lands here per the family
  inventory (B.24). See `docs/migration/modules/extensions-helpers-unity.md`.

## Build/test boundary

This module has **no** dotnet project, NuGet package, or CI verification step in this landing
(it is a UPM source package, like Math/Logging/FSM/WorldStreaming.Unity). Its local validation is
packaging structure, GUID uniqueness, and provenance hashes (`eng/import-module.py --verify`).
Unity-side verification (compile, EditMode run, consumer install) is a pending owner action.
Do not install a legacy Mono `.unity` profile alongside this CoreCLR profile — they expose
duplicate public types (none is authored in this phase).