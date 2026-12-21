# com.hereticalsolutions.particles.ui.coreclr

Unity 7 CoreCLR profile adapter for the Heretical Framework particle system stack —
the optional Dear ImGui debug UI satellite of the Particles Unity family (owner decision
2026-12-19: the debug UI is a separate ImGui satellite so the behaviour/Editor package
`com.hereticalsolutions.particles.unity.coreclr` stays ImGui-free; build unit 2 of the
Particles companion batch).

- Ported from `Assets/Scripts/Framework/Particles.UI/` at source pin
  `e095e8099479b0028f83e968934f43380af4cd0d` (2 `.cs` files); both land **byte-identical**
  (the source family `Heretical.Particles.UI` carries no generation token — D-015-clean),
  and their `.cs.meta` files retain the pinned Unity-generated GUIDs byte-identically. See
  `docs/migration/modules/particles-ui.md`.
- Runtime assembly: `Heretical.Particles.UI.CoreCLR` (source family verbatim + the
  CoreCLR profile segment per the D-095/D-110 convention; rootNamespace
  `HereticalSolutions.Particles.UI`).
- Supported runtime: Unity 7000.0 CoreCLR editor (net10.0 dependency profile).

## Dependencies and provenance (Option-C native-NuGet recipe)

This package declares **no** NuGet-backed UPM dependencies and vendors **no** DLLs. The
consuming project provides the framework packages at the project level first, then
installs this adapter, and the assembly definition's `precompiledReferences` resolve
against the project-provided DLLs through the generated `ReferencePath` bridge. See
`docs/migration/upm-distribution.md` §9 and decision D-105.

Required project-level NuGet packages (installed by the consuming project before this
adapter):

- `HereticalSolutions.Particles.Interfaces` `0.1.0-alpha.1` (`net10.0`) —
  `IParticleSystemInstance`, `IParticleSystemStats`, `ParticlePlaybackState`, and the
  settings DTOs the panel reads.
- `ImGui.NET` — the Dear ImGui binding; arrives through the `HereticalSolutions.DearImGui`
  `0.1.0-alpha.1` dependency closure (exact pin `1.91.6.1`), which the co-install adapter
  below brings in.
- `HereticalSolutions.Logging.Interfaces` `0.1.0-alpha.1` (`net10.0`) — `ILogger`, the
  panel's optional logger (genuinely consumed by the UI; unlike the ImGui-free behaviour
  family, which dropped it).

Declared co-install UPM dependencies (the asmdef references their assemblies):

- `com.hereticalsolutions.particles.unity.coreclr` `0.1.0-alpha.1` — the Particles Unity
  adapter (`ParticleSystemBehaviour`, the authoring surface the panel drives).
- `com.hereticalsolutions.dearimgui.unity.coreclr` `0.1.0-alpha.1` — the Dear ImGui
  adapter (`IImGuiWindowDrawable`, `EImGuiRenderMode`, `AImGuiWorldspaceGPURenderer`,
  the render hosts).

Runtime `precompiledReferences`: `HereticalSolutions.Particles.Interfaces.dll`,
`ImGuiNET.dll`, `HereticalSolutions.Logging.Interfaces.dll`. The bare `ImGuiNET.dll`
name follows the landed DearImGui sibling's spelling (the ImGui.NET package file is
`ImGui.NET.dll`; the ReferencePath bridge matches case/punctuation-insensitively).
The concrete core `HereticalSolutions.Particles.dll` is deliberately **not** referenced:
a body-level census proves the UI consumes no core-implementation type (it binds the
behaviour and the Interfaces contracts only — the D-005 minimal closure, mirroring the
render driver's drop). After the project-level restore, run the consuming project's
`eng/unity-nuget-reference-path.py` generator so the bridge emits the matching
`ReferencePath` entries.

## Scope

The adapter ports the two `Particles.UI` source files:

- `ParticleSystemContent` — the Dear ImGui debug panel (POCO over
  `ParticleSystemBehaviour`, hosted via any `IImGuiWindowDrawable` host): a playback-state
  header with pulse color and instance time, transport buttons (Play / Pause / Resume /
  Stop / Rewind / Step 1/60 with a rewind-time drag field), a live stats block (alive,
  spawned/tick, killed/tick, overflow, pool capacity/bytes, ticks simulated, last-tick
  microseconds), and collapsible module foldouts reporting each settings module's enabled
  state with a detail line.
- `ParticleSystemWorldspaceRenderer` — the worldspace GPU renderer component that hosts
  the panel: ensures a `ParticleSystemBehaviour` exists on the scene (finding or creating
  one on Awake) and wires the panel to it, disposing the content on destroy.

## Tests

EditMode tests are pending; a Git- or registry-installed package's EditMode tests
compile only when the consuming project lists the package under `"testables"` in
`Packages/manifest.json`, and they require the Unity editor to run. The source pin
carries no tests for this family.

## License

MIT. See `LICENSE.md`.