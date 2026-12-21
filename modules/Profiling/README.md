# Heretical Solutions Profiling

Engine-independent profiling core for Heretical Framework: the default profiler session implementation with its named timing markers and disposable scopes, lock-free per-marker timing/allocation counters (`Interlocked` + `Stopwatch.GetTimestamp`), the fixed-capacity frame history ring buffer, the always-available aggregate backend, and the session factory. The only runtime dependency is the accepted `HereticalSolutions.Profiling.Interfaces` contracts package; no Unity, DI, logging, native, or third-party dependency is required.

## Packages

- `HereticalSolutions.Profiling`: the engine-free core (6 implementation files over the parallel `HereticalSolutions.Profiling.Interfaces` contracts). It depends on Profiling.Interfaces only — `0.1.0-alpha.1`.

The package targets `net10.0`; tests target `net10.0`. Source ProfilingV2 identifiers are normalized to Profiling per D-015. No DI package is provided because the source family declares no binder (D-017 binder-less); `ProfilerSessionFactory` is the shipped composition surface.

## Contracts and behavior

- `ProfilerSession` owns the marker registry, the frame-history ring buffer, and the backend chain. Markers are name-keyed (`GetOrCreateMarker`), thread-safe via lock-free `Interlocked` counters, and timing uses `Stopwatch.GetTimestamp` with per-thread GC allocation measurement. `BeginFrame`/`EndFrame` rotate per-frame marker counters, record a `FrameSnapshot`, and notify the backend chain; `Snapshot()` reads a consistent point-in-time view without disturbing measurement; `Reset()` clears data but keeps markers registered; disposal is idempotent and post-disposal access throws `ObjectDisposedException`.
- `AggregateBackend` is the always-available fallback backend: a no-op event forwarder that guarantees `IProfilerSession.Backends` is never empty and supplies the in-process data for visualization layers. External backends (for example a native profiler backend shipped as a separate package) are added via `IProfilerSession.AddBackend`; the session skips unavailable backends when forwarding events.
- `ProfilerSessionFactory.Create` registers the aggregate backend (default frame-history capacity 120); `CreateBare` registers no backends. The source factory's Tracy/Unity backend registrations are not part of this engine-independent package (see the dossier).
- `ProfilingMarker.Begin()` returns a lightweight struct scope that ends timing and records elapsed time plus GC allocation on the parent marker when disposed; double-dispose is safe. `BeginLightweight()` exists for machine-generated instrumentation; note the carried implementation discrepancy documented in the dossier (it accumulates counters despite the documented skip and reports the thread-cumulative allocation delta).
- `FrameHistoryBuffer` is a fixed-capacity ring buffer: index 0 is the oldest stored frame, oldest frames are overwritten past capacity, non-positive capacities clamp to 1, and out-of-range `GetFrame` throws `ArgumentOutOfRangeException`.
- Markers and the session are safe for concurrent use; the frame-history buffer is not internally synchronized and is driven by the owning session under its lock.

## Verification

From the Framework repository root:

```bash
python3 eng/verify-module.py modules/Profiling
```

The verifier performs locked restore, the Release build, the NUnit suite (the 6 imported source fixtures plus authored factory and lightweight-scope fixtures), package/provenance inspection, and an isolated implementation consumer using only local packages. See `docs/migration/modules/profiling.md` for the migration scope. Unity/UPM, live CI, publication, and real-feed verification are not included; the Tracy backend (native), the Unity backends/adapters, the deep-profiling generator/weaver family, benchmarks, and the Unity-coupled memory implementation are separate candidates.