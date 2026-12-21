# Physics.Jolt.Unity — UPM adapter module (Unity 7 CoreCLR profile)

Port of the Unity-facing Jolt physics integration (`Physics.Jolt.Unity`) into a
Git-installable UPM **source** package, in the standard module layout:

```text
modules/Physics.Jolt.Unity/
├── migration.json                 # provenance: source pin, hashes, authored files
├── README.md                      # this file
└── src/
    └── com.hereticalsolutions.physics.jolt.unity.coreclr/   # the actual UPM package root
        ├── package.json
        ├── LICENSE.md, README.md
        ├── Runtime/               # asmdef + 22 adapter sources (7 ported, retained GUIDs;
        |                          #  15 added by the 2026-12-18 alpha-surface extension,
        |                          #  deterministic authored GUIDs)
        ├── Editor/                # editor asmdef + the 3 editor sources (retained GUIDs)
        └── (folder .meta files)
```

The UPM package root is the nested folder containing `package.json` — NOT the module folder —
so module documentation and provenance never mix into the published package payload.

## Distribution model (Option C: project-level NuGet first, then UPM adapter)

The engine-independent Jolt core is NOT vendored and NOT a NuGet dependency of this package.
The consuming project installs the NuGet packages at the project level first (native MSBuild
NuGet), then this adapter:

- `HereticalSolutions.Physics.Jolt.Interfaces` `0.1.0-alpha.1`
- `HereticalSolutions.Physics.Jolt.Primitives` `0.1.0-alpha.1`
- `HereticalSolutions.Physics.Jolt.Queries` `0.1.0-alpha.1`
- `HereticalSolutions.Logging.Interfaces` `0.1.0-alpha.1`
- `JoltPhysicsSharp` `2.21.0` (transitive native `JoltPhysics.Native` 1.0.10)

The one UPM-to-UPM dependency — `com.hereticalsolutions.logging.unity.coreclr`
`0.1.0-alpha.1`, for the `LoggerFactoryUnity` debug logger the scene host builds — is declared
in `package.json` per the landed batch-6 Editor-adapter co-install pattern; the consumer
supplies it by Git URL or embed (UPM resolves version dependencies only from a registry or an
embedded package).

The asmdef `precompiledReferences` (bare `.dll` names) resolve against the project-provided
DLLs via the generated ReferencePath bridge (`eng/unity-nuget-reference-path.py`;
`docs/migration/upm-distribution.md` §9). No NuGetForUnity TFM trimming, no runtime downloads,
no vendored DLLs (owner rule 2026-12-12, D-105).

## Provenance

- Source: `Assets/Scripts/Framework/Physics.Jolt.Unity/` at pin
  `e095e8099479b0028f83e968934f43380af4cd0d` (read-only). All 10 `.cs` files land
  **byte-identical** — no namespace strip (no generation suffixes in the family), no doc
  rewrites (the sources carry no `///` docs), no behavior changes. Imported `.cs.meta` files
  and the `Runtime.meta`/`Editor.meta` folder sidecars retain their pinned Unity-generated
  GUIDs; authored files use deterministic path-based GUIDs from the projection tool's scheme
  (`eng/pack-unity-dependencies.py`); all GUIDs were verified unique across the product.
- Extension (2026-12-18, owner decision "Extend now"): 15 additional `Runtime/` sources adapt
  the Unity 7 alpha wrapper's standalone Jolt integration (`Assets/Jolt/` at
  `91223f4158f69f11001a92fba56dbf6bd12a8411`) — the joint family, the character
  controller/driver, the sensor reporter, and a Unity-facing query facade over the landed
  engine-independent query surface. These files are adapted (not byte-identical): their host
  and body bindings are retargeted from the alpha's own `JoltWorld`/`JoltBody` to the landed
  `JoltPhysicsScene`/`JoltRigidBodyComponent`, and the excluded alpha-only machinery
  (`JoltNative` custom loader, `JoltPluginConfigurator`, demo/test helpers) is not carried.
  Per-file source/target hashes, adaptation classes, conflicts, and pending owner actions are
  recorded in `migration.json` and `docs/migration/modules/physics-jolt-unity.md`.
- The source `Physics.Jolt.Unity.Editor.asmdef` is excluded and the Runtime/Editor CoreCLR
  asmdefs are authored fresh (the source Runtime folder had no asmdef — its code compiled into
  the discarded `Core` umbrella; the source Editor asmdef's references name `Core`, a dangling
  `Physics.Jolt.Unity`, and source-project assembly names). Recorded in `migration.json`.
- Excluded: the orphaned `Plugins.meta` sidecar (no `Plugins` folder at the pin) and the
  Framework-level `Physics.Jolt.Unity.meta` (a UPM package root is not an Assets folder).
  See `docs/migration/modules/physics-jolt-unity.md`.

## Build/test boundary

This module has **no** dotnet project, NuGet package, or CI verification step in this landing
(it is a UPM source package, like Math.Unity/Logging.Unity/FSM.Unity/WorldStreaming.Unity).
Its local validation is packaging structure, GUID uniqueness, provenance hashes
(`eng/import-module.py --verify`), and the Option-C bridge consistency with the landed
adapters. Unity-side verification (compile, scene-host smoke run, consumer install, `joltc`
native resolution) is a pending owner action. Do not install a legacy Mono `.unity` profile
alongside this CoreCLR profile — they expose duplicate public types (none is authored in this
phase).