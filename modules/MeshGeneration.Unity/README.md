# MeshGeneration.Unity — UPM adapter module (Unity 7 CoreCLR profile)

Port of the Unity-facing mesh-generation components (`Mesh generation.Unity`) into a
Git-installable UPM **source** package, in the standard module layout:

```text
modules/MeshGeneration.Unity/
├── migration.json                 # provenance: source pin, hashes, authored files
├── README.md                      # this file
└── src/
    └── com.hereticalsolutions.meshgeneration.unity.coreclr/   # the actual UPM package root
        ├── package.json
        ├── LICENSE.md, README.md
        ├── Runtime/               # asmdef + the 8 runtime sources (retained GUIDs)
        ├── Editor/                # editor asmdef + the 2 editor sources (retained GUIDs)
        └── (folder .meta files)
```

The UPM package root is the nested folder containing `package.json` — NOT the module folder —
so module documentation and provenance never mix into the published package payload.

## Distribution model (Option C: project-level NuGet first, then UPM adapter)

The engine-independent mesh-generation core is NOT vendored and NOT a NuGet dependency of this
package. The consuming project installs the NuGet packages at the project level first (native
MSBuild NuGet), then this adapter:

- `HereticalSolutions.MeshGeneration.Interfaces` `0.1.0-alpha.1`
- `HereticalSolutions.MeshGeneration` `0.1.0-alpha.1` (transitive `HereticalSolutions.Math`
  `0.1.0-alpha.1`)
- `HereticalSolutions.Splines.Interfaces` `0.1.0-alpha.1`

The two UPM-to-UPM dependencies — `com.hereticalsolutions.splines.unity.coreclr`
`0.1.0-alpha.1` (`SplineComponent`, the serialized-spline MonoBehaviour the procedural
components reference) and `com.hereticalsolutions.math.unity.coreclr` `0.1.0-alpha.1` (the
`ToNumerics`/`ToUnity` conversion extensions) — are declared in `package.json` per the landed
co-install pattern (Physics.Jolt.Unity, Splines.Unity); the consumer supplies them by Git URL
or embed (UPM resolves version dependencies only from a registry or an embedded package).

The asmdef `precompiledReferences` (bare `.dll` names) resolve against the project-provided
DLLs via the generated ReferencePath bridge (`eng/unity-nuget-reference-path.py`;
`docs/migration/upm-distribution.md` §9). No NuGetForUnity TFM trimming, no runtime downloads,
no vendored DLLs (owner rule 2026-12-12).

## Provenance

- Source: `Assets/Scripts/Framework/Mesh generation.Unity/` at pin
  `e095e8099479b0028f83e968934f43380af4cd0d` (read-only). All 10 `.cs` files land
  **byte-identical** — no generation suffixes in the family (zero `V[0-9]` token hits), the
  `///` docs are already consumer-facing (no D-049 rewrite), and no behavior changes. The
  imported `.cs.meta` files and the `Editor.meta` folder sidecar retain their pinned
  Unity-generated GUIDs; authored files use deterministic path-based GUIDs from the projection
  tool's scheme (`eng/pack-unity-dependencies.py`); all GUIDs were verified unique across the
  product.
- **Lineage gate (recorded, not re-litigated):** `MeshGeneration.Unity` is the canonical/only
  lineage of this family — no successor-generation counterpart exists (family-inventory B.13),
  `decisions.md` carries no MeshGeneration-specific exclusion, D-007 is not applicable (nothing
  supersedes this family), and the engine-free `MeshGeneration`/`.Interfaces`/`.IO` satellites
  already landed owner-approved from these same first-generation folders
  (`docs/migration/modules/meshgeneration.md`). The full ruling text is recorded in
  `migration.json` (`migrationChanges.lineageGateRecord`).
- This landing is **level 2 of the owner-approved A1 chain** Splines.Unity → MeshGeneration.Unity
  → BlockoutBrush (owner instruction 2026-12-18 "A1", then "Proceed"). Its prerequisite — the
  `Splines.Unity` adapter landed at #241 (master `3e3525b`) — supplies `SplineComponent` in
  `Heretical.Splines.Unity.CoreCLR`, which unblocked this port. The downstream BlockoutBrush
  consumer maps source ref `Heretical.MeshGeneration.Unity` → `Heretical.MeshGeneration.Unity.CoreCLR`.
- The source `MeshGeneration.Unity.asmdef` and `Editor/MeshGeneration.Unity.Editor.asmdef` are
  excluded and the Runtime/Editor CoreCLR asmdefs are authored fresh: the source references name
  source-project assemblies (`Heretical.MeshGeneration.Interfaces`, `Heretical.MeshGeneration`,
  `Heretical.Splines.Interfaces`, `Heretical.Splines`, `Heretical.Splines.Unity`,
  `Heretical.Math`, `Heretical.Math.Unity`) that do not exist in a CoreCLR project.
  Declared but body-unused references were dropped per D-005 (`Heretical.Splines` — the concrete
  `Spline` is referenced 0 times by these bodies; `ISpline` lives in the
  `HereticalSolutions.Splines.Interfaces` assembly; and the editor asmdef's
  `Heretical.MeshGeneration`, `Heretical.Splines.Unity`, `Heretical.Math`, `Heretical.Math.Unity`,
  `Unity.Mathematics`). `Unity.Mathematics` in the runtime asmdef is **compile-required** even
  though no body names a Unity.Mathematics type: the `Heretical.Math.Unity.CoreCLR` assembly holds
  two conversion classes sharing the `.ToNumerics()` extension group
  (`UnityConversions` + `MathematicsConversions`, the latter carrying `float2`/`float3`/`float4`/
  `quaternion` parameter types), and Unity asmdef references are non-transitive — the same
  mechanism the landed Splines.Unity sibling recorded. The per-reference mapping and drops are
  recorded in `migration.json` and `docs/migration/modules/meshgeneration-unity.md`.
- Excluded: the Framework-level `Mesh generation.Unity.meta` (a UPM package root is not an
  Assets folder). See `docs/migration/modules/meshgeneration-unity.md`.

## Build/test boundary

This module has **no** dotnet project, NuGet package, or CI verification step in this landing
(it is a UPM source package, like Math.Unity/Logging.Unity/Physics.Jolt.Unity/Profiling.Unity/
Splines.Unity). Its local validation is packaging structure, GUID uniqueness, provenance hashes
(`eng/import-module.py --verify`), and an external MSBuild compile-level check against the
Unity 7000.0.0a23 reference assemblies. Unity-side verification (editor compile, component
smoke tests, consumer install) is a pending owner action. Do not install a legacy Mono
`.unity` profile alongside this CoreCLR profile — they expose duplicate public types (none is
authored in this phase).