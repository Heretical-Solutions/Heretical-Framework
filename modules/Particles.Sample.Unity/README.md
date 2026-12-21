# Particles.Sample.Unity — UPM sample module (Unity 7 CoreCLR profile)

The runtime demo of the Particles Unity family, packaged as a Git-installable UPM
**source** package in the standard module layout:

```text
modules/Particles.Sample.Unity/
├── migration.json                 # provenance: ported files, authored files, exclusions
├── README.md                      # this file
└── src/
    └── com.hereticalsolutions.particles.sample.unity.coreclr/   # UPM package root
        ├── package.json
        ├── LICENSE.md, README.md
        ├── Runtime.meta
        └── Runtime/               # asmdef + the single ported sample
            ├── Heretical.Particles.Sample.Unity.CoreCLR.asmdef
            └── ParticleDemoBehaviour.cs
```

The UPM package root is the nested folder containing `package.json` — NOT the module
folder — so module documentation and provenance never mix into the published package
payload.

## What it is

`ParticleDemoBehaviour` (namespace `HereticalSolutions.Particles.Unity.Samples`,
`[AddComponentMenu("Particles/Samples/Particle Demo")]`) is a minimal sample MonoBehaviour
that creates three hard-coded particle systems at runtime (fountain / drift / burst) and
exercises the PUBLIC API of `ParticleSystemBehaviour` — `Configure`/`Play`/`Pause`/
`Stop`/`Rewind`/`Settings`/`State` — as consumer-style glue. It was deferred out of the
#260 behaviour landing (recorded there in `excludedPaths` as a deferral, owner decision
2026-12-19) and lands here as the separate `.Sample` module that deferral named.

## Relationship to the behaviour package

This package co-installs `com.hereticalsolutions.particles.unity.coreclr`
(`0.1.0-alpha.1`, the #260 behaviour adapter) as an exact-version UPM dependency — the
satellite pattern (`MSDF.Unity.ImGui` → `MSDF.Unity`, `Audio.ControlBoard.Unity.ImGui` →
base adapter). The demo consumes only the behaviour's public API and the landed
`HereticalSolutions.Particles.Interfaces` DTOs; the concrete core
`HereticalSolutions.Particles.dll` is body-level vestigial for the demo and is NOT in
the asmdef's `precompiledReferences` (D-005/D-111, control-compile-verified — see
`migration.json`).

The package is **ImGui-free**; the Dear ImGui debug UI remains a separate satellite in a
later batch.

Provenance and verification detail: `migration.json` and
`docs/migration/modules/particles-sample-unity.md`.