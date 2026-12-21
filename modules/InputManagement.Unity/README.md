# InputManagement.Unity — UPM adapter module (Unity 7 CoreCLR profile)

Port of the Unity-facing input-management integration (`Input managementV2.Unity`) into a
Git-installable UPM **source** package, in the standard module layout:

```text
modules/InputManagement.Unity/
├── migration.json                 # provenance: source pin, hashes, authored files
├── README.md                      # this file
└── src/
    └── com.hereticalsolutions.inputmanagement.unity.coreclr/   # the actual UPM package root
        ├── package.json
        ├── LICENSE.md, README.md
        ├── Runtime/               # asmdef + the 5 ported adapter sources (retained GUIDs)
        │   ├── Backend/           # legacy + Input System backends, detector, factory
        │   └── Host/              # InputManagerHost MonoBehaviour scene host
        └── (folder .meta files)
```

The UPM package root is the nested folder containing `package.json` — NOT the module folder —
so module documentation and provenance never mix into the published package payload.

## Distribution model (Option C: project-level NuGet first, then UPM adapter)

The engine-independent input-management core is NOT vendored and NOT a NuGet dependency of this
package. The consuming project installs the NuGet packages at the project level first (native
MSBuild NuGet), then this adapter:

- `HereticalSolutions.InputManagement.Interfaces` `0.1.0-alpha.1`
- `HereticalSolutions.InputManagement` `0.1.0-alpha.1`
- `HereticalSolutions.InputManagement.Silk` `0.1.0-alpha.1` (brings its transitive
  `Silk.NET.SDL` closure)
- `HereticalSolutions.Logging.Interfaces` `0.1.0-alpha.1`

The one UPM-to-UPM dependency — `com.hereticalsolutions.logging.unity.coreclr`
`0.1.0-alpha.1`, for the `LoggerFactoryUnity` debug logger the scene host builds — is declared
in `package.json` per the landed Physics.Jolt.Unity co-install pattern; the consumer supplies it
by Git URL or embed (UPM resolves version dependencies only from a registry or an embedded
package).

The asmdef `precompiledReferences` (bare `.dll` names) resolve against the project-provided
DLLs via the generated ReferencePath bridge (`eng/unity-nuget-reference-path.py`;
`docs/migration/upm-distribution.md` §9). No NuGetForUnity TFM trimming, no runtime downloads,
no vendored DLLs (owner rule 2026-12-12, D-105).

## Provenance

- Source: `Assets/Scripts/Framework/Input managementV2.Unity/` at pin
  `e095e8099479b0028f83e968934f43380af4cd0d` (read-only). The five `.cs` files carry the
  D-015 generation-suffix strip (`HereticalSolutions.InputManagement.V2.Unity` →
  `HereticalSolutions.InputManagement.Unity`; `UnityInputBackendV2` → `UnityInputBackend`;
  `UnityInputSystemBackendV2` → `UnityInputSystemBackend`; landed-core references retargeted to
  the unversioned landed API `InputManager` / `Silk.SilkSDLInputBackend`) and the D-049
  generation-vocabulary cleanup in class docs and two log messages. The retained `.cs.meta`
  files and the `Backend.meta`/`Host.meta` folder sidecars keep their pinned Unity-generated
  GUIDs; authored files use deterministic path-based GUIDs from the projection tool's scheme
  (`eng/pack-unity-dependencies.py`); all GUIDs were verified unique across the product.
- The source folder carries no asmdef at the pin (its code compiled into the discarded `Core`
  umbrella); the runtime asmdef `Heretical.InputManagement.Unity.CoreCLR` is authored fresh.
  `Unity.InputSystem` is deliberately not referenced — the guarded Input System backend is
  dormant in the shipped configuration (the source project carries no Input System package at
  the pin). See `docs/migration/modules/inputmanagement-unity.md`.
- Excluded: `PROGRESS.md` (process document) and the Framework-level
  `Input managementV2.Unity.meta` sidecar. See `docs/migration/modules/inputmanagement-unity.md`.

## Build/test boundary

This module has **no** dotnet project, NuGet package, or CI verification step in this landing
(it is a UPM source package, like Math.Unity/Logging.Unity/FSM.Unity/WorldStreaming.Unity/
Physics.Jolt.Unity). Its local validation is packaging structure, GUID uniqueness, provenance
hashes (`eng/import-module.py --verify`), and the Option-C bridge consistency with the landed
adapters. Unity-side verification (compile, scene-host smoke run, consumer install, Silk SDL
gamepad path) is a pending owner action. Do not install a legacy Mono `.unity` profile
alongside this CoreCLR profile — they expose duplicate public types (none is authored in this
phase).