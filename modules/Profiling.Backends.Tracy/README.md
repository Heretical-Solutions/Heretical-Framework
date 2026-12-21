# Heretical Solutions Profiling.Backends.Tracy

Tracy profiler backend for Heretical Framework profiling: an `IProfilerBackend` implementation that pushes/pops Tracy zones, plots, frame marks, messages, lock-contention events, GPU-context events, and named allocations through the TracyClient P/Invoke binding, with per-thread LIFO zone stacks, connection-gated emission, and graceful degradation when the native is absent. Engine-independent `net10.0`; the compiled TracyClient native (linux-x64) is tracked under `lib/tracy/0.11.1/` and deployed by consumers.

## Packages

- `HereticalSolutions.Profiling.Backends.Tracy`: the backend package (9 source files: 8 imported binding/backend files + the authored `TracyNativeResolver`). Depends only on `HereticalSolutions.Profiling.Interfaces` (exact `0.1.0-alpha.1`).

The package targets `net10.0`; tests target `net10.0`. Source ProfilingV2 identifiers are normalized to Profiling per D-015 (namespace-only; no public type carried a generation suffix).

## Native deployment

The package carries **no native payload** (repository package-content policy forbids `runtimes/` and `.so` entries). The tracked linux-x64 native is:

- `lib/tracy/0.11.1/runtimes/linux-x64/native/TracyClient.so` — fresh-build snapshot of Tracy v0.11.1 (upstream tag `5d542dc0`); provenance manifest at `lib/tracy/0.11.1/manifest.json` (source commit, exact build command and flags, toolchain, sha256, license, sync command).

Deploy the native next to the application or on the loader search path (`LD_LIBRARY_PATH`). The module's `TracyNativeResolver` (module initializer) probes the application directory for `TracyClient.so` first, then the extension-less and lib-prefixed loader candidates; if the host registers its own resolver, that resolver takes precedence. Where no native is loadable, `TracyNative.IsAvailable` is `false` with an `UnavailableReason` message and every backend surface degrades to a safe no-op (guard paths tested).

**Platform gap:** only linux-x64 is covered. Windows (`TracyClient.dll`) and macOS (`libTracyClient.dylib`) natives are future candidates that must satisfy the same manifest rules before distribution.

## Contracts and behavior

- `TracyBackend` implements the landed `IProfilerBackend` contract (`BackendName == "Tracy"`): `OnMarkerBegin`/`OnMarkerEnd` map markers to Tracy zones via per-thread LIFO stacks; `OnFrameEnd` lazily registers plots (frame time, FPS, GC-heap memory, GC collections, thread count), emits the frame mark, and reports connection-state changes.
- Memory plots are engine-independent: "Memory/Total Allocated" comes from `GC.GetTotalAllocatedBytes(false)` and "Memory/Managed Heap" from `GC.GetTotalMemory(false)`. The source backend's Unity-only "Total Reserved" and "Mono Heap" plots have no engine-independent equivalent and are not emitted (see the dossier).
- Every emission path is connection-gated: with no Tracy GUI attached the client discards data and the surfaces stay cheap; `TracyBackend.IsConnected()` reports the client state.
- `TracyLock` wraps a `Monitor.Enter`/`Exit` critical section with Tracy lock-announcements (the client does not observe .NET locks automatically). `TracyGpuContext` emits GPU zones/times/calibration by **id only** — the version-locked Tracy 0.11.1 viewer segfaults on GPU context *names*, so the binding never declares or calls `___tracy_emit_gpu_context_name` (pinned by a reflection test).
- `TracyCapabilities` reports platform, `perf_event_paranoid`, and an actionable sampling summary; `TracyThreadScope`, `TracyTrackedAllocation`/`TracyMemoryTracking`, and `TracyCounters` provide thread registration, named-allocation accounting, and counter plots.
- The Tracy profiler GUI must be **v0.11.1** (the version this client is locked to); the client is built with `TRACY_ONLY_LOCALHOST` + `TRACY_NO_BROADCAST`, so point the viewer at `127.0.0.1`.

## Verification

From the Framework repository root:

```bash
python3 eng/verify-module.py modules/Profiling.Backends.Tracy
```

The verifier performs locked restore, the Release build, the NUnit suite (contract-shape/guard paths run always; the native-surface fixture exercises the real client when a loadable native is present and clean-skips otherwise — the test project deploys the tracked `lib/` native into its output so the native path runs on linux-x64), package/provenance inspection, and an isolated consumer using only local packages.

See `docs/migration/modules/profiling-backends-tracy.md` for the migration scope, the fresh-native provenance record, and the audit trail. The research audit is `docs/migration/modules/profiling-tracy-backend-audit.md` (on `feat/upm-profilingv2.unity`).