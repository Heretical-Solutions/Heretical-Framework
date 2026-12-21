# Heretical Solutions Profiling.DotnetTrace

External-tool integration for Heretical Framework profiling: launches and manages `dotnet-trace` as an external process to collect CPU/GC event traces from a target .NET process, with SpeedScope conversion. Pure managed BCL (`System.Diagnostics.Process`, `System.IO`); zero first-party, Unity, native, or third-party dependencies.

## Packages

- `HereticalSolutions.Profiling.DotnetTrace`: the complete package (1 implementation file). It declares no dependencies.

The package targets `net10.0`; tests target `net10.0`. Source ProfilingV2 identifiers are normalized to Profiling per D-015.

## Contracts and behavior

- `DotnetTraceLauncher.IsInstalled()` probes for the `dotnet-trace` tool on PATH without throwing (the result depends on the environment).
- `StartCollection(processId, outputPath, profile)` starts trace collection into a `.nettrace` file (a timestamped temp-file path is used when none is given); it raises `OnCollectionComplete` with the output path on success or `OnError` otherwise; starting while already collecting throws `InvalidOperationException`.
- `StopCollection()` stops the current collection and finalizes the trace file; it is safe when never started. `Dispose()` stops and releases the process.
- `ConvertToSpeedScope(tracePath)` converts a `.nettrace` file to SpeedScope JSON via the external tool and returns the converted path, or `null` when the input is missing or conversion fails.
- `OpenInSpeedScope(speedscopePath)` opens the SpeedScope web viewer for an existing file; it is a no-op for a missing file.
- `dotnet-trace` requires .NET Core 3.0+ / .NET 5+ (CoreCLR) on the target process; it cannot attach to Unity Mono processes. This package is for profiling non-Unity .NET applications built on this framework.

## Verification

From the Framework repository root:

```bash
python3 eng/verify-module.py modules/Profiling.DotnetTrace
```

The verifier performs locked restore, the Release build, the NUnit suite (deterministic state/guard/conversion surface only — the external tool is environment-dependent), package/provenance inspection, and an isolated consumer using only local packages. See `docs/migration/modules/profiling.md` for the migration scope.