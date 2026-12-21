# Heretical Solutions Profiling.DeepProfiling.Weaver.MSBuild

Engine-independent MSBuild host for the DeepProfiling IL weaving engine: `DeepProfileWeaverTask` weaves profiling ranges into an already compiled `net10.0` assembly in place (after `CopyFilesToOutputDirectory`), driving the landed `HereticalSolutions.Profiling.DeepProfiling.Weaving` engine through its public `WeaverEngine`/`WeaverConfig`/`AssemblyImage` surface — the task itself carries no `Mono.Cecil` usage and no Unity coupling. The package is a build-time tool package: the task assembly, its engine + Mono.Cecil load-time closure, and the auto-imported `.targets` all ship under `buildTransitive/`; there is no `lib/` payload.

## Packages

- `HereticalSolutions.Profiling.DeepProfiling.Weaver.MSBuild`: the complete package (one task class + the `.targets`). Declared first-party dependency: `HereticalSolutions.Profiling.DeepProfiling.Weaving` at the coordinated version (the engine the task drives; Mono.Cecil rides with it). Build-only, not conveyed (`PrivateAssets="all"`, owner decision D-C): `Microsoft.Build.Framework` and `Microsoft.Build.Utilities.Core` `[18.6.3]` — the host MSBuild supplies both at task-execution time, so the nuspec dependency group stays free of them.

The task assembly targets `net10.0` (owner decision D-A): the .NET 10 SDK's MSBuild 18.6 (`dotnet build`) and Unity 7's .NET 10 Core MSBuild both host it; no `netstandard2.0` fallback is needed. Tests target `net10.0`.

## Consumer prerequisites

- The woven output calls `HereticalSolutions.Profiling.DeepProfiling.DeepProfileWeaverRuntime` — the consuming target must reference the `HereticalSolutions.Profiling.DeepProfiling` runtime package (or an assembly containing that type), or the engine skips the assembly with a warning.
- Weaving is opt-in: set `DeepProfileWeaverEnabled=true` in the consuming project. The `.targets` is imported automatically from `buildTransitive/` by the plain `PackageReference`.
- Configuration: `weaver.json` next to the assembly or the project file (or `DeepProfileWeaverConfig` for an explicit path); `DeepProfileWeaverVerbose` forwards to the engine's verbose diagnostics. The task's `Enabled`/`Verbose` parameters override the file when the `.targets` passes them.
- The weave runs in place on `$(TargetPath)` after the output copy (`.woven` temporary write, then overwrite); `InPlace=false` + `OutputPath` writes a copy instead. Incremental rebuilds are safe: already-woven methods are never double-wrapped.

## Task-assembly resolution (recorded assessment)

MSBuild loads the task through `UsingTask AssemblyFile`; on .NET the task's dependencies resolve from the task assembly's own directory. The package therefore ships the engine and Mono.Cecil DLLs beside the task in `buildTransitive/` (verified against MSBuild 18.6: a task assembly in `lib/` with the engine in a separate package folder fails to load; the bundled closure loads and weaves). The engine package remains a declared dependency so the consuming restore installs it at the coordinated version.

## Verification

From the Framework repository root:

```bash
python3 eng/verify-module.py modules/Profiling.DeepProfiling.Weaver.MSBuild
```

The verifier performs locked restore, the Release build, the NUnit task suite (guard paths, configuration resolution and overrides, in-place and output-path weaving over Cecil-built fixtures, Portable PDB handling, idempotency), package/provenance inspection including the `buildTransitive/` payload, and the coordinated-version checks. The third-party closure (`Mono.Cecil` via the engine) has no automated consumer case (Weaving/Codegen precedent — consumer verification deferred to the publication pipeline). See `docs/migration/modules/profiling-deepprofiling-weaver-msbuild.md` for the migration scope and the pending owner actions.