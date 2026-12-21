# com.hereticalsolutions.profiling.deepprofiling.weaver.unity.coreclr

Unity 7 CoreCLR profile adapter for the Heretical Framework deep-profiling IL weaver: the
Unity `ILPostProcessor` host that drives the engine-independent weaving engine, plus the
Project Settings page that writes its configuration.

- Ported from `Assets/Scripts/Framework/ProfilingV2.DeepProfiling.Weaver/` at source pin
  `e095e8099479b0028f83e968934f43380af4cd0d` (the ported logic is byte-identical except the
  documented generation-suffix namespace strip and settings-page-path cleanup recorded in the
  module's `migration.json`).
- Editor assembly: `Unity.HereticalSolutions.Profiling.DeepProfiling.CodeGen`.
  **This asmdef name is load-bearing**: Unity detects IL post-processors by an asmdef-name
  heuristic (a name starting with `Unity.` and ending in `.CodeGen`, `.Compiler`,
  `.Compiler.Client`, `.Compiler.Tests`, or `.CodeGen.Tests`), not by scanning for
  `ILPostProcessor` subclasses. Renaming the asmdef to the bare `Heretical.*` convention
  would silently stop the weaver from running (no post-processing, no error). Do not rename it.
- Installed via a Git URL pointing at this package inside the public `Heretical-Framework`
  repository:
  `https://github.com/Heretical-Solutions/Heretical-Framework.git?path=/modules/Profiling.DeepProfiling.Weaver.Unity/src/com.hereticalsolutions.profiling.deepprofiling.weaver.unity.coreclr`
- Supported runtime: Unity 7000.0 CoreCLR editor (net10.0 dependency profile). The legacy
  Mono/netstandard profile, when authored, ships separately as an unsuffixed package id and
  must not be installed together with this one.

## Dependencies (Option C)

This package declares **no package dependencies**: a UPM package cannot resolve its own
dependencies. The consuming project installs the engine NuGet package at the project level
first, then this adapter:

- `HereticalSolutions.Profiling.DeepProfiling.Weaving` `0.1.0-alpha.1` (the engine; it
  itself depends on `Mono.Cecil` `[0.11.4]`)

The `Editor` asmdef references the engine DLL by bare name through `precompiledReferences`;
it resolves against the project-provided DLL via the generated ReferencePath bridge
(`eng/unity-nuget-reference-path.py`, `docs/migration/upm-distribution.md` section 9).

**Mono.Cecil is deliberately NOT listed in `precompiledReferences`.** Unity's SDK
automatically injects `Mono.Cecil.dll`/`.Rocks`/`.Pdb`/`.Mdb` and
`Unity.CompilationPipeline.Common.dll` into any project whose asmdef carries the ILPP name
shape (Unity.Sdk `Sdk.targets`, `IsILPostProcessor` condition). A bridged Mono.Cecil
reference would collide with the SDK-injected copy, so the host asmdef names only the engine
DLL. At ILPP run time the engine binds against the editor's bundled Mono.Cecil (0.11.6 in
Unity 7000.0a23); the engine's compile-time 0.11.4 pin is API- and runtime-compatible with
it (verified at landing; see the module dossier).

The runtime companion `HereticalSolutions.Profiling.DeepProfiling` `0.1.0-alpha.1` is NOT a
compile reference of this adapter — the engine resolves the runtime type by full name at
weave time. Install it at the project level when consuming woven output, and configure the
assembly prefixes on the settings page (the default `Assembly-CSharp` prefix is the Unity
player-assembly convention).

## Contents

- `Editor/DeepProfileWeaverILPostProcessor.cs` — the Unity `ILPostProcessor` host. All
  rewriting happens in the engine (`WeaverEngine`); this type only adapts Unity's contract:
  assembly-name filtering, test-run skipping, diagnostics translation, and handing the
  compiled image to the engine. Configuration is read from
  `ProjectSettings/HereticalProfilingV2.Weaver.json` (the engine's settings path) because
  the post-processor runs out of process from the editor and cannot reference editor code.
- `Editor/DeepProfileWeaverSettingsProvider.cs` — the Project Settings page
  (`Project/Heretical Solutions/Profiling Weaver`) that edits that configuration file and
  requests the recompile that applies it. Editor-only; not portable.