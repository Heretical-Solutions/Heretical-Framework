# HereticalSolutions.Profiling.Memory

Engine-independent memory profiler for Heretical Framework, backed by the .NET
garbage collector.

## Package

- Package ID: `HereticalSolutions.Profiling.Memory`
- Package version: `0.1.0-alpha.1` (initial pre-release; unpublished)
- Target frameworks: `net10.0`
- Runtime dependencies: `HereticalSolutions.Profiling.Interfaces` (first-party
  contracts only; BCL otherwise)
- License: MIT

Implements the shipped memory-profiling contracts (`IMemoryProfiler`,
`MemoryStats`, `MemorySnapshot`, `MemorySnapshotDiff`, `TypeStatistic`) with
BCL code only — **no Unity, no native libraries, no third-party packages**.

## Contents

- `MemoryProfiler` — the `IMemoryProfiler` implementation: current-statistics
  polling, sequential heap snapshot capture, and snapshot comparison.

## What it measures

| Surface | Source |
| --- | --- |
| `TotalAllocatedBytes` | `GC.GetTotalAllocatedBytes` — cumulative managed-heap allocations (native allocations are not tracked) |
| `MonoHeapBytes` | `GC.GetTotalMemory(false)` — current managed-heap bytes (the engine-independent managed-heap equivalent; .NET has no Mono heap) |
| `Gen0/1/2Collections` | `GC.CollectionCount(0/1/2)` |
| `TotalReservedBytes` | **zero** — process-wide reserved bytes have no BCL source |
| `MemorySnapshot.ObjectCount` | **zero** — live-object enumeration requires a CLR heap walk this package does not perform |
| `GetTypeStatistics()` | **empty list** — per-type heap statistics require the same heap walk |

The zero/empty surfaces are this implementation's honest degradation for measurements
.NET 10 cannot expose (the landed contracts do not define an unavailability clause —
e.g. `MemoryStats.TotalReservedBytes` is unqualified); they are reported as zero/empty
rather than approximated, and consumers should treat them as "not measured here" rather
than as a real zero measurement.

## Example

```csharp
using HereticalSolutions.Profiling.Memory;

var profiler = new MemoryProfiler();

MemoryStats stats = profiler.CurrentStats;

MemorySnapshot baseline = profiler.CaptureSnapshot("baseline");
// ... work ...
MemorySnapshot compared = profiler.CaptureSnapshot("after-work");

MemorySnapshotDiff diff = profiler.CompareSnapshots(baseline, compared);
Console.WriteLine($"heap delta: {diff.HeapBytesDelta} bytes in {diff.Elapsed}");
```

## Scope

This package is the engine-independent implementation of the memory contracts
that landed in `HereticalSolutions.Profiling.Interfaces`. The source
`ProfilingV2.Memory/MemoryProfiler.cs` is Unity-coupled (Unity Profiler polling
plus an optional ClrMD heap walk) and is **not** imported; it informed the
semantics only (stats-poll shape, default snapshot naming, diff arithmetic).
The ClrMD deep-heap-walk path is not carried — a heap-walk-backed variant would
be a separate assignment with its own third-party review. See the
[dossier](../../docs/migration/modules/profiling-memory.md).

## Verification

Run from the product repository root:

```sh
python3 eng/verify-module.py modules/Profiling.Memory
```

Builds the package on `net10.0`, runs the authored behavior tests against real
GC behavior, inspects package/provenance, and compiles an implementation
consumer with the exact declared closure (this package + the contracts package).