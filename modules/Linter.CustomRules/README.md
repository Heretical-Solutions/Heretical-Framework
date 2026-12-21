# HereticalSolutions.Linter.CustomRules

Roslyn analyzer and code-fix sources for the **LINT0001–LINT0008** custom rule
family, migrated verbatim from
`Assets/Scripts/Framework/Linter.CustomRules/` of
`Heretical-Unity-Projects` at pin `e095e8099479b0028f83e968934f43380af4cd0d`.

## Why the files are `.cs.txt`

The `.cs.txt` extension is **intentional and load-bearing** (owner decision,
2026-12-21):

- In the source Unity project these files must not be compiled by Unity itself.
  Unity's `TextScriptImporter` ignores `.txt` assets, so the folder stays
  inert inside the editor while remaining versioned source.
- The files are **codegen source**: they are compiled *at lint time* by the
  landed `HereticalSolutions.Linter` tooling (`DotnetLinter`) into a
  runtime-generated analyzer project, used as guardrails during a lint run,
  and the generated project is deleted afterwards.

Do not rename the files to `.cs` inside any Unity-tracked tree, and do not add
`.meta` sidecars — this module is an engine-independent source tree.

## The pipeline (DotnetLinter seam)

Consumption seam: `modules/Linter/src/HereticalSolutions.Linter/DotnetLinter.cs`
(`CompileCustomAnalyzers`, ~lines 221–296; analyzer DLL injection ~lines 613–641).

1. A consumer constructs `DotnetLinter` with
   `customAnalyzerSourceDir` pointed at this folder (or a copy of it). In the
   source Unity project the wiring is
   `Linter.Unity/Editor/LinterInvoker.cs:186`
   (`Application.dataPath/Scripts/Framework/Linter.CustomRules`), passed to the
   constructor at `LinterInvoker.cs:473` and `:482`.
2. `CompileCustomAnalyzers` scans the directory for `*.cs` **and** `*.cs.txt`
   (the seam accepts both so plain .NET consumers can use `.cs` while the Unity
   tree keeps `.cs.txt`), copies every file into a temp build directory
   (`%TEMP%/linter_analyzer_build_<guid>`) **stripping the trailing `.txt`**.
3. It generates a runtime csproj — `Linter.CustomRules.csproj`,
   `netstandard2.0`, `AssemblyName Linter.CustomRules`, package references
   `Microsoft.CodeAnalysis.CSharp` 4.8.0,
   `Microsoft.CodeAnalysis.CSharp.Workspaces` 4.8.0, `System.Composition`
   8.0.0 — and runs `dotnet build -c Release`.
4. The resulting `Linter.CustomRules.dll` is cached in
   `compiledAnalyzerDllPath`. During the lint run the DLL is copied next to the
   temporary `dotnet format` project and loaded via `<Analyzer Include="..." />`,
   so the LINT0001–LINT0008 diagnostics (and their fixes) act as guardrails on
   the linted sources.
5. After the run, everything the seam created — temp build directory, generated
   csproj, copied DLL — is removed through `tempFilesToCleanup`
   (`DotnetLinter.cs` cleanup loop, ~lines 432–487). Nothing persists.

The rule sources are never compiled into the `HereticalSolutions.Linter`
package itself; the package only carries the seam.

## Rule inventory

| Rule | Analyzer | Code fix |
|---|---|---|
| LINT0001 | `Lint0001MethodArgumentIndentationAnalyzer.cs.txt` | `Lint0001CodeFixProvider.cs.txt` |
| LINT0002 | `Lint0002ChainedExpressionAnalyzer.cs.txt` | `Lint0002CodeFixProvider.cs.txt` |
| LINT0003 | `Lint0003MethodDeclarationParamsAnalyzer.cs.txt` | `Lint0003CodeFixProvider.cs.txt` |
| LINT0004 | `Lint0004BaseListAnalyzer.cs.txt` | `Lint0004CodeFixProvider.cs.txt` |
| LINT0005 | `Lint0005StatementBlankLinesAnalyzer.cs.txt` | `Lint0005CodeFixProvider.cs.txt` |
| LINT0006 | `Lint0006LambdaIndentationAnalyzer.cs.txt` | `Lint0006CodeFixProvider.cs.txt` |
| LINT0007 | `Lint0007LogicalOperatorAnalyzer.cs.txt` | `Lint0007CodeFixProvider.cs.txt` |
| LINT0008 | `Lint0008TernaryOperatorAnalyzer.cs.txt` | `Lint0008CodeFixProvider.cs.txt` |

Shared helper: `LinterTriviaHelpers.cs.txt`.

All 17 sources declare `namespace HereticalSolutions.Linter.CustomRules`,
reference only `Microsoft.CodeAnalysis*` / `System.Composition` APIs (the exact
package set the generated project provides), and are byte-identical to the
source pin (see `migration.json`).

## Verification

On 2026-12-21 the 17 sources were compiled with the exact generated-project
recipe above (`dotnet` 10.0.301, Roslyn 4.8.0): **0 errors**, producing
`Linter.CustomRules.dll` (52,736 bytes). The build emitted 16 advisory
warnings only (`RS1036` EnforceExtendedAnalyzerRules, `RS2008` analyzer release
tracking) — expected for analyzer projects and harmless for the runtime
build. Behavior-level caveats noted in the source project's own assessment
(e.g. `ExtractMeaningfulTrivia` handling of `#if`/`#region` directives) are
recorded in the migration dossier and were not remediated here: the owner
decision is to migrate the sources verbatim with the pipeline intact.

## Provenance

- Source repository: `https://github.com/Heretical-Solutions/Heretical-Unity-Projects`
- Source revision (pin): `e095e8099479b0028f83e968934f43380af4cd0d`
- Source path: `Assets/Scripts/Framework/Linter.CustomRules/`
- Migration record: `migration.json` (this folder)
- Dossier: `docs/migration/modules/linter-customrules.md`