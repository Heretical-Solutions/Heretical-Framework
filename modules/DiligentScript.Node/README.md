# HereticalSolutions.DiligentScript.Node

Engine-independent DiligentScript node-graph front-end for the Heretical Framework: the
serializable `.dsnode` graph interchange model, its JSON (de)serializer, and the
graph-to-bytecode compiler that turns node graphs into `DiligentProgram` instances for the
landed DiligentScript VM.

## Package

| Package ID | Contents |
|---|---|
| `HereticalSolutions.DiligentScript.Node` | The `.dsnode` model (`DiligentGraphDocument`, `DiligentGraphNode`, `DiligentGraphEdge`, `DiligentNodeKind` vocabulary), the `Newtonsoft.Json`-backed `DiligentGraphSerializer`, and the compiler (`DiligentNodeCompiler`, `DiligentGraphCompileResult`, `DiligentGraphError`): flow edges sequence statements (cycles = loops), data edges feed expression inputs (cycles = compile error), and node kinds map to the bytecode constructs they emit (literals, variables, binary/unary/compare expressions, host calls, event handlers/emission/await, wait, branch, loop, log). |

The package targets `net10.0` and is MIT-licensed. It consumes
`HereticalSolutions.DiligentScript.Bytecode` and `HereticalSolutions.DiligentScript.VM`
(both `0.1.0-alpha.1`, from the landed DiligentScript.VM module) and the exact-pinned
`Newtonsoft.Json` `[13.0.3]` (D-075) for the graph serializer.

## Example

```csharp
using HereticalSolutions.DiligentScript.Node;
using HereticalSolutions.DiligentScript.VM;

var binder = new DiligentHostBinder();
binder.Bind("Mark", (Func<int>)(() => 1));

var graph = new DiligentGraphDocument { id = "demo" };
graph.nodes.Add(new DiligentGraphNode("entry", DiligentNodeKind.ENTRY));
graph.nodes.Add(new DiligentGraphNode("call", DiligentNodeKind.CALL) { callTarget = "Mark" });
graph.edges.Add(new DiligentGraphEdge("entry", "call"));

var result = new DiligentNodeCompiler(binder.Manifest).Compile(graph);
if (!result.Success)
    throw new InvalidOperationException(string.Join("; ", result.Errors));

var table = new DiligentOpcodeTable();
DiligentDefaultOpcodes.Register(table);
table.Freeze();

var machine = new DiligentStackMachine(table, bindings: binder.BuildTable());
machine.LoadProgram(result.Program);
machine.Run(); // result.Listing holds the disassembled bytecode
```

Graphs round-trip through JSON with `DiligentGraphSerializer.ToJson`/`FromJson`
(indented, null-ignoring settings). Event-handler graphs compile to an event server: the
main fiber parks so late signals still spawn handler fibers.

## Scope

This module is the DiligentScript node-graph front-end (family inventory B.10; the second
half of the batch-9 import-order Wave D step 6 unit after the landed
`DiligentScript.VM`/Bytecode module). The `DiligentScript.Lang` (ANTLR4 front-end) package
is a separate module and is not imported here; `DiligentScript.Unity` (UPM adapter) is
deferred. The Stanley Script/Stanley VM families are superseded entirely by DiligentScript
(owner decision 2026-12-17) and are excluded. No Unity payload, `.meta` files, or asmdefs
are included; the source asmdef's unused `Heretical.Logging.Interfaces` reference and its
dangling GUID reference are dropped with the recorded body-level census (see the dossier).

## Verification

From the product repository root:

```sh
python3 eng/verify-module.py modules/DiligentScript.Node
python3 eng/release-manifest.py --verify
python3 eng/import-module.py modules/DiligentScript.Node --verify --source <source-repository>
```

This validates the package, the 8 re-hosted tests, package contents and dependency
metadata, and exact source provenance at the pinned revision. No automated consumer case:
the Newtonsoft.Json closure cannot be satisfied from the packed-artifacts-only consumer
feed (the LiteNetLib/DearImGui/Codegen precedent — consumer verification is deferred to
the publication pipeline).

See the [module dossier](../../docs/migration/modules/diligentscript-node.md).