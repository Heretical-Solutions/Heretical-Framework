# HereticalSolutions.DiligentScript.Lang

Engine-independent DiligentLang front-end for the Heretical Framework: the ANTLR4-generated
lexer/parser for the DiligentLang grammar and the hand-written compiler that lowers
DiligentLang source (locals/globals, control flow, functions, async/await, events, shapes,
processes, REPL expressions) to `DiligentProgram` bytecode with diagnostic reporting.

## Packages

| Package ID | Contents |
|---|---|
| `HereticalSolutions.DiligentScript.Lang` | The DiligentLang compiler: `DiligentLangCompiler` (parse → analyze → emit, `Compile`/`CompileExpression`, did-you-mean diagnostics via `DiligentLangErrorListener`), `DiligentLangEmitter` (visitor lowering to bytecode), `DiligentLangScope` (lexical scope, slots, break labels, shapes), `DiligentCompilationResult`/`DiligentCompileError` (public result surface), and the ANTLR 4.13.1-generated `DiligentLangLexer`/`DiligentLangParser`/`DiligentLangParserVisitor`/`DiligentLangParserBaseVisitor` (byte-identical generator output; `Generated/`). The first-party `Grammars/DiligentLangLexer.g4` + `DiligentLangParser.g4` ship beside the generated code as the grammar source of record (not compiled, not packed). |

The package targets `net10.0` and is MIT-licensed. It consumes the landed
`HereticalSolutions.DiligentScript.Bytecode` and `HereticalSolutions.DiligentScript.VM`
packages (`0.1.0-alpha.1`; the VM module of the same batch-9 wave) and one runtime
third-party dependency: `Antlr4.Runtime.Standard` `[4.13.1]` (BSD-3-Clause, the ANTLR
Organization runtime matching the generator version recorded in the generated-file headers;
zero transitive dependencies on `net10.0`). See
[`THIRD_PARTY_NOTICES.md`](../../THIRD_PARTY_NOTICES.md) and the [module dossier](../../docs/migration/modules/diligentscript-lang.md).

## Example

```csharp
using HereticalSolutions.DiligentScript.VM;
using HereticalSolutions.DiligentScript.Lang;

var binder = new DiligentHostBinder();
binder.Bind("AddNumbers", (Func<int, int, int>)((a, b) => a + b));

var compiler = new DiligentLangCompiler(binder.Manifest);
var result = compiler.Compile(@"
local function compute()
    return AddNumbers(2, 3) * 4
end
return compute()
");

if (!result.Success)
    throw new Exception(string.Join("; ", result.Errors));

var table = new DiligentOpcodeTable();
DiligentDefaultOpcodes.Register(table);
table.Freeze();

var machine = new DiligentStackMachine(table, bindings: binder.BuildTable());
machine.LoadProgram(result.Program);
machine.Run();

Console.WriteLine(result.Listing);  // disassembly
Console.WriteLine(machine.ExitCode.Numeric); // 20
```

## Scope

This module is the DiligentLang front-end of the DiligentScript family (family inventory
B.10). It consumes the landed `DiligentScript.Bytecode` and `DiligentScript.VM` packages
(the VM module of the same wave); `DiligentScript.Node` (Newtonsoft.Json node executor)
is a separate module and is not imported here. `DiligentScript.Unity` (UPM adapter, the
only external consumer of `DiligentLangCompiler` outside tests) is deferred. The Stanley
Script/Stanley VM families are superseded entirely by DiligentScript (owner decision
2026-12-17) and are excluded. No Unity payload, `.meta` files, or asmdefs are included;
the source assembly-definition edges (`Core`, a dangling VM GUID reference, and
`Heretical.Logging.Interfaces` — zero body usage) are dropped, with VM/Bytecode
consumption via explicit project references.

Import adaptations (all recorded in the module manifest and dossier): the four
ANTLR-generated files land byte-identical to the pinned generator output (ANTLR 4.13.1);
the project suppresses `CS3021` (type-level `[CLSCompliant(false)]` on generated types)
and `CS1591` (undocumented public members in the hand-written files) rather than
rewriting source; the two first-party `.g4` grammars and the `SampleScript1.ds` test
sample are placed at the pinned blob bytes (the import tool's copy path accepts only
`.cs`/`.md`); the re-hosted `DiligentLangTests` fixture inlines the shared family test
harness's three-line table construction against the same public VM API (this module's
test project does not reference a sibling module's test project) and resolves
`SampleScript1.ds` from the test output directory; the source family's cold-compile
benchmark — excluded from the VM landing because it required this module — re-hosts as
`DiligentLangBenchmarkTests`.

## Verification

From the product repository root:

```sh
python3 eng/verify-module.py modules/DiligentScript.Lang
python3 eng/release-manifest.py --verify
python3 eng/import-module.py modules/DiligentScript.Lang --verify --source <unity-source>
```

This validates the package, the 29 re-hosted tests (28 compiler fixtures + the
cold-compile benchmark), package contents and dependency metadata, and exact source
provenance at the pinned revision. No automated consumer case is declared: the package
closure includes the third-party `Antlr4.Runtime.Standard` 4.13.1, which the clean-consumer
checker's coordinated-version requirement cannot represent (the DearImGui, Codegen, and
Physics.Jolt precedents); the module build, locked restore, and test suite are the
authoritative closure evidence.