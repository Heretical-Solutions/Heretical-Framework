# com.hereticalsolutions.fsmv2.unity.coreclr

Unity 7 CoreCLR profile adapter for the Heretical Framework finite state machine
(FSM) stack — the **complete** `FSMV2.Unity` adapter: the coroutine, scene, and
updateable states **plus** the animation layer (`IAnimationHandler`,
`IAnimatedState`, `AnimatedTransitionController`).

- Ported from `Assets/Scripts/Framework/FSMV2.Unity/` at source pin
  `e095e8099479b0028f83e968934f43380af4cd0d`. All six files land **byte-identical**
  to the pin (namespace `HereticalSolutions.FSM.V2.Unity` preserved as authored);
  the retained `.meta` files keep their pinned Unity-generated GUIDs.
- Runtime assembly: `Heretical.FSMV2.Unity.CoreCLR`
  (rootNamespace `HereticalSolutions.FSM.V2.Unity`).
- Supported runtime: Unity 7000.0 CoreCLR editor (net10.0 dependency profile). The
  legacy Mono/netstandard profile, when authored, ships separately as
  `com.hereticalsolutions.fsmv2.unity` and must not be installed together with this one.

## Relationship to the landed FSM.Unity pilot

`com.hereticalsolutions.fsm.unity.coreclr` (`modules/FSM.Unity/`, landed 2026-12-12)
was a focused Option-C recipe validation that ported only the three state classes and
deferred the animation layer, normalising the namespace to `HereticalSolutions.FSM.Unity`.
This package is the full V2 adapter: it keeps the source generation identity
(`FSMV2.Unity`, namespace `HereticalSolutions.FSM.V2.Unity`) so the two packages never
define duplicate type identities, and it lands the animation layer the pilot deferred
(the `HereticalSolutions.FSM` impl + `HereticalSolutions.Logging` closure had landed by
2026-12-18). Do not install both packages in the same project; the V2 package
supersedes the pilot.

## Dependencies and provenance (Option-C native-NuGet recipe)

This package declares **no** UPM `dependencies` and vendors **no** DLLs. The consuming
project provides the framework contracts at the project level first, then installs this
adapter, and the assembly definition's `precompiledReferences` resolve against the
project-provided DLLs through the generated `ReferencePath` bridge. See
`docs/migration/upm-distribution.md` §9 and decision D-105.

Required project-level NuGet packages (installed by the consuming project before this
adapter):

- `HereticalSolutions.FSM.Interfaces` `0.1.0-alpha.1` (`net10.0`) — supplies `IFSMState`,
  `IFSMStateMachine`, `IFSMTransitionRequest`, `IFSMTransitionController<TBaseState>`,
  `STransitionProgress`, `ETransitionPhase`.
- `HereticalSolutions.FSM` `0.1.0-alpha.1` (`net10.0`) — supplies
  `BasicTransitionController<TBaseState>` (the non-animated fallback).
- `HereticalSolutions.Asynchronous` `0.1.0-alpha.1` (`net10.0`) — supplies
  `AsyncExecutionContext`.
- `HereticalSolutions.Logging.Interfaces` `0.1.0-alpha.1` (`net10.0`) — supplies
  `ILogger`, `ESeverity` (the VERBOSE fallback logging in `AnimatedTransitionController`).

The assembly definition references these four DLLs by name
(`HereticalSolutions.FSM.Interfaces.dll`, `HereticalSolutions.FSM.dll`,
`HereticalSolutions.Asynchronous.dll`, `HereticalSolutions.Logging.Interfaces.dll`).
After the project-level restore, run the consuming project's
`eng/unity-nuget-reference-path.py` generator so the bridge emits the matching
`ReferencePath` entries; Unity's asmdef converter then resolves the bare references.

## Scope

The adapter ports the six `FSMV2.Unity` files:

- `IAnimationHandler` — async animation-playback contract over `AsyncExecutionContext`.
- `IAnimatedState` — `IFSMState` with enter/exit `IAnimationHandler` properties.
- `CoroutineState` — an `IFSMState` that runs a `MonoBehaviour` coroutine while active.
- `SceneState` — an `IFSMState` that loads/unloads a Unity scene with async progress
  reporting and cancellation.
- `UpdateableState` — an `IFSMState` that receives per-frame `Update(deltaTime)` ticks.
- `AnimatedTransitionController<TBaseState>` — plays enter/exit animations for
  `IAnimatedState` states and falls back to `BasicTransitionController` for the rest.

## Tests

EditMode tests are pending; a Git- or registry-installed package's EditMode tests compile
only when the consuming project lists the package under `"testables"` in
`Packages/manifest.json`, and they require the Unity editor to run.

## License

MIT. See `LICENSE.md`.