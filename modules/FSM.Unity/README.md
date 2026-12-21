# FSMV2.Unity — UPM adapter module (Unity 7 CoreCLR profile)

Port of the complete `FSMV2.Unity` state-machine adapter (states **plus** the animation
layer) into a Git-installable UPM **source** package, in the standard module layout:

```text
modules/FSMV2.Unity/
├── migration.json                 # provenance: source pin, hashes, authored files
├── README.md                      # this file
└── src/
    └── com.hereticalsolutions.fsmv2.unity.coreclr/   # the actual UPM package root
        ├── package.json
        ├── LICENSE.md, README.md
        ├── Runtime.meta
        └── Runtime/               # asmdef + the 6 ported adapter sources (retained GUIDs)
            ├── Heretical.FSMV2.Unity.CoreCLR.asmdef
            ├── IAnimatedState.cs, IAnimationHandler.cs
            ├── States/            # CoroutineState, SceneState, UpdateableState
            └── Transition controllers/   # AnimatedTransitionController
```

The UPM package root is the nested folder containing `package.json` — NOT the module folder —
so module documentation and provenance never mix into the published package payload.

## Distribution model (Option C: project-level NuGet first, then UPM adapter)

The agnostic FSM core is NOT vendored and NOT a UPM dependency. The consuming project
installs the framework NuGet packages at the project level first (native MSBuild NuGet),
then this adapter:

- `HereticalSolutions.FSM.Interfaces` `0.1.0-alpha.1`
- `HereticalSolutions.FSM` `0.1.0-alpha.1`
- `HereticalSolutions.Asynchronous` `0.1.0-alpha.1`
- `HereticalSolutions.Logging.Interfaces` `0.1.0-alpha.1`

The asmdef `precompiledReferences` (bare `.dll` names) resolve against the project-provided
DLLs via the generated ReferencePath bridge (`eng/unity-nuget-reference-path.py`;
`docs/migration/upm-distribution.md` §9). No NuGetForUnity TFM trimming, no runtime
downloads, no vendored DLLs (owner rule 2026-12-12, D-105).

## Provenance

- Source: `Assets/Scripts/Framework/FSMV2.Unity/` at pin
  `e095e8099479b0028f83e968934f43380af4cd0d` (read-only). All 6 `.cs` files land
  **byte-identical** to the pin (zero source transforms — the generation namespace
  `HereticalSolutions.FSM.V2.Unity` is preserved as authored); the 6 `.cs.meta` files and
  the 2 source folder `.meta` files (`States.meta`, `Transition controllers.meta`) retain
  their pinned Unity-generated GUIDs byte-identically. Authored files use deterministic
  path-based GUIDs from the projection tool's scheme (`eng/pack-unity-dependencies.py`);
  all GUIDs were verified unique across the product. See
  `docs/migration/modules/fsmv2-unity.md`.
- Relationship to the landed `modules/FSM.Unity/` pilot: that 2026-12-12 landing was a
  focused Option-C recipe validation (three state classes, animation layer deferred,
  namespace normalised to `HereticalSolutions.FSM.Unity`). This module is the full V2
  adapter and supersedes the pilot; the two packages must not be installed together
  (the pilot's deferred animation layer is why its closure stopped at two contracts
  packages while this one consumes four).

## Build/test boundary

This module has **no** dotnet project, NuGet package, or CI verification step in this
landing (it is a UPM source package, like Math.Unity/Logging.Unity/FSM.Unity/
WorldStreaming.Unity). Its local validation is packaging structure, GUID uniqueness,
provenance hashes (`eng/import-module.py --verify`), and the Option-C bridge consistency
with the landed adapters. Unity-side verification (compile, EditMode run, consumer
install) is a pending owner action. Do not install a legacy Mono `.unity` profile
alongside this CoreCLR profile — they expose duplicate public types (none is authored in
this phase).