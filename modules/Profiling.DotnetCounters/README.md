# Heretical Solutions Profiling.DotnetCounters

External-tool integration for Heretical Framework profiling: launches and manages `dotnet-counters` as an external process to monitor real-time performance counters of a target .NET process. Pure managed BCL (`System.Diagnostics.Process`); zero first-party, Unity, native, or third-party dependencies.

## Packages

- `HereticalSolutions.Profiling.DotnetCounters`: the complete package (1 implementation file). It declares no dependencies.

The package targets `net10.0`; tests target `net10.0`. Source ProfilingV2 identifiers are normalized to Profiling per D-015.

## Contracts and behavior

- `DotnetCountersLauncher.IsInstalled()` probes for the `dotnet-counters` tool on PATH without throwing (the result depends on the environment).
- `DotnetCountersLauncher.ListProcesses()` lists the running .NET processes the tool can attach to; it returns an empty array when the tool is unavailable or fails.
- `StartMonitoring(processId, refreshIntervalSeconds)` starts the external monitor and raises `OnOutput` per output line and `OnExit` with the process exit code; starting while already monitoring throws `InvalidOperationException`.
- `Stop()` kills and disposes the monitoring process; `Dispose()` stops and releases it. Both are safe when never started.
- `dotnet-counters` requires .NET 5+ (CoreCLR) on the target process; it cannot attach to Unity Mono processes. This package is for profiling non-Unity .NET applications built on this framework.

## Verification

From the Framework repository root:

```bash
python3 eng/verify-module.py modules/Profiling.DotnetCounters
```

The verifier performs locked restore, the Release build, the NUnit suite (deterministic state/guard surface only — the external tool is environment-dependent), package/provenance inspection, and an isolated consumer using only local packages. See `docs/migration/modules/profiling.md` for the migration scope.