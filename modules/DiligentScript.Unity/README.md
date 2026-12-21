# DiligentScript.Unity — UPM adapter module (Unity 7 CoreCLR profile)

Port of the Unity-facing DiligentScript host glue (`DiligentScript.Unity`) into a
Git-installable UPM **source** package, in the standard module layout:

```text
modules/DiligentScript.Unity/
├── migration.json                 # provenance: source pin, hashes, authored files
├── README.md                      # this file
└── src/
    └── com.hereticalsolutions.diligentscript.unity.coreclr/   # the actual UPM package root
        ├── package.json
        ├── LICENSE.md, README.md
        ├── Runtime/               # asmdef + the 2 runtime sources (retained GUIDs)
        └── (folder .meta files)
```

The UPM package root is the nested folder containing `package.json` — NOT the module folder —
so module documentation and provenance never mix into the published package payload.

## Distribution model (Option C: project-level NuGet first, then UPM adapter)

The engine-independent DiligentScript core is NOT vendored and NOT a NuGet dependency of this
package. The consuming project installs the NuGet packages at the project level first (native
MSBuild NuGet), then this adapter:

- `HereticalSolutions.DiligentScript.VM` `0.1.0-alpha.1` (transitive
  `HereticalSolutions.DiligentScript.Bytecode`, `HereticalSolutions.Logging.Interfaces`, and
  `HereticalSolutions.Asynchronous` `0.1.0-alpha.1`)
- `HereticalSolutions.DiligentScript.Lang` `0.1.0-alpha.1` (transitive VM/Bytecode +
  `Antlr4.Runtime.Standard`)

The one UPM-to-UPM dependency — `com.hereticalsolutions.logging.unity.coreclr`
`0.1.0-alpha.1`, for the `LoggerFactoryUnity` host logger factory the behaviour uses — is
declared in `package.json` per the landed co-install pattern (Splines.Unity/Physics.Jolt.Unity);
the consumer supplies it by Git URL or embed (UPM resolves version dependencies only from a
registry or an embedded package).

The asmdef `precompiledReferences` (bare `.dll` names) resolve against the project-provided
DLLs via the generated ReferencePath bridge (`eng/unity-nuget-reference-path.py`;
`docs/migration/upm-distribution.md` §9). No NuGetForUnity TFM trimming, no runtime downloads,
no vendored DLLs (owner rule 2026-12-12).

## Provenance

- Source: `Assets/Scripts/Framework/DiligentScript.Unity/` at pin
  `e095e8099479b0028f83e968934f43380af4cd0d` (read-only). Both `.cs` files land
  **byte-identical** — no generation suffixes in the family (zero `V[0-9]` token hits), the
  `///` docs are already consumer-facing (no D-049 rewrite), and no behavior changes. The
  imported `.cs.meta` files retain their pinned Unity-generated GUIDs; authored files use
  deterministic path-based GUIDs from the projection tool's scheme
  (`eng/pack-unity-dependencies.py`); all GUIDs were verified unique across the product.
- The source `DiligentScript.Unity.asmdef` is excluded and the Runtime CoreCLR asmdef is
  authored fresh: the source references name source-project assemblies (`Core` — a legacy
  Unity umbrella that does not exist as an asmdef at the pin — `DiligentScript.Lang`,
  `DiligentScript.Node`, `Heretical.Logging.Interfaces`) that do not exist in a CoreCLR
  project. Body-level census maps every consumed type to its landed satisfier (the `Core`
  umbrella resolves to the landed `HereticalSolutions.DiligentScript.VM` /
  `HereticalSolutions.DiligentScript.Bytecode` NuGet packages plus the
  `com.hereticalsolutions.logging.unity.coreclr` UPM adapter); the declared-but-body-unused
  `DiligentScript.Node` reference was dropped per D-005. The per-reference mapping is
  recorded in `migration.json` and `docs/migration/modules/diligentscript-unity.md`.
- Excluded: the Framework-level `DiligentScript.Unity.meta` (a UPM package root is not an
  Assets folder). See `docs/migration/modules/diligentscript-unity.md`.

## Build/test boundary

This module has **no** dotnet project, NuGet package, or CI verification step in this landing
(it is a UPM source package, like Splines.Unity/Math.Unity/Logging.Unity/Profiling.Unity).
Its local validation is packaging structure, GUID uniqueness, provenance hashes
(`eng/import-module.py --verify`), and an external MSBuild compile-level check against the
Unity 7000.0.0a23 reference assemblies. Unity-side verification (editor compile, adapter
smoke tests, consumer install) is a pending owner action. Do not install a legacy Mono
`.unity` profile alongside this CoreCLR profile — they expose duplicate public types (none is
authored in this phase).