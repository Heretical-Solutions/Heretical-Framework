# Heretical Solutions Profiling.Benchmarks

Engine-independent benchmark discovery for Heretical Framework profiling: scans the loaded assemblies of the current AppDomain for benchmark-candidate methods marked with an attribute named `BenchmarkAttribute` — the BenchmarkDotNet `[Benchmark]` convention — and reports them for a benchmark runner. Pure managed BCL (`System.Reflection`); zero first-party, Unity, native, or third-party dependencies.

## Packages

- `HereticalSolutions.Profiling.Benchmarks`: the complete package (1 implementation file). It declares no dependencies.

The package targets `net10.0`; tests target `net10.0`. Source ProfilingV2 identifiers are normalized to Profiling per D-015.

## Contracts and behavior

- `BenchmarkDiscovery.DiscoverBenchmarks()` scans every loaded assembly (skipping `System*`, `Microsoft*`, `mscorlib`, `netstandard*`, `Unity*`, `UnityEngine*`, and `UnityEditor*` assembly names), finds public instance methods on concrete classes whose attributes include one named `BenchmarkAttribute`, and returns one `BenchmarkInfo` per method.
- Matching is by attribute type name only: the package references no benchmark library, so any attribute named `BenchmarkAttribute` — BenchmarkDotNet's `[Benchmark]` included — is discovered without a package reference. This is the source's own contract.
- `BenchmarkInfo.IsBaseline` reflects the attribute's `Baseline` property when the attribute type declares one (BenchmarkDotNet baseline benchmarks); it is `false` when the property is absent or unset.
- `BenchmarkInfo.TypeName`/`MethodName`/`DisplayName` carry the discovered method's full type name, method name, and `Type.Method` display name.
- Abstract classes, structs, interfaces, and static methods are not scanned; one entry is reported per method even when multiple matching attributes are applied. Assemblies whose types fail to load (`ReflectionTypeLoadException`) are skipped.

## Verification

From the Framework repository root:

```bash
python3 eng/verify-module.py modules/Profiling.Benchmarks
```

The verifier performs locked restore, the Release build, the NUnit suite (discovery semantics pinned against test-local attributes), package/provenance inspection, and an isolated consumer using only local packages. See `docs/migration/modules/profiling-benchmarks.md` for the migration scope.