# Ozz.Unity — UPM adapter module (Unity 7 CoreCLR profile)

Port of the engine-boundary ozz-animation adapter (`Ozz.Unity`) into a
Git-installable UPM **source** package, in the standard module layout:

```text
modules/Ozz.Unity/
├── migration.json                 # provenance: source pin, hashes, authored files
├── README.md                      # this file
└── src/
    └── com.hereticalsolutions.ozz.unity.coreclr/   # the actual UPM package root
        ├── package.json
        ├── LICENSE.md, README.md
        ├── Runtime/               # asmdef + the 6 ported adapter sources (retained GUIDs)
        ├── Editor/                # asmdef + the 3 editor-tool sources (retained GUIDs)
        ├── Tests/EditMode/        # conversion + guard tests + test asmdef
        └── (folder .meta files)
```

The UPM package root is the nested folder containing `package.json` — NOT the module folder —
so module documentation and provenance never mix into the published package payload.

## Distribution model (Option C: project-level NuGet first, then UPM adapter)

The engine-independent core is NOT vendored and NOT a UPM dependency. The consuming project
installs `HereticalSolutions.Ozz` `0.1.0-alpha.1` (the `OzzC` bindings + runtime wrappers,
landed as `modules/Ozz` in the same batch) at the project level first (native MSBuild
NuGet), then this adapter. The asmdef `precompiledReferences` resolve against the
project-provided `HereticalSolutions.Ozz.dll` via the generated ReferencePath bridge
(`docs/migration/upm-distribution.md` section 9). No vendored DLLs, no runtime downloads
(owner rule 2026-12-12, D-105).

The compiled natives are deployed by the consuming project (linux-x64 at this snapshot;
the product tracks them under `lib/ozz/0.16.0/` with a §6.4 provenance manifest — they are
NOT carried in this package).

## Approval

Owner direction 2026-12-18, batch 10 UPM campaign re-run: *"Ozz.Unity — do it"* — an
explicit override of the ledger's earlier Hold disposition for this family. Decision ID
assigned at integration. Full audit history: `docs/migration/modules/ozz-unity.md`.

## Verification status

UPM packaging + local structural verification only (Unity MCP unavailable at landing).
Unity-side actions (editor import, asmdef resolution against the project-provided base
DLL, EditMode test execution, native preload deployment, a playback demo) are recorded
as PENDING OWNER in the module dossier.