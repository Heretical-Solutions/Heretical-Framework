# SynchronizationV2.Unity — UPM adapter module (Unity 7 CoreCLR profile)

Port of the Unity-facing Synchronization V2 time integration
(`SynchronizationV2.Unity`) into a Git-installable UPM **source** package, in the standard
module layout:

```text
modules/SynchronizationV2.Unity/
├── migration.json                 # provenance: source pin, hashes, authored files
├── README.md                      # this file
└── src/
    └── com.hereticalsolutions.synchronization.unity.coreclr/   # the actual UPM package root
        ├── package.json
        ├── LICENSE.md, README.md
        ├── Runtime/               # asmdef + the ported adapter source (retained GUID)
        └── (folder .meta files)
```

The UPM package root is the nested folder containing `package.json` — NOT the module folder —
so module documentation and provenance never mix into the published package payload.

## Distribution model (Option C: project-level NuGet first, then UPM adapter)

The engine-independent Synchronization V2 time core is NOT vendored and NOT a NuGet dependency
of this package. The consuming project installs the NuGet packages at the project level first
(native MSBuild NuGet), then this adapter:

- `HereticalSolutions.Synchronization.Time` `0.1.0-alpha.1`
- `HereticalSolutions.Synchronization.Time.Interfaces` `0.1.0-alpha.1`
- `HereticalSolutions.Synchronization.Interfaces` `0.1.0-alpha.1`
- `HereticalSolutions.LifetimeManagement.Interfaces` `0.1.0-alpha.1`

The one UPM-to-UPM dependency — `com.hereticalsolutions.synchronization.unity.interfaces.coreclr`
`0.1.0-alpha.1`, the `ISynchronizationManager` contract this behaviour implements (a batch-10
sibling landing from `modules/SynchronizationV2.Unity.Interfaces/`) — is declared in
`package.json` per the landed cross-UPM co-install pattern (Physics.Jolt.Unity); the consumer
supplies it by Git URL or embed (UPM resolves version dependencies only from a registry or an
embedded package).

The asmdef `precompiledReferences` (bare `.dll` names) resolve against the project-provided
DLLs via the generated ReferencePath bridge (`eng/unity-nuget-reference-path.py`;
`docs/migration/upm-distribution.md` §9). No NuGetForUnity TFM trimming, no runtime downloads,
no vendored DLLs (owner rule 2026-12-12, D-105).

## Provenance

- Source: `Assets/Scripts/Framework/SynchronizationV2.Unity/` at pin
  `e095e8099479b0028f83e968934f43380af4cd0d` (read-only). The `.cs` file lands with the D-015
  namespace normalization `HereticalSolutions.Synchronization.V2.Unity` →
  `HereticalSolutions.Synchronization.Unity` (generation suffix stripped; the landed core is
  `HereticalSolutions.Synchronization.Time`, no V2 name) plus the matching `using` retargets;
  the body is otherwise logic-identical. The `.cs.meta` sidecar retains its pinned
  Unity-generated GUID; authored files use deterministic path-based GUIDs from the projection
  tool's scheme (`eng/pack-unity-dependencies.py`); all GUIDs were verified unique across the
  product.
- The source folder carries no asmdef — its code compiled into the source project's umbrella —
  so the CoreCLR asmdef `Heretical.Synchronization.Unity.CoreCLR` is authored fresh per the
  D-095 convention. Recorded in `migration.json`.
- Excluded: the Framework-level `SynchronizationV2.Unity.meta` sidecar (a UPM package root is
  not an Assets folder). See `docs/migration/modules/synchronization-unity.md`.

## Build/test boundary

This module has **no** dotnet project, NuGet package, or CI verification step in this landing
(it is a UPM source package, like Math.Unity/Logging.Unity/FSM.Unity/WorldStreaming.Unity/
Physics.Jolt.Unity). Its local validation is packaging structure, GUID uniqueness, provenance
hashes (`eng/import-module.py --verify`), and the Option-C bridge consistency with the landed
adapters. Unity-side verification (compile, MonoBehaviour pump smoke run, consumer install with
the NuGet packages + ReferencePath bridge resolve, the interfaces companion co-install) is a
pending owner action. Do not install a legacy Mono `.unity` profile alongside this CoreCLR
profile — they expose duplicate public types (none is authored in this phase).