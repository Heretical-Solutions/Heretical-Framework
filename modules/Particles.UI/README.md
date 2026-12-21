# Particles.UI — UPM adapter module (Unity 7 CoreCLR profile)

Port of the Dear ImGui debug UI of the Particles Unity family into a Git-installable
UPM **source** package — the optional ImGui satellite of the Particles Unity adapter
(owner decision 2026-12-19: the debug UI is a SEPARATE ImGui satellite so the
behaviour/Editor package stays ImGui-free; build unit 2 of the Particles companion
batch, after the merged #260 behaviour + Editor unit at `origin/master` `c0743b07`;
mirrors the landed `Audio.ControlBoard.Unity` vs `Audio.ControlBoard.Unity.ImGui` and
`MSDF.Unity` vs `MSDF.Unity.ImGui` splits):

```text
modules/Particles.UI/
├── migration.json                 # provenance: source pin, hashes, authored files
├── README.md                      # this file
└── src/
    └── com.hereticalsolutions.particles.ui.coreclr/   # UPM package root
        ├── package.json
        ├── LICENSE.md, README.md
        ├── Runtime.meta
        └── Runtime/               # asmdef + the ported panel + worldspace renderer
            ├── ParticleSystemContent.cs
            ├── ParticleSystemWorldspaceRenderer.cs
            └── Heretical.Particles.UI.CoreCLR.asmdef
```

The UPM package root is the nested folder containing `package.json` — NOT the module
folder — so module documentation and provenance never mix into the published package
payload.

## Distribution model (Option C: project-level NuGet first, then UPM adapter)

The agnostic Particles contracts are NOT vendored and NOT a NuGet-backed UPM dependency.
The consuming project installs the framework NuGet packages at the project level first
(native MSBuild NuGet), then this adapter:

- `HereticalSolutions.Particles.Interfaces` `0.1.0-alpha.1`
- `HereticalSolutions.Logging.Interfaces` `0.1.0-alpha.1` (genuinely consumed — the
  panel's optional `ILogger`; unlike the ImGui-free behaviour family, which dropped it)
- `ImGui.NET` (via the `HereticalSolutions.DearImGui` closure the co-install adapter
  brings in)

This package declares two co-install UPM dependencies —
`com.hereticalsolutions.particles.unity.coreclr` (the #260 behaviour assembly the panel
drives) and `com.hereticalsolutions.dearimgui.unity.coreclr` (the Dear ImGui drawable /
worldspace-renderer hosts) — because the asmdef references both assemblies. The asmdef
`precompiledReferences` (bare `.dll` names) resolve against the project-provided DLLs via
the generated ReferencePath bridge (`eng/unity-nuget-reference-path.py`;
`docs/migration/upm-distribution.md` §9). No NuGetForUnity TFM trimming, no runtime
downloads, no vendored DLLs (owner rule 2026-12-12, D-105).

The concrete core `HereticalSolutions.Particles.dll` is deliberately NOT referenced by
this satellite: a body-level census proves the UI news no concrete core type (it consumes
the behaviour + the Interfaces contracts only — D-005 minimal closure, mirroring the
render driver's drop). The core remains a project-level requirement of the behaviour
assembly, which this satellite references.

## Provenance

- Source: `Assets/Scripts/Framework/Particles.UI/` at pin
  `e095e8099479b0028f83e968934f43380af4cd0d` (read-only). Both `.cs` files land
  **byte-identical** (the source family `Heretical.Particles.UI` carries no generation
  token — D-015-clean, verified by token-level census), and their `.cs.meta` files retain
  the pinned Unity-generated GUIDs byte-identically. Authored files use deterministic
  path-based GUIDs from the projection tool's scheme (`eng/pack-unity-dependencies.py`);
  all GUIDs were verified unique across the product. See
  `docs/migration/modules/particles-ui.md`.
- The source `Particles.UI.asmdef` is excluded (its references name the source project's
  assemblies, including the legacy `Core` umbrella which is dropped and the concrete core
  which is body-level vestigial for the UI; the CoreCLR asmdef is authored fresh). Its
  GUID is never reused — the same exclusion the sibling Particles adapter records.
- The `Assets/Scripts/Framework/Particles.UI.meta` family-root folder sidecar is excluded
  (the module folder carries its own identity).
- The remaining Particles source families land elsewhere: `Particles/` +
  `Particles.Interfaces/` are the merged engine-free NuGet modules; `Particles.Unity/` +
  `Particles.Unity.Editor/` + `Particles.Rendering.Unity/` are the merged #259/#260
  behaviour/Editor/render-driver adapter (`modules/Particles.Rendering.Unity`, this
  satellite's co-install sibling); `Particles.Unity/Samples/` is deferred to a separate
  `.Sample` module.

## Build/test boundary

This module has **no** dotnet project, NuGet package, or CI verification step in this
landing (it is a UPM source package, like the landed adapters). Its local validation is
packaging structure, GUID uniqueness, provenance hashes
(`eng/import-module.py --verify`), an external compile-level check with D-111 control
compiles, and the Option-C bridge consistency with the landed adapters. Unity-side
verification (compile, a runtime ImGui host smoke test of the debug panel, consumer
install) is a pending owner action. Do not install a legacy Mono `.unity` profile
alongside this CoreCLR profile — they expose duplicate public types (none is authored in
this phase).