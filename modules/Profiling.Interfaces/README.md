# HereticalSolutions.Profiling.Interfaces

Engine-independent contracts for Heretical Framework profiling.

## Package

- Package ID: `HereticalSolutions.Profiling.Interfaces`
- Package version: `0.1.0-alpha.1` (initial pre-release; unpublished)
- Target frameworks: `net10.0`
- Runtime dependencies: none (BCL only)
- License: MIT

Contains the profiling contract surface: the central session hub (`IProfilerSession`), the named
timing marker (`IProfilingMarker`), the disposable timing scope (`IProfilingScope`), the fixed-capacity
frame history (`IFrameHistory`), the pluggable backend contract (`IProfilerBackend`), the
deep-profiling attributes (`DeepProfileAttribute`, `DeepProfileExcludeAttribute`), the memory
profiling contracts (`IMemoryProfiler`, `MemorySnapshot`, `MemorySnapshotDiff`, `MemoryStats`,
`TypeStatistic`), the snapshot data types (`ProfilingSnapshot`, `FrameSnapshot`, `MarkerSnapshot`),
and the profiling exception hierarchy (`ProfilingException`, `ProfilingBackendException`,
`ProfilingSessionException`). It does not contain the profiling implementation, the Tracy or Unity
profiler backends, the deep-profiling source generator or IL weaver, DotnetTrace, DotnetCounters,
the memory implementation, benchmarks, Unity integration, `.meta` files, asmdefs, or the discarded
`Core` assembly.

## Example

```csharp
using HereticalSolutions.Profiling;

// `session` comes from the profiling implementation package.
IProfilingMarker marker = session.GetOrCreateMarker("Physics.Simulate", "Physics");
session.BeginFrame();
using (marker.Begin())
{
    // measured work
}
session.EndFrame();

ProfilingSnapshot snapshot = session.Snapshot();
```

## Scope

This package is the contracts boundary of the Profiling family (D-026/D-027): the source
contracts folder is imported as its own module. The target namespace and package identifiers
drop the source generation suffix per the product generation-suffix policy; original identifiers
remain only in `sourcePath`/provenance (see the dossier). The profiling core implementation, the
native Tracy and Unity backends, the IL-weaving deep-profiling generator/weaver, DotnetTrace,
DotnetCounters, the memory implementation, benchmarks, the Unity adapters, and the test suite
are separate migration candidates. There is no DI binder in the source contracts (D-017
binder-less).

## Verification

Run from the product repository root:

```sh
python3 eng/verify-module.py modules/Profiling.Interfaces
```

Builds the package on `net10.0`, runs the authored contract tests, inspects package/provenance, and
compiles an interface-only consumer with the exact declared closure (the package itself).

See the [module dossier](../../docs/migration/modules/profiling-interfaces.md).