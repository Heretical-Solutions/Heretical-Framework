# Profiling.DeepProfiling.Weaver.Unity — UPM adapter module (Unity 7 CoreCLR profile)

Port of the Unity deep-profiling IL weaver host (`ProfilingV2.DeepProfiling.Weaver`, two
source files) into a Git-installable UPM **source** package, in the standard module layout:

```text
modules/Profiling.DeepProfiling.Weaver.Unity/
├── migration.json                 # provenance: source pin, hashes, authored files
├── README.md                      # this file
└── src/
    └── com.hereticalsolutions.profiling.deepprofiling.weaver.unity.coreclr/   # the actual UPM package root
        ├── package.json
        ├── LICENSE.md, README.md
        ├── Editor/                # asmdef + the 2 ported sources (retained GUIDs)
        └── (folder .meta files)
```

The UPM package root is the nested folder containing `package.json` — NOT the module folder —
so module documentation and provenance never mix into the published package payload.

## Distribution model (Option C: project-level NuGet first, then UPM adapter)

The engine-independent weaving engine is NOT vendored and NOT a UPM dependency. The consuming
project installs the engine NuGet package at the project level first (native MSBuild NuGet),
then this adapter:

- `HereticalSolutions.Profiling.DeepProfiling.Weaving` `0.1.0-alpha.1`

The asmdef `precompiledReferences` (bare `.dll` names) resolve against the project-provided
DLLs via the generated ReferencePath bridge (`eng/unity-nuget-reference-path.py`;
`docs/migration/upm-distribution.md` §9). No NuGetForUnity TFM trimming, no runtime downloads,
no vendored DLLs (owner rule 2026-12-12, D-105).

**Mono.Cecil is deliberately not bridged.** Unity's SDK automatically injects
`Mono.Cecil.dll`/`.Rocks`/`.Pdb`/`.Mdb` and `Unity.CompilationPipeline.Common.dll` into any
project whose asmdef carries the ILPP name shape (Unity.Sdk `Sdk.targets`,
`IsILPostProcessor` condition; verified in `Unity.Sdk.1.0.138.nupkg`, lines 56–64). A bridged
Mono.Cecil reference would collide with the SDK-injected copy, so the host asmdef names only
the engine DLL.

## The asmdef name is load-bearing (owner decision D-D, 2026-12-20)

Unity detects IL post-processors by an asmdef-**name heuristic**, not by scanning for
`ILPostProcessor` subclasses: `IsCodeGenOrCompilerAssembly` is true iff the asmdef name
starts with `Unity.` AND ends with `.Compiler`, `.Compiler.Client`, `.Compiler.Tests`,
`.CodeGen`, or `.CodeGen.Tests` (verified in Unity 7000.0.0a23 `AsmDefToCSProjLib`). The
source name `Unity.HereticalSolutions.Profiling.CodeGen` has exactly this shape. The landed
asmdef keeps the shape — `Unity.HereticalSolutions.Profiling.DeepProfiling.CodeGen` — adding
only the DeepProfiling segment for module specificity. Renaming it to the bare
`Heretical.*.Editor.CoreCLR` product convention would SILENTLY stop the weaver from running
(no post-processing, no error). Do not rename it.

## Mono.Cecil 0.11.4 → 0.11.6 skew (owner decision D-E, verified at landing)

The engine is pinned `Mono.Cecil [0.11.4]`; the Unity 7000.0.0a23 SDK injects
**Mono.Cecil 0.11.6** (`Sdk/tasks/net10.0/Mono.Cecil.dll`, assembly version 0.11.6.0). At ILPP
run time the engine binds against 0.11.6, not its compile-time pin. Verified safe at landing:

- Compile: the engine sources compile 0 warnings / 0 errors against the SDK's 0.11.6
  `Mono.Cecil`/`.Rocks`/`.Pdb` with the product's exact compiler settings (net10.0,
  LangVersion 9.0, warnings-as-errors).
- Runtime: the engine's 39-test suite (real Cecil weave round-trips, symbol read/write,
  guard/self-exclusion/config pins) passes with the test output's Cecil DLLs swapped to the
  SDK's 0.11.6 copies.

The engine uses only stable 0.11.x API (`AssemblyDefinition.ReadAssembly/Write`,
`ReaderParameters`/`WriterParameters`, `ModuleDefinition.ImportReference`, `ILProcessor`,
`OpCodes`, `body.SimplifyMacros`/`OptimizeMacros`, `PdbReaderProvider`/`PdbWriterProvider`,
`AssemblyNameDefinition`, sequence points). No pin bump is needed; the engine module (#272)
is untouched by this landing. Full evidence in
`docs/migration/modules/profiling-deepprofiling-weaver-unity.md`.

## Provenance

- Source: `Assets/Scripts/Framework/ProfilingV2.DeepProfiling.Weaver/` at pin
  `e095e8099479b0028f83e968934f43380af4cd0d` (read-only). The two `.cs` files land with the
  documented D-015 namespace strip (`HereticalSolutions.Profiling.V2.DeepProfiling.Weaver` →
  `HereticalSolutions.Profiling.DeepProfiling.Weaver`) and the settings-page-path cleanup;
  the three `.meta` sidecars stay byte-identical to the pin (Unity-generated GUIDs preserved,
  uniqueness-verified product-wide).
- The source asmdef is retargeted, not dropped: `ProfilingV2.DeepProfiling.Weaver.asmdef`
  (sha256 `0d818b82a99a3974e8bf0227dddd51f1e40ab0bf0d1a74cf1ec0aa4e7f399d72`) becomes
  `Editor/Unity.HereticalSolutions.Profiling.DeepProfiling.CodeGen.asmdef` (name/rootNamespace
  per above; the sibling-engine GUID reference becomes the engine DLL `precompiledReference`).
  Its `.meta` keeps the pinned GUID `c44ce032333ca65ecad62e066cbfbecb` byte-identically
  (Unity preserves `.meta` GUIDs across renames).
- Dossier: `docs/migration/modules/profiling-deepprofiling-weaver-unity.md`.
- Engine dossier (host-agnostic design):
  `docs/migration/modules/profiling-deepprofiling-runtime-weaving.md`.

## Pending owner actions

- Unity 7 a23 editor compile confirming the ILPP runs end-to-end (assembly generated by the
  editor, weaver invoked, diagnostics surfaced) and the SettingsProvider page smoke test.
- Consumer install: engine NuGet `HereticalSolutions.Profiling.DeepProfiling.Weaving`
  `0.1.0-alpha.1` at the project level first, then this adapter via Git URL, then
  `eng/unity-nuget-reference-path.py`.
- Optional (separate owner decision): broadening the host's carried early-exclusion prefix
  literal `HereticalSolutions.Profiling.V2` in `DeepProfileWeaverILPostProcessor.WillProcess`
  to the engine's D-3-broadened `HereticalSolutions.Profiling`. Kept verbatim per the
  worker-contract step 6b exemption (activating a dead guard is a behavior change requiring
  its own owner-approved PR); the engine-level exclusion already prevents weaving of
  framework assemblies. See the dossier.