# MSDFV2.Unity — UPM adapter module (Unity 7 CoreCLR profile)

Port of the `MSDFV2.Unity` text-rendering adapter into a Git-installable UPM **source**
package, in the standard module layout:

```text
modules/MSDFV2.Unity/
├── migration.json                 # provenance: source pin, hashes, authored files
├── README.md                      # this file
└── src/
    └── com.hereticalsolutions.msdfv2.unity.coreclr/   # the actual UPM package root
        ├── package.json
        ├── LICENSE.md, README.md
        ├── Runtime.meta
        └── Runtime/               # asmdef + the 10 ported adapter sources (retained GUIDs)
            └── Heretical.MSDFV2.Unity.CoreCLR.asmdef
```

The UPM package root is the nested folder containing `package.json` — NOT the module folder —
so module documentation and provenance never mix into the published package payload.

## Distribution model (Option C: project-level NuGet first, then UPM adapter)

The agnostic MSDF core is NOT vendored and NOT a UPM dependency. The consuming project
installs the framework NuGet packages at the project level first (native MSBuild NuGet),
then this adapter:

- `HereticalSolutions.MSDF.Interfaces` `0.1.0-alpha.1`
- `HereticalSolutions.MSDF` `0.1.0-alpha.1`

The asmdef `precompiledReferences` (bare `.dll` names) resolve against the project-provided
DLLs via the generated ReferencePath bridge (`eng/unity-nuget-reference-path.py`;
`docs/migration/upm-distribution.md` §9). No NuGetForUnity TFM trimming, no runtime
downloads, no vendored DLLs (owner rule 2026-12-12, D-105).

## Provenance

- Source: `Assets/Scripts/Framework/MSDFV2.Unity/` at pin
  `e095e8099479b0028f83e968934f43380af4cd0d` (read-only). All 10 `.cs` files land
  **byte-identical** to the pin (zero source transforms — the generation namespace
  `HereticalSolutions.MSDF.V2.Unity` is preserved as authored); the 10 `.cs.meta` files
  retain their pinned Unity-generated GUIDs byte-identically. Authored files use
  deterministic path-based GUIDs from the projection tool's scheme
  (`eng/pack-unity-dependencies.py`); all GUIDs were verified unique across the product.
  See `docs/migration/modules/msdfv2-unity.md`.
- The source `MSDFV2.Unity.asmdef` is excluded (its references name the source project's
  `MSDFV2.Interfaces`/`MSDFV2` assemblies; the CoreCLR asmdef is authored fresh). The two
  shader assets under `Resources/` are **excluded** (the provenance tooling records only
  `.cs`/`.md` snapshots; `MSDFTextResources` degrades gracefully without them); landing the
  shaders is a follow-up owner decision.
- `MSDFV2.Unity.ImGui` (the sibling ImGui integration folder) is a SEPARATE candidate per
  the standing rule (ImGui Content/Renderer → `.IMGUI.Unity`); it is not imported here and
  none of the 10 landed files references it (verified: zero ImGui references in the scope).

## Build/test boundary

This module has **no** dotnet project, NuGet package, or CI verification step in this
landing (it is a UPM source package, like Math.Unity/Logging.Unity/FSM.Unity/
WorldStreaming.Unity). Its local validation is packaging structure, GUID uniqueness,
provenance hashes (`eng/import-module.py --verify`), and the Option-C bridge consistency
with the landed adapters. Unity-side verification (compile, EditMode run, consumer
install) is a pending owner action. Do not install a legacy Mono `.unity` profile
alongside this CoreCLR profile — they expose duplicate public types (none is authored in
this phase).