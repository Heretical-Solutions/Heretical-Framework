# Persistence.Unity.Editor — UPM adapter module (Unity 7 CoreCLR profile, editor-only)

Port of the Unity editor-facing persistence integration (`PersistenceV3.Unity.Editor`) into a
Git-installable UPM **source** package, in the standard module layout:

```text
modules/Persistence.Unity.Editor/
├── migration.json                 # provenance: source pin, hashes, authored files
├── README.md                      # this file
└── src/
    └── com.hereticalsolutions.persistence.unity.editor/   # the actual UPM package root
        ├── package.json
        ├── LICENSE.md, README.md
        ├── Editor/                # editor asmdef + the 4 ported adapter sources (retained GUIDs)
        │   ├── Factories/         # PersistenceFactoryUnityEditor
        │   └── Mediums/           # EditorPrefsMedium, EditorPrefsWithUUIDMedium<TUUID>
        └── (folder .meta files)
```

The UPM package root is the nested folder containing `package.json` — NOT the module folder —
so module documentation and provenance never mix into the published package payload.

The source folder name carries the `V3` generation suffix; the module/package/namespace follow
the landed engine-independent naming (`Persistence`, V3 stripped at its own landing) per D-015
and the FSM.Unity precedent. The package id follows the landed WorldStreaming.Unity.Editor
standalone-editor convention (no `.coreclr` suffix on the package id; the assembly carries the
profile segment).

## Distribution model (Option C: project-level NuGet first, then UPM adapter)

**Standalone package**: the four bodies reference no runtime-adapter types (the source asmdef's
`PersistenceV3.Unity` reference is excluded per declare-what-you-use — verified zero body
uses), so no UPM co-install dependency is declared. The consuming project installs the NuGet
packages at the project level first (native MSBuild NuGet), then this adapter:

- `HereticalSolutions.Persistence.Interfaces` `0.1.0-alpha.1`
- `HereticalSolutions.Persistence` `0.1.0-alpha.1`
- `HereticalSolutions.Builders` `0.1.0-alpha.1` (transitive via `HereticalSolutions.Persistence`;
  listed explicitly because the asmdef references its DLL — the landed `SerializationCommandBuilder`
  derives from `ABuilder<TContext>` and the compiler must resolve the base hierarchy)
- `HereticalSolutions.Logging.Interfaces` `0.1.0-alpha.1`

The asmdef `precompiledReferences` (bare `.dll` names) resolve against the project-provided
DLLs via the generated ReferencePath bridge (`eng/unity-nuget-reference-path.py`;
`docs/migration/upm-distribution.md` §9). No NuGetForUnity TFM trimming, no runtime downloads,
no vendored DLLs (owner rule 2026-12-12, D-105).

Consumers wanting the full editor+runtime persistence stack install the sibling runtime
adapter `com.hereticalsolutions.persistence.unity.coreclr` alongside this package (co-install
at the consumer level; not declared, because this package does not use its types).

## Provenance

- Source: `Assets/Scripts/Framework/PersistenceV3.Unity.Editor/` at pin
  `e095e8099479b0028f83e968934f43380af4cd0d` (read-only). The four `.cs` files carry the D-015
  generation-suffix strip (namespace `HereticalSolutions.Persistence.V3.Unity.Editor` →
  `HereticalSolutions.Persistence.Unity.Editor`, matching the landed engine-independent
  package), the D-049 cleanup of the V3 doc reference, and the builder-extension return-type
  retarget to the landed `ISerializationCommandBuilder`. The retained `.cs.meta` files and the
  two folder sidecars keep their pinned Unity-generated GUIDs; authored files use deterministic
  path-based GUIDs from the projection tool's scheme (`eng/pack-unity-dependencies.py`); all
  GUIDs were verified unique across the product.
- The source `PersistenceV3.Unity.Editor.asmdef` is excluded and the editor CoreCLR asmdef is
  authored fresh (its references name the discarded `Core` umbrella, the sibling runtime
  adapter — zero body uses — and source-project assembly names). See
  `docs/migration/modules/persistence-unity-editor.md`.
- Excluded: `PLAN.md`/`PROGRESS.md` (process documents) and the Framework-level
  `PersistenceV3.Unity.Editor.meta` sidecar. See the dossier.

## Build/test boundary

This module has **no** dotnet project, NuGet package, or CI verification step in this landing
(it is a UPM source package, like Math.Unity/Logging.Unity/FSM.Unity/WorldStreaming.Unity/
Physics.Jolt.Unity). Its local validation is packaging structure, GUID uniqueness, provenance
hashes (`eng/import-module.py --verify`), and the Option-C bridge consistency with the landed
adapters. Unity-side verification (compile, medium round-trip, consumer install) is a pending
owner action.