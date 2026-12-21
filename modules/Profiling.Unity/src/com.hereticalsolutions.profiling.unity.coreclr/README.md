# com.hereticalsolutions.profiling.unity.coreclr

Unity 7 CoreCLR profile adapter for the Heretical Framework Profiling stack.

- Ported from `Assets/Scripts/Framework/ProfilingV2.Unity/` at source pin
  `e095e8099479b0028f83e968934f43380af4cd0d` (5 of the folder's 5 source files; the source
  logic is byte-identical except the documented D-015 namespace strip, the D-049 message
  cleanup, and the owner-authorized composition/literal changes recorded in the
  module's `migration.json`).
- Runtime assembly: `Heretical.Profiling.Unity.CoreCLR`.
- Installed via a Git URL pointing at this package inside the public
  `Heretical-Framework` repository:
  `https://github.com/Heretical-Solutions/Heretical-Framework.git?path=/modules/Profiling.Unity/src/com.hereticalsolutions.profiling.unity.coreclr`
- Supported runtime: Unity 7000.0 CoreCLR editor (net10.0 dependency profile).
  The legacy Mono/netstandard profile, when authored, ships separately as
  `com.hereticalsolutions.profiling.unity` and must not be installed together with this one.

## Dependencies (Option C)

This package declares **no package dependencies**: a UPM package cannot resolve its own
dependencies. The consuming project installs the framework NuGet packages at the project
level first, then this adapter:

- `HereticalSolutions.Profiling.Interfaces` `0.1.0-alpha.1`
- `HereticalSolutions.Profiling.Backends.Tracy` `0.1.0-alpha.1`
- `HereticalSolutions.Profiling` `0.1.0-alpha.1` (session creation via
  `ProfilerSessionFactory` — a compile reference of this assembly)
- `HereticalSolutions.Profiling.DeepProfiling` `0.1.0-alpha.1` (deep-profiling runtime
  wiring — `DeepProfileRuntime` / `DeepProfileWeaverRuntime`)

The `Runtime` asmdef references the four DLLs by bare name through
`precompiledReferences`; they resolve against the project-provided DLLs via the generated
ReferencePath bridge (`eng/unity-nuget-reference-path.py`,
`docs/migration/upm-distribution.md` section 9). `UnityEngine` and `UnityEngine.LowLevel`
(the player-loop types this adapter wraps) are provided by the editor and need no reference.

## Composition

`ProfilerSessionFactory.Create()` registers only the aggregate backend. Register the
backends you want through the session's own seam:

```csharp
var session = ProfilerSessionFactory.Create();
session.AddBackend(new HereticalSolutions.Profiling.Backends.Tracy.TracyBackend());
```

`ProfilingBootstrap` performs this registration itself on first session access, so a
consumer that lets the bootstrap create the default session gets Tracy zones without
extra wiring.

## Contents

- `Runtime/ProfilingBootstrap.cs` — the auto-start session host: creates the default
  `IProfilerSession` (aggregate + Tracy), starts the core PlayerLoop instrumentation,
  installs the Tracy log mirror, wires the deep-profiling runtimes
  (`DeepProfileRuntime` / `DeepProfileWeaverRuntime`) so `[DeepProfile]`-instrumented and
  woven methods reach the session, and drives frame boundaries. Tracy thread
  initialization is deferred to the first `Update` frame to avoid deadlocking against
  Tracy worker threads during domain reload. Opt out at runtime with
  `PlayerLoop.Restore()`, or `Destroy` the `[Profiling]` GameObject to tear the session
  down (the woven call sites detach first).
- `Runtime/PlayerLoopProfiler.cs` — opt-in player-loop instrumentation: wraps
  `UnityEngine.PlayerLoop` phases with Profiling markers (begin/end scope pairs around each
  wrapped subsystem's update delegate). `InstrumentCorePhases` covers FixedUpdate/Update/
  PreLateUpdate/PostLateUpdate; `Restore` removes the instrumentation.
- `Runtime/TracyFrameImage.cs` — captures the game view into a `RenderTexture` and uploads
  it to Tracy (`TracyNative.FrameImage`) so screenshots appear next to the captured frame;
  throttled (`intervalSeconds`), downsampled (`maxResolution`), and capture failures are
  swallowed so they never break the game.
- `Runtime/TracyLogCapture.cs` — mirrors Unity log messages into Tracy's message log with
  severity colours and prefixes; `OnlyWarningsAndErrors = true` by default; `Install` /
  `Disable` manage the hook.
- `Runtime/TracyDiagnostics.cs` — diagnostic MonoBehaviour that exercises Tracy zone
  emission, frame marks, and session markers directly; add it to a GameObject in the scene
  to verify Tracy is working and check the Console for output.