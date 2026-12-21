# Profiling.Unity — UPM adapter module (Unity 7 CoreCLR profile)

Port of the Unity profiling adapter (`ProfilingV2.Unity`, 5 source files; all 5 landed —
the first 3 in the original UPM landing, `ProfilingBootstrap` + `TracyDiagnostics` in the
DeepProfiling bootstrap extension) into a Git-installable UPM **source** package, in the
standard module layout:

```text
modules/Profiling.Unity/
├── migration.json                 # provenance: source pin, hashes, authored files
├── README.md                      # this file
└── src/
    └── com.hereticalsolutions.profiling.unity.coreclr/   # the actual UPM package root
        ├── package.json
        ├── LICENSE.md, README.md
        ├── Runtime/               # asmdef + the 5 ported sources (retained GUIDs)
        └── (folder .meta files)
```

The UPM package root is the nested folder containing `package.json` — NOT the module folder —
so module documentation and provenance never mix into the published package payload.

## Distribution model (Option C: project-level NuGet first, then UPM adapter)

The agnostic packages are NOT vendored and NOT UPM dependencies. The consuming project
installs the framework NuGet packages at the project level first (native MSBuild NuGet),
then this adapter:

- `HereticalSolutions.Profiling.Interfaces` `0.1.0-alpha.1` (compile: marker/session contracts)
- `HereticalSolutions.Profiling.Backends.Tracy` `0.1.0-alpha.1` (compile: TracyNative interop)
- `HereticalSolutions.Profiling` `0.1.0-alpha.1` (compile: session creation via
  `ProfilerSessionFactory` — a compile reference of this assembly since the bootstrap landed)
- `HereticalSolutions.Profiling.DeepProfiling` `0.1.0-alpha.1` (compile: deep-profiling
  runtime wiring — `DeepProfileRuntime` / `DeepProfileWeaverRuntime`)

The asmdef `precompiledReferences` (bare `.dll` names) resolve against the project-provided
DLLs via the generated ReferencePath bridge (`eng/unity-nuget-reference-path.py`;
`docs/migration/upm-distribution.md` §9). No NuGetForUnity TFM trimming, no runtime downloads,
no vendored DLLs (owner rule 2026-12-12, D-105).

Composition: `ProfilerSessionFactory.Create()` registers only the aggregate backend; the
source family's factory-side Tracy auto-registration does not exist in the product. The
landed `ProfilingBootstrap` therefore composes Tracy explicitly through the session's own
seam — `session.AddBackend(new TracyBackend())` immediately after session creation.
Consumers creating their own sessions register the backends they want the same way (see
`docs/migration/modules/profiling.md`).

## Scope

All 5 source files landed: `PlayerLoopProfiler`, `TracyFrameImage`, `TracyLogCapture`,
`ProfilingBootstrap`, `TracyDiagnostics`. The last two were gated in the original landing
on the unlanded `ProfilingV2.DeepProfiling` family and the factory composition rewire;
both gates closed with the DeepProfiling runtime landing (PR-A) and the owner-authorized
composition rewire + lookup-key literal repair (2026-12-19): the bootstrap consumes the
landed `HereticalSolutions.Profiling.DeepProfiling` runtime and registers Tracy
explicitly. The Unity ILPostProcessor/MSBuild hosts for the weaving pipeline (D-5) are
separate later PRs.

`ProfilingV2.Unity.Visualization` is a separate candidate (ImGui family; separate worker),
per the standing ImGui → `.IMGUI.Unity` rule; verified N/A for this module (no ImGui
references in the `ProfilingV2.Unity` folder at the pin).

## Provenance

- Source: `Assets/Scripts/Framework/ProfilingV2.Unity/` at pin
  `e095e8099479b0028f83e968934f43380af4cd0d` (read-only). The 5 imported `.cs` files land
  with the documented D-015 namespace strip (`HereticalSolutions.Profiling.V2.Unity` →
  `HereticalSolutions.Profiling.Unity`; per-file hashes in `migration.json`). The imported
  `.meta` files retain their pinned Unity-generated GUIDs (byte-identical; `ProfilingBootstrap`
  `d082748da077e6f8590fbb199edb8aa0`, `TracyDiagnostics` `b0150278c20643f8ea7c65a588e3a329`).
  Authored files use deterministic path-based GUIDs from the projection tool's scheme
  (`eng/pack-unity-dependencies.py`); all GUIDs were verified unique across the product.
- The source folder carries no asmdef; the CoreCLR runtime asmdef is authored fresh per the
  D-095 convention (declare-what-you-use: the contracts, Tracy, core, and DeepProfiling
  runtime DLLs; `UnityEngine` and `UnityEngine.LowLevel` come from the editor).
  `allowUnsafeCode: true` is required
  (`TracyFrameImage`'s `unsafe`/`fixed` pixel hand-off to `TracyNative.FrameImage`).
- The `PlayerLoopProfiler` runtime FullName lookup-key literals: the two V2-namespace keys
  (the `PlayerLoopProfiler` self-skip and the `ProfilingBootstrap` self-skip) were corrected
  to the stripped-namespace spelling under the owner-authorized composition decision of
  2026-12-19, which activates the bootstrap self-skip guard; the V1 `ProfilingMarker` key
  stays verbatim and dead (the V1 family is not landed). Details in the dossier.

## Build/test boundary

This module has **no** dotnet project, NuGet package, or CI verification step in this landing
(it is a UPM source package, like Profiling.Backends.Unity/WorldStreaming.Unity/Logging.Unity/
Math.Unity). Its local validation is packaging structure, GUID uniqueness, provenance hashes
(`eng/import-module.py --verify`), and the Option-C bridge consistency with the landed
adapters. The source family has no tests for this folder at the pin, so no tests are imported
or authored; Unity-side verification (compile, consumer install, PlayerLoop/Tracy/bootstrap
runtime exercise) is a pending owner action. Do not install a legacy Mono `.unity` profile
alongside this CoreCLR profile — they expose duplicate public types (none is authored in this
phase).