# Splines.Unity — UPM adapter module (Unity 7 CoreCLR profile)

Port of the Unity-facing spline components (`Splines.Unity`) into a Git-installable UPM
**source** package, in the standard module layout:

```text
modules/Splines.Unity/
├── migration.json                 # provenance: source pin, hashes, authored files
├── README.md                      # this file
└── src/
    └── com.hereticalsolutions.splines.unity.coreclr/   # the actual UPM package root
        ├── package.json
        ├── LICENSE.md, README.md
        ├── Runtime/               # asmdef + the 2 runtime sources (retained GUIDs)
        ├── Editor/                # editor asmdef + the 1 editor source (retained GUIDs)
        └── (folder .meta files)
```

The UPM package root is the nested folder containing `package.json` — NOT the module folder —
so module documentation and provenance never mix into the published package payload.

## Distribution model (Option C: project-level NuGet first, then UPM adapter)

The engine-independent spline core is NOT vendored and NOT a NuGet dependency of this package.
The consuming project installs the NuGet packages at the project level first (native MSBuild
NuGet), then this adapter:

- `HereticalSolutions.Splines.Interfaces` `0.1.0-alpha.1`
- `HereticalSolutions.Splines` `0.1.0-alpha.1` (transitive `HereticalSolutions.Math`
  `0.1.0-alpha.1`)

The one UPM-to-UPM dependency — `com.hereticalsolutions.math.unity.coreclr`
`0.1.0-alpha.1`, for the `ToNumerics`/`ToUnity` conversion extensions the serialized-node
conversions use — is declared in `package.json` per the landed co-install pattern
(Physics.Jolt.Unity); the consumer supplies it by Git URL or embed (UPM resolves version
dependencies only from a registry or an embedded package).

The asmdef `precompiledReferences` (bare `.dll` names) resolve against the project-provided
DLLs via the generated ReferencePath bridge (`eng/unity-nuget-reference-path.py`;
`docs/migration/upm-distribution.md` §9). No NuGetForUnity TFM trimming, no runtime downloads,
no vendored DLLs (owner rule 2026-12-12).

## Provenance

- Source: `Assets/Scripts/Framework/Splines.Unity/` at pin
  `e095e8099479b0028f83e968934f43380af4cd0d` (read-only). All 3 `.cs` files land
  **byte-identical** — no generation suffixes in the family (zero `V[0-9]` token hits), the
  `///` docs are already consumer-facing (no D-049 rewrite), and no behavior changes. The
  imported `.cs.meta` files and the `Editor.meta` folder sidecar retain their pinned
  Unity-generated GUIDs; authored files use deterministic path-based GUIDs from the projection
  tool's scheme (`eng/pack-unity-dependencies.py`); all GUIDs were verified unique across the
  product.
- This landing **reverses the D-064 UPM-deferral** of `Splines.Unity/` (owner instruction
  2026-12-18 "A1", level 1 of the approved chain Splines.Unity → MeshGeneration.Unity →
  BlockoutBrush): the downstream MeshGeneration.Unity adapter hard-requires `SplineComponent`
  (its base class for 5 component types). The reversal is recorded in `migration.json`
  (`migrationChanges.d064UpmDeferralReversal`) and
  `docs/migration/modules/splines-unity.md`.
- The source `Splines.Unity.asmdef` and `Editor/Splines.Unity.Editor.asmdef` are excluded and
  the Runtime/Editor CoreCLR asmdefs are authored fresh: the source references name
  source-project assemblies (`Heretical.Splines.Interfaces`, `Heretical.Splines`,
  `Heretical.Math`, `Heretical.Math.Unity`) that do not exist in a CoreCLR project.
  Declared but body-unused references were dropped per D-005 (`Unity.Mathematics` in the
  runtime asmdef; `Heretical.Splines`, `Heretical.Math`, `Heretical.Math.Unity`,
  `Unity.Mathematics` in the editor asmdef). `Heretical.Math` was initially dropped from the
  runtime asmdef but the external MSBuild compile-level check caught that it is
  compile-required — the `Heretical.Math.Unity.CoreCLR` conversion surface exposes
  `Bounds3`/`Color32` (`HereticalSolutions.Math`) in its overload signatures, so Roslyn must
  load `HereticalSolutions.Math.dll` to bind the `.ToNumerics()`/`.ToUnity()` calls — and it
  was restored. The per-reference mapping and drops are recorded in `migration.json` and
  `docs/migration/modules/splines-unity.md`.
- Excluded: the Framework-level `Splines.Unity.meta` (a UPM package root is not an Assets
  folder). See `docs/migration/modules/splines-unity.md`.

## Build/test boundary

This module has **no** dotnet project, NuGet package, or CI verification step in this landing
(it is a UPM source package, like Math.Unity/Logging.Unity/Physics.Jolt.Unity/Profiling.Unity).
Its local validation is packaging structure, GUID uniqueness, provenance hashes
(`eng/import-module.py --verify`), and an external MSBuild compile-level check against the
Unity 7000.0.0a23 reference assemblies. Unity-side verification (editor compile, component
smoke tests, consumer install) is a pending owner action. Do not install a legacy Mono
`.unity` profile alongside this CoreCLR profile — they expose duplicate public types (none is
authored in this phase).