# Networking.FileTransfer.Unity — UPM adapter module (Unity 7 CoreCLR profile)

Port of the Unity-facing file-transfer integration (`Networking.FileTransferV2.Unity`) into a
Git-installable UPM **source** package, in the standard module layout:

```text
modules/Networking.FileTransfer.Unity/
├── migration.json                 # provenance: source pin, hashes, authored files
├── README.md                      # this file
└── src/
    └── com.hereticalsolutions.networking.filetransfer.unity.coreclr/   # the actual UPM package root
        ├── package.json
        ├── LICENSE.md, README.md
        ├── Runtime/               # runtime asmdef + the 7 ported runtime sources (retained GUIDs)
        ├── Editor/                # editor asmdef + the 2 editor sources (retained GUIDs)
        └── (folder .meta files)
```

The UPM package root is the nested folder containing `package.json` — NOT the module folder —
so module documentation and provenance never mix into the published package payload.

## Distribution model (Option C: project-level NuGet first, then UPM adapter)

The engine-independent file-transfer core is NOT vendored and NOT a NuGet dependency of this
package. The consuming project installs the NuGet packages at the project level first (native
MSBuild NuGet), then this adapter:

- `HereticalSolutions.Networking.FileTransfer.Interfaces` `0.1.0-alpha.1`
- `HereticalSolutions.Networking.FileTransfer` `0.1.0-alpha.1`
- `HereticalSolutions.Logging.Interfaces` `0.1.0-alpha.1`

This package declares **no** UPM co-install dependency (none of these bodies builds a
`LoggerFactoryUnity` logger — loggers are injected). The asmdef `precompiledReferences` (bare
`.dll` names) resolve against the project-provided DLLs via the generated ReferencePath bridge
(`eng/unity-nuget-reference-path.py`; `docs/migration/upm-distribution.md` §9). No
NuGetForUnity TFM trimming, no runtime downloads, no vendored DLLs (owner rule 2026-12-12,
D-105).

## Provenance

- Source: `Assets/Scripts/Framework/Networking.FileTransferV2.Unity/` at pin
  `e095e8099479b0028f83e968934f43380af4cd0d` (read-only). The nine `.cs` files carry the D-015
  generation-suffix strip (namespace `HereticalSolutions.Networking.FileTransfer.V2.Unity` →
  `HereticalSolutions.Networking.FileTransfer.Unity`, matching the landed engine-independent
  package) and the D-049 cleanup of the "(V2)" component-menu/MenuItem/window-title text and
  the family-name doc reference. The PlayerPrefs settings key prefix
  `Heretical.FileTransferV2.Settings.` is a runtime persistence key (behavior) and is retained
  verbatim — the sole generation-suffix literal in the payload (disclosed exception). The
  retained `.cs.meta` files and the `Editor.meta` folder sidecar keep their pinned
  Unity-generated GUIDs; authored files use deterministic path-based GUIDs from the projection
  tool's scheme (`eng/pack-unity-dependencies.py`); all GUIDs were verified unique across the
  product.
- Both source asmdefs are excluded and the Runtime/Editor CoreCLR asmdefs are authored fresh
  (the source asmdefs reference the discarded `Core` umbrella and source-project assembly
  names). See `docs/migration/modules/networking-filetransfer-unity.md`.
- Excluded: `UI.meta` (no successor folder), the Framework-level
  `Networking.FileTransferV2.Unity.meta` sidecar, and `Networking.FileTransferV2.Tests`
  (separate folder). See the dossier.

## Build/test boundary

This module has **no** dotnet project, NuGet package, or CI verification step in this landing
(it is a UPM source package, like Math.Unity/Logging.Unity/FSM.Unity/WorldStreaming.Unity/
Physics.Jolt.Unity). Its local validation is packaging structure, GUID uniqueness, provenance
hashes (`eng/import-module.py --verify`), and the Option-C bridge consistency with the landed
adapters. Unity-side verification (compile, scene-host smoke run, editor window flow, consumer
install) is a pending owner action. Do not install a legacy Mono `.unity` profile alongside
this CoreCLR profile — they expose duplicate public types (none is authored in this phase).