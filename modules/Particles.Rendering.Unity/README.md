# Particles.Rendering.Unity — UPM adapter module (Unity 7 CoreCLR profile)

The **Particles Unity adapter** for the landed engine-independent
`HereticalSolutions.Particles` core — the CPU-expand render driver, the Unity
authoring/inspector surface (behaviour + parameter mirrors), and the editor tooling —
packaged as a Git-installable UPM **source** package in the standard module layout:

```text
modules/Particles.Rendering.Unity/
├── migration.json                 # provenance: imported ports + authored packaging, scope decisions
├── README.md                      # this file
└── src/
    └── com.hereticalsolutions.particles.unity.coreclr/   # UPM package root
        ├── package.json
        ├── LICENSE.md, README.md
        ├── Runtime.meta
        ├── Runtime/                          # render-driver assembly (Heretical.Particles.Rendering.Unity.CoreCLR)
        │   ├── Heretical.Particles.Rendering.Unity.CoreCLR.asmdef
        │   ├── UnityParticleMeshRenderer.cs
        │   └── UnityParticleMaterialRegistry.cs
        ├── Runtime/Behaviour.meta
        ├── Runtime/Behaviour/                # behaviour assembly (Heretical.Particles.Unity.CoreCLR)
        │   ├── Heretical.Particles.Unity.CoreCLR.asmdef
        │   ├── ParticleSystemBehaviour.cs
        │   ├── Parameters.meta
        │   └── Parameters/
        │       ├── MinMaxCurveField.cs
        │       ├── MinMaxCurveFieldMode.cs
        │       ├── MinMaxGradientField.cs
        │       ├── MinMaxGradientFieldMode.cs
        │       └── ParticleParameterConverter.cs
        ├── Editor.meta
        └── Editor/                           # editor assembly (Heretical.Particles.Unity.Editor.CoreCLR)
            ├── Heretical.Particles.Unity.Editor.CoreCLR.asmdef
            ├── ParticleEditModePreview.cs
            └── ParticleSystemBehaviourEditor.cs
```

The UPM package root is the nested folder containing `package.json` — NOT the module
folder — so module documentation and provenance never mix into the published package
payload.

The landed core simulates and emits render commands through the
`IParticleRenderCommandBuffer` seam but ships **no renderer** (`NullParticleRenderSink`
is its headless default). This adapter is the renderer plus the in-framework pump:
`UnityParticleMeshRenderer` consumes the core's CPU-expanded vertex/index stream into a
reused dynamic `Mesh` drawn with `Graphics.DrawMesh` (universal Built-in+SRP path),
`UnityParticleMaterialRegistry` resolves the engine-agnostic material/texture/mesh handles
into real Unity assets (and serves as the `IParticleMeshProvider` for mesh-mode
rendering), and `ParticleSystemBehaviour` owns a `ParticleSystemInstance`, pumps it, and
drives the renderer from the scene.

## Scope

The render driver landed first (PR #259, merged 2026-12-19) as the priority so particles
can actually draw in the new ecosystem. This unit extends the same package with the
authoring/inspector surface and the editor tooling, per the owner decisions of
2026-12-19:

- **Ported now** (this unit): the `Particles.Unity` behaviour family
  (`ParticleSystemBehaviour` + the 5 `Parameters/` files) and the `Particles.Unity.Editor`
  family (`ParticleEditModePreview` + `ParticleSystemBehaviourEditor`). The behaviour joins
  the render-driver package as a second runtime assembly; the editor joins as the Editor
  assembly — the `Audio.ControlBoard.Unity` Runtime+Editor-in-one-package shape.
- **Deferred** (later batches): the source demo `Samples/ParticleDemoBehaviour.cs` (to
  land as a separate `.Sample` module) and the `Particles.UI` Dear ImGui debug panel (this
  package stays ImGui-free; the debug UI is a separate satellite).

The dependency direction is companion → render driver: the behaviour and editor consume
the render driver, never the reverse.

## Distribution model (Option C: project-level NuGet first, then UPM adapter)

The engine-independent particle core is NOT vendored and NOT a NuGet-backed UPM
dependency. The consuming project installs the framework NuGet packages at the project
level first (native MSBuild NuGet), then this adapter:

- `HereticalSolutions.Particles` `0.1.0-alpha.1`
- `HereticalSolutions.Particles.Interfaces` `0.1.0-alpha.1`

This package declares **no** UPM dependencies. The asmdef `precompiledReferences` (bare
`.dll` names) resolve against the project-provided DLLs via the generated ReferencePath
bridge (`eng/unity-nuget-reference-path.py`; `docs/migration/upm-distribution.md` §9).
No NuGetForUnity TFM trimming, no runtime downloads, no vendored DLLs, no natives
(owner rule 2026-12-12, D-105).

The render-driver assembly's only `precompiledReference` is
`HereticalSolutions.Particles.Interfaces.dll` — its body-level census shows it consumes
only Interfaces types, and the source asmdef's `Heretical.Particles` reference is
body-level vestigial and was dropped (D-111). The behaviour and editor assemblies
additionally reference the concrete core `HereticalSolutions.Particles.dll` — they
construct `ParticleSystemInstance` directly (the behaviour in `ParticleSystemBehaviour`,
the preview in `ParticleEditModePreview`), so the core reference is genuinely required
there (D-111 control-compile proven). The source behaviour asmdef's `Core` umbrella and
`Heretical.Logging.Interfaces` references are dropped (zero body consumption; the lone
"ImGui" token is a `///` comment).

## Provenance

- The render driver's two `.cs` bodies + `.cs.meta` (landed in PR #259) and this unit's
  eight ported `.cs` bodies (`ParticleSystemBehaviour`, the 5 `Parameters/` files,
  `ParticleEditModePreview`, `ParticleSystemBehaviourEditor`) + their `.cs.meta` files and
  the `Parameters.meta` folder sidecar are imported **byte-identical** to the pin
  `e095e809` (source `sha256` == target `sha256` for every entry); the pinned
  Unity-generated GUIDs are retained. The source is unversioned (no D-015 strip needed);
  the namespaces `HereticalSolutions.Particles.Rendering.Unity`,
  `HereticalSolutions.Particles.Unity`, and `HereticalSolutions.Particles.Unity.Editor`
  are preserved.
- The remaining files are **authored** (package.json, LICENSE.md, package/module READMEs,
  the three CoreCLR asmdefs, deterministic `.meta` sidecars). Authored files use
  deterministic path-based GUIDs from the projection tool's scheme
  (`eng/pack-unity-dependencies.py`: `sha256('HereticalSolutions.UPM:<package>:<path>')[:32]`);
  all GUIDs were verified unique across the product. The excluded source asmdef GUIDs
  (`Particles.Unity`, `Particles.Unity.Editor`) and the demo's GUID are never reused.
- The source behaviour asmdef referenced `Heretical.Particles.Interfaces`,
  `Heretical.Particles`, `Heretical.Particles.Rendering.Unity`, `Core`, and
  `Heretical.Logging.Interfaces`; the Interfaces + core map to landed NuGet assemblies
  (the core is kept for the behaviour/editor, dropped for the render driver), the render
  driver reference is corrected to the landed assembly name
  `Heretical.Particles.Rendering.Unity.CoreCLR` (the source's
  `Heretical.Particles.Rendering.Unity` would not resolve), and `Core` +
  `Heretical.Logging.Interfaces` are dropped (zero body consumption). No Unity.Mathematics
  usage in the ported bodies. See `migration.json` and the dossier.

## Build/test boundary

This module has **no** dotnet project, NuGet package, or CI verification step in this
landing (it is a UPM source package, like the landed adapters). Its local validation is
packaging structure, GUID uniqueness, JSON validity, asmdef-reference mapping, a
token-level generation-suffix residue check, and an external compile-level check against
the Unity 7000.0.0a23 reference assemblies + the landed Particles DLLs (with control
compiles per D-111). Unity-side verification (editor compile, behaviour/inspector smoke
tests, render smoke test — particles actually drawing, Git-URL consumer install) is a
pending owner action — see `migration.json` and the dossier. Do not install a legacy Mono
`.unity` profile alongside this CoreCLR profile.