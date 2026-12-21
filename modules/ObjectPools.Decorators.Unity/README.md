# ObjectPools.Decorators.Unity — UPM adapter module (Unity 7 CoreCLR profile)

Port of the engine-boundary object-pool decorator adapter
(`ObjectPoolsV2.Decorators.Unity`) into a Git-installable UPM **source** package, in
the standard module layout:

```text
modules/ObjectPools.Decorators.Unity/
├── migration.json                 # provenance: source pin, hashes, authored files
├── README.md                      # this file
└── src/
    └── com.hereticalsolutions.objectpools.decorators.unity.coreclr/  # the UPM package root
        ├── package.json
        ├── LICENSE.md, README.md
        ├── Runtime/               # asmdef + the 6 ported adapter sources (retained GUIDs)
        └── (folder .meta files)
```

The UPM package root is the nested folder containing `package.json` — NOT the module
folder — so module documentation and provenance never mix into the published package
payload.

## Distribution model (Option C: project-level NuGet first, then UPM adapter)

The agnostic core is NOT vendored and NOT a UPM dependency. The consuming project
installs the framework NuGet packages at the project level first (native MSBuild
NuGet), then this adapter:

- `HereticalSolutions.ObjectPools.Decorators` `0.1.0-alpha.1`
- `HereticalSolutions.ObjectPools` `0.1.0-alpha.1`
- `HereticalSolutions.ObjectPools.Interfaces` `0.1.0-alpha.1`
- `HereticalSolutions.Builders` `0.1.0-alpha.1` — required because the builder
  extensions access `builder.Context`, declared on the `ABuilder<TContext>` base in
  this assembly (verified empirically against the landed net10.0 assemblies: without
  it the compiler emits CS0012/CS1061; `LifetimeManagement.Interfaces` is NOT
  required — the bodies never name `ICleanuppable`).

The asmdef `precompiledReferences` (bare `.dll` names) resolve against the
project-provided DLLs via the generated ReferencePath bridge
(`eng/unity-nuget-reference-path.py`; `docs/migration/upm-distribution.md` §9). No
vendored DLLs (owner rule 2026-12-12, D-105).

## Provenance

- Source: `Assets/Scripts/Framework/ObjectPoolsV2.Decorators.Unity/` at pin
  `e095e8099479b0028f83e968934f43380af4cd0d` (read-only). 6 `.cs` files land; all
  carry the documented D-015 namespace strip + the two V1 doc-lineage rewrites
  (recorded with per-file hashes in `migration.json`). The source folder carries NO
  asmdef at the pin (the source family compiled into the default assembly); the
  CoreCLR asmdef is authored fresh per D-095. Imported `.meta` files (including the
  `Builders.meta`/`Factories.meta` folder sidecars, relocated under `Runtime/`)
  retain their pinned Unity-generated GUIDs; authored files use deterministic
  path-based GUIDs from the projection tool's scheme
  (`eng/pack-unity-dependencies.py`); all GUIDs were verified unique across the
  product.
- Naming: the batch-10 assignment proposed `modules/ObjectPoolsV2.Decorators.Unity/`;
  the module landed as `modules/ObjectPools.Decorators.Unity/` per D-015 and the
  landed `ObjectPools` precedent (the source `ObjectPoolsV2` family landed as
  `modules/ObjectPools/`).
- Deferred seams: none — all dependency families landed. See
  `docs/migration/modules/objectpools-decorators-unity.md`.

## Build/test boundary

This module has **no** dotnet project, NuGet package, or CI verification step in
this landing (it is a UPM source package, like Math.Unity/Logging.Unity/FSM.Unity/
WorldStreaming.Unity/Physics.Jolt.Unity). Its local validation is packaging
structure, GUID uniqueness, provenance hashes (`eng/import-module.py --verify`), and
the Option-C bridge consistency with the landed adapters. Unity-side verification
(compile, decorator pool smoke, consumer install) is a pending owner action. Do not
install a legacy Mono `.unity` profile alongside this CoreCLR profile — they expose
duplicate public types (none is authored in this phase).