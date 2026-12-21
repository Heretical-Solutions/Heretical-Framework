# Heretical Solutions Profiling.DeepProfiling

Engine-independent deep-profiling runtime for Heretical Framework profiling: the two entry points that deep-profiling instrumentation reports through — `DeepProfileRuntime` for the source-generator path and `DeepProfileWeaverRuntime` for the IL-weaving path. Both resolve a profiling session and report each instrumented region as a lightweight scope on that session's markers. Depends only on the landed `HereticalSolutions.Profiling.Interfaces` contracts; zero Unity, native, or third-party dependencies.

## Packages

- `HereticalSolutions.Profiling.DeepProfiling`: the complete package (2 implementation files). Depends only on `HereticalSolutions.Profiling.Interfaces`.

The package targets `net10.0`; tests target `net10.0`. Source ProfilingV2 identifiers are normalized to Profiling per D-015.

## Contracts and behavior

- `DeepProfileRuntime.Initialize(IProfilerSession)` installs the session used by generated code; `BeginScope(methodName, category)` returns the marker's scope or `null` when no session exists or the session is disabled (a single null check on the disabled path). Generated wrappers are responsible for disposing the returned scope.
- `DeepProfileWeaverRuntime` is the weaving counterpart: the IL weaver rewrites every eligible method body to call `Begin`, and `Begin(name)` / `Begin(name, category)` open a `BeginLightweight` range on a per-thread cached marker. `Shutdown` disables the runtime and clears the cache; `RefreshEnabledState` re-reads the session's enabled flag.
- Carried gating behavior (recorded, not changed): `Initialize` enables the runtime unconditionally, while `Begin` additionally consults the session's own `IsEnabled` flag — both gates must pass for a scope to open. The two-argument `Begin` overload shares the one-argument per-name marker cache, so its category argument never reaches marker creation; marker names are `DeclaringType.FullName` (nested-type separators normalized to dots) + `.` + `Method.Name`.
- The woven path disposes scopes by reference (`DisposeScope(ref Scope)`); the `Scope` struct forwards every dispose to the underlying scope (idempotency is that scope's contract), and a default (empty) scope makes every woven call a no-op when the runtime is disabled or no session reports enabled — the safe state before the host calls `Initialize`.

## Verification

From the Framework repository root:

```bash
python3 eng/verify-module.py modules/Profiling.DeepProfiling
```

The verifier performs locked restore, the Release build, the NUnit suite (runtime contract pins over a recording fake session), package/provenance inspection, and an isolated consumer using only local packages. See `docs/migration/modules/profiling-deepprofiling-runtime-weaving.md` for the migration scope.