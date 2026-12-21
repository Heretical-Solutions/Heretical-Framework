# com.hereticalsolutions.profiling.backends.unity.coreclr

Unity 7 CoreCLR profile adapter for the Heretical Framework Profiling stack.

- Ported from `Assets/Scripts/Framework/ProfilingV2.Backends.Unity/` at source pin
  `e095e8099479b0028f83e968934f43380af4cd0d` (source logic byte-identical except the
  documented D-015 namespace strip recorded in the module's `migration.json`).
- Runtime assembly: `Heretical.Profiling.Backends.Unity.CoreCLR`.
- Installed via a Git URL pointing at this package inside the public
  `Heretical-Framework` repository:
  `https://github.com/Heretical-Solutions/Heretical-Framework.git?path=/modules/Profiling.Backends.Unity/src/com.hereticalsolutions.profiling.backends.unity.coreclr`
- Supported runtime: Unity 7000.0 CoreCLR editor (net10.0 dependency profile).
  The legacy Mono/netstandard profile, when authored, ships separately as
  `com.hereticalsolutions.profiling.backends.unity` and must not be installed together with this one.

## Dependencies (Option C)

This package declares **no package dependencies**: a UPM package cannot resolve its own
dependencies. The consuming project installs the framework NuGet package at the project
level first, then this adapter:

- `HereticalSolutions.Profiling.Interfaces` `0.1.0-alpha.1`

The `Runtime` asmdef references the contracts DLL by bare name through
`precompiledReferences`; it resolves against the project-provided DLL via the generated
ReferencePath bridge (`eng/unity-nuget-reference-path.py`,
`docs/migration/upm-distribution.md` section 9). `UnityEngine` (the `CustomSampler` /
`Recorder` types this backend calls) is provided by the editor and needs no reference.

Consuming code also needs the session implementation: install
`HereticalSolutions.Profiling` `0.1.0-alpha.1` at the project level alongside the
contracts package and create the session with `ProfilerSessionFactory.Create` (or
`CreateBare`), then register this backend through the session's own seam:
`session.AddBackend(new UnityProfilerBackend())`. The batch-6 landing deliberately
removed the source factory's backend registrations (no Tracy, no Unity backend in the
engine-independent core); `AddBackend` is the contract's composition point for adapters
like this one.

## Contents

- `Runtime/`: `UnityProfilerBackend` — an `IProfilerBackend` that maps Profiling marker
  lifecycle events onto Unity's built-in Profiler window (`CustomSampler` per marker,
  cached for the backend's lifetime). Carried behavior: `MainThreadOnly = true` by
  default (markers fired off the main thread are ignored, because Unity's `CustomSampler`
  creation and begin/end are main-thread-only and misuse corrupts the editor's profiler
  state); `GetRecorder`/`GetElapsedNanoseconds`/`GetSampleCount` expose Unity's per-marker
  recorder data once a marker has been used.