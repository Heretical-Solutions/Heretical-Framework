# Linter.Unity — UPM adapter module (Unity 7 CoreCLR profile)

Port of the `Linter.Unity` selective-lint editor tooling into a Git-installable UPM
**source** package, in the standard module layout:

```text
modules/Linter.Unity/
├── migration.json                 # provenance: source pin, hashes, authored files
├── README.md                      # this file
└── src/
    └── com.hereticalsolutions.linter.unity.editor/   # the actual UPM package root
        ├── package.json
        ├── LICENSE.md, README.md
        ├── Editor.meta
        └── Editor/                # asmdef + the 2 migrated editor sources (retained GUIDs)
            └── Heretical.Linter.Unity.CoreCLR.asmdef
```

The UPM package root is the nested folder containing `package.json` — NOT the module
folder — so module documentation and provenance never mix into the published package
payload.

## Naming

The module folder keeps the family-inventory canonical family name `Linter.Unity`
(the source folder `Assets/Scripts/Framework/Linter.Unity/` is entirely editor-only —
its single asmdef declares `includePlatforms: ["Editor"]` — so there is no separate
runtime sibling). The package id follows the landed **editor-sibling** convention with
**no profile suffix** (`com.hereticalsolutions.linter.unity.editor`, like
`com.hereticalsolutions.persistence.unity.editor` /
`com.hereticalsolutions.worldstreaming.unity.editor`); the assignment's illustrative
`...linter.unity.coreclr` example was corrected against that convention (the
`.coreclr` suffix marks runtime adapters — `modules/ScreenRecording.Unity`,
`modules/WorldStreaming.Unity` — not editor packages). The assembly keeps the
`Heretical.<Folder>.CoreCLR` shape: `Heretical.Linter.Unity.CoreCLR`.

## Distribution model (Option C: project-provided DLLs)

The editor bodies depend on the landed engine-independent stack. The asmdef
`precompiledReferences` (bare `.dll` names) resolve against the project-provided DLLs
via the generated ReferencePath bridge (`eng/unity-nuget-reference-path.py`;
`docs/migration/upm-distribution.md` §9). No vendored DLLs (owner rule 2026-12-12,
D-105). Two UPM runtime-adapter co-installs are declared package dependencies and
referenced by the asmdef: `com.hereticalsolutions.logging.unity.coreclr`
(`LoggerFactoryUnity`) and `com.hereticalsolutions.persistence.unity.coreclr`
(`FileAtApplicationDataPathSettings`).

## Provenance

- Source: `Assets/Scripts/Framework/Linter.Unity/Editor/` at pin
  `e095e8099479b0028f83e968934f43380af4cd0d` (read-only). `SelectiveLinterWindow.cs`
  lands byte-identical; `LinterInvoker.cs` is reworked onto the landed
  Persistence/Logging APIs under the owner's 2026-12-21 bounded-rework decision (the
  dead `#if PERSISTENCE_V3` branch is removed — `PERSISTENCE_V3` was never defined at
  the pin and the landed product has no V3-suffixed surface). The two `.cs.meta`
  files retain their pinned Unity-generated GUIDs byte-identically. Authored metas use
  the deterministic path-based GUID scheme
  (`sha256("HereticalSolutions.UPM:<upm-name>:<package-relative-path>")[:32]`,
  `eng/pack-unity-dependencies.py`); all GUIDs verified unique across the product.
  See `docs/migration/modules/linter-unity.md`.
- The source `Linter.Unity.Editor.asmdef` is excluded (its references name the
  source project's assemblies — the discarded `Core` umbrella and
  `Heretical.Logging.Interfaces`; the CoreCLR asmdef is authored fresh against the
  landed assembly names).

## Build/test boundary

This module has **no** dotnet project, NuGet package, or CI verification step in this
landing (it is a UPM source package, like the sibling editor adapters). Its local
validation is packaging structure, GUID uniqueness, provenance hashes
(`eng/import-module.py --verify`), and the Option-C bridge consistency, plus a
reference-assembly compile probe of the adapter bodies against the landed closure.
Unity-side verification (compile, menu smoke, consumer install) is a pending owner
action; the `com.hereticalsolutions.persistence.unity.coreclr` co-install carries a
pre-existing cross-assembly compile defect documented in the dossier (residual, owner
fix required before the Unity compile can pass).