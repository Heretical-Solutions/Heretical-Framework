# Heretical Solutions Profiling.DeepProfiling.Weaving

Engine-independent IL weaving engine for Heretical Framework deep profiling: `WeaverEngine` rewrites eligible method bodies of an assembly image so each method opens and closes a profiling range through `HereticalSolutions.Profiling.DeepProfiling.DeepProfileWeaverRuntime`. The engine is Mono.Cecil-only plus BCL, deliberately host-independent (driven by a Unity `ILPostProcessor`, an MSBuild task, or any host that supplies assembly images), and declares zero first-party dependencies.

## Packages

- `HereticalSolutions.Profiling.DeepProfiling.Weaving`: the complete package (8 implementation files). Direct exact-pinned third-party dependency: `Mono.Cecil` `[0.11.4]` — the single NuGet package that bundles the `Mono.Cecil.dll`, `Mono.Cecil.Rocks.dll`, and `Mono.Cecil.Pdb.dll` assemblies the source asmdef consumed (there are no separate `Mono.Cecil.Rocks`/`Mono.Cecil.Pdb` NuGet packages on the feed). Zero first-party dependencies.

The package targets `net10.0`; tests target `net10.0`. Source ProfilingV2 identifiers are normalized to Profiling per D-015, with two owner-authorized (D-3) behavior-bearing literal edits and one documented path exemption (see the migration dossier).

## Contracts and behavior

- `WeaverEngine.Weave(AssemblyImage, WeaverConfig, referencePaths)` weaves every eligible method in the image; `AssemblyImage` carries the PE plus an optional Portable PDB, and `WeaverResult` reports the woven image, the range count, and diagnostics. A weaving failure is fail-safe: the original image is handed back with an `Error` diagnostic so the host build never breaks.
- Eligibility (`MethodFilter`): abstract, PInvoke, and runtime-provided methods are skipped, as are compiler-generated state machines (iterators/async/lambdas) and static constructors; `.ctor` and property accessors are opt-in; tiny/oversized methods are size-gated; already-woven methods are detected by the `DeepProfileWeaverRuntime.Begin` call and never double-wrapped (incremental rebuilds are safe even though Cecil deduplicates byte-identical method bodies).
- The woven shape is the canonical single-exit finally: a `Begin` prologue, the original body with every `ret` redirected through a `leave` to a single exit, and a `DisposeScope(ref Scope)` finally bound so `TryEnd == HandlerStart`. Scopes are disposed by reference (`ldloca`) so the scope struct never travels by value across the protected region.
- `WeaverEngine.RuntimeTypeName` is the full name of the runtime type woven code calls into; an assembly that does not reference it is skipped with a diagnostic (never half-woven). `ShouldProcess` excludes every `HereticalSolutions.Profiling*` assembly (the engine and its runtime are never woven) and otherwise defers to the host configuration.
- Portable PDBs are read and written through `Mono.Cecil.Pdb.{PdbReader,Writer}Provider` (the .NET SDK and Unity 7 both emit portable PDBs) and the original sequence points survive the weave, so stepping and stack traces for the real body stay correct. Recorded carried defect (not changed here): `MethodWeaver.InjectDebugInformation` appends the synthetic prologue sequence point after the existing ones, but Cecil encodes sequence-point offsets as ascending deltas, so the prologue anchor re-reads with an out-of-range offset; the woven image still loads and executes. Fixing it (inserting the point in offset order, matching the source comment's intent) is a deliberate, tested change for a later authorized fix — see the migration dossier.
- Known carried limitations (recorded, not changed): `WeaverConfig.FindProjectRoot` probes for `Assets` + `ProjectSettings` directories (a Unity-ism in the portable engine), the default `AssemblyPrefixes` is `["Assembly-CSharp"]` (the MSBuild host compensates), and `UnitySettingsRelativePath` keeps the versioned `ProjectSettings/HereticalProfilingV2.Weaver.json` path verbatim so existing settings files resolve (documented D-015 exemption — a path, not a namespace).

## Verification

From the Framework repository root:

```bash
python3 eng/verify-module.py modules/Profiling.DeepProfiling.Weaving
```

The verifier performs locked restore, the Release build, the NUnit suite (weave round-trip over synthetic Cecil-built fixture assemblies: execution-verified Begin/Dispose balance across void/return/ref-return/multi-return/loop/nested-try-finally/exception/generic shapes, guard and fail-safe pins, Portable PDB round-trip, configuration round-trips), and package/provenance inspection. The third-party closure has no automated consumer case (DearImGui/Persistence.JSON precedent — consumer verification deferred to the publication pipeline; a manual clean consumer passed with the exact closure). See `docs/migration/modules/profiling-deepprofiling-runtime-weaving.md` for the migration scope.