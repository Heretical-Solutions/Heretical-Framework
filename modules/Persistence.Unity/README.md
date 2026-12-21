# Persistence.Unity — UPM adapter module (Unity 7 CoreCLR profile)

Port of the Unity-facing persistence integration (`PersistenceV3.Unity`) into a
Git-installable UPM **source** package, in the standard module layout:

```text
modules/Persistence.Unity/
├── migration.json                 # provenance: source pin, hashes, authored files
├── README.md                      # this file
└── src/
    └── com.hereticalsolutions.persistence.unity.coreclr/   # the actual UPM package root
        ├── package.json
        ├── LICENSE.md, README.md
        ├── Runtime/               # asmdef + the 7 ported adapter sources (retained GUIDs)
        │   ├── Factories/         # PersistenceFactoryUnity
        │   ├── Mediums/           # PlayerPrefsMedium
        │   ├── ScriptableObjects/ # the path-settings ScriptableObject wrappers
        │   └── Settings/          # the path settings
        └── (folder .meta files)
```

The UPM package root is the nested folder containing `package.json` — NOT the module folder —
so module documentation and provenance never mix into the published package payload.

The source folder name carries the `V3` generation suffix; the module/package/namespace follow
the landed engine-independent naming (`Persistence`, V3 stripped at its own landing) per D-015
and the FSM.Unity precedent.

## Distribution model (Option C: project-level NuGet first, then UPM adapter)

The engine-independent persistence core is NOT vendored and NOT a NuGet dependency of this
package. The consuming project installs the NuGet packages at the project level first (native
MSBuild NuGet), then this adapter:

- `HereticalSolutions.Persistence.Interfaces` `0.1.0-alpha.1`
- `HereticalSolutions.Persistence` `0.1.0-alpha.1`
- `HereticalSolutions.Builders` `0.1.0-alpha.1` (transitive via `HereticalSolutions.Persistence`;
  listed explicitly because the asmdef references its DLL — the landed `SerializationCommandBuilder`
  derives from `ABuilder<TContext>` and the compiler must resolve the base hierarchy)
- `HereticalSolutions.Logging.Interfaces` `0.1.0-alpha.1`

This package declares **no** UPM co-install dependency (the factory takes an injected
`ILoggerResolver` — no `LoggerFactoryUnity` usage). The asmdef `precompiledReferences` (bare
`.dll` names) resolve against the project-provided DLLs via the generated ReferencePath bridge
(`eng/unity-nuget-reference-path.py`; `docs/migration/upm-distribution.md` §9). No
NuGetForUnity TFM trimming, no runtime downloads, no vendored DLLs (owner rule 2026-12-12,
D-105).

## Provenance

- Source: `Assets/Scripts/Framework/PersistenceV3.Unity/` at pin
  `e095e8099479b0028f83e968934f43380af4cd0d` (read-only). The seven `.cs` files carry the
  D-015 generation-suffix strip (namespace `HereticalSolutions.Persistence.V3.Unity` →
  `HereticalSolutions.Persistence.Unity`, matching the landed engine-independent package), the
  D-049 cleanup of the V3/V1 doc references and the CreateAssetMenu paths, and the
  builder-extension return-type retarget to the landed `ISerializationCommandBuilder` (the
  landed `SerializationCommandBuilder.WithPath`/`AsMedium` return the merged interface). The
  retained `.cs.meta` files and the four folder sidecars keep their pinned Unity-generated
  GUIDs; authored files use deterministic path-based GUIDs from the projection tool's scheme
  (`eng/pack-unity-dependencies.py`); all GUIDs were verified unique across the product.
- The source `PersistenceV3.Unity.asmdef` is excluded and the runtime CoreCLR asmdef is
  authored fresh (its references name the discarded `Core` umbrella and source-project assembly
  names). See `docs/migration/modules/persistence-unity.md`.
- Excluded: `PLAN.md`/`PROGRESS.md` (process documents) and the Framework-level
  `PersistenceV3.Unity.meta` sidecar. See the dossier.

## Build/test boundary

This module has **no** dotnet project, NuGet package, or CI verification step in this landing
(it is a UPM source package, like Math.Unity/Logging.Unity/FSM.Unity/WorldStreaming.Unity/
Physics.Jolt.Unity). Its local validation is packaging structure, GUID uniqueness, provenance
hashes (`eng/import-module.py --verify`), and the Option-C bridge consistency with the landed
adapters. Unity-side verification (compile, medium round-trip, consumer install) is a pending
owner action. Do not install a legacy Mono `.unity` profile alongside this CoreCLR profile —
they expose duplicate public types (none is authored in this phase).