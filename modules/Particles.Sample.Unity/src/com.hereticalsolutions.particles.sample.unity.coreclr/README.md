# com.hereticalsolutions.particles.sample.unity.coreclr

Unity 7 CoreCLR sample package for the Heretical Framework particle system stack — the
runtime demo of the Particles Unity family.

- Runtime assembly: `Heretical.Particles.Sample.Unity.CoreCLR`; namespace
  `HereticalSolutions.Particles.Unity.Samples`.
- Supported runtime: Unity 7000.0 CoreCLR editor (net10.0 dependency profile).
- The package is ImGui-free; the Dear ImGui debug UI is a separate satellite in a
  later batch.

## Usage

Add `ParticleDemoBehaviour` (Components → Particles → Samples → Particle Demo) to an
empty GameObject in a scene with a camera and press Play. On start it creates three
particle systems through the public `ParticleSystemBehaviour` API:

- **Fountain** — a rising cone emitter at the origin (plays on start).
- **Drift** — a slow drifting sphere field at (3, 1, 0) (plays, then pauses).
- **Burst** — a sphere emitter at (-3, 0, 0) with a scheduled burst
  (`ParticleBurst(0f, 200)`), stopped until re-fired.

Number keys toggle the effects while playing:

- `1` — toggle the fountain.
- `2` — toggle the drift field.
- `3` — re-fire the burst (`Rewind(0f)` + `Play()`, re-running the burst schedule
  deterministically).

The demo builds each system's `ParticleSystemSettings` DTO in code (`MinMaxCurve`,
`MinMaxGradient`, shape, simulation space) and applies it via `Configure()`, which
rebuilds the live instance — demonstrating runtime configuration from code and the
explicit transport verbs (`Play`/`Pause`/`Stop`/`Rewind`) rather than inspector-only
configuration.

## Dependencies and provenance (Option-C recipe)

This package co-installs the behaviour adapter
`com.hereticalsolutions.particles.unity.coreclr` (exact version `0.1.0-alpha.1`),
which provides `ParticleSystemBehaviour` and the render driver. The behaviour adapter
declares no NuGet-backed UPM dependencies because UPM packages cannot resolve their own
dependencies, so the consuming project installs the `HereticalSolutions.Particles` and
`HereticalSolutions.Particles.Interfaces` NuGet packages (0.1.0-alpha.1, net10.0) at the
project level FIRST, then installs this package (Git URL or registry — the behaviour
adapter is pulled in automatically as a UPM dependency), then runs the consuming
project's `eng/unity-nuget-reference-path.py` generator so the asmdef's bare
precompiledReference (`HereticalSolutions.Particles.Interfaces.dll`) resolves against
the project-provided DLLs via the generated ReferencePath bridge.

No vendored DLLs, no natives. Full distribution procedure: the development repository's
`docs/migration/upm-distribution.md`.