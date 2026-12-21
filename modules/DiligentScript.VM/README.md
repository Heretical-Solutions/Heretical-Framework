# HereticalSolutions.DiligentScript.VM

Engine-independent DiligentScript virtual machine for the Heretical Framework: the bytecode
data model (values, instructions, programs, builder, verifier, text assembler/disassembler)
and the execution engine (stack machine, cooperative fibers, timer/event/task resumptions,
schedulers, host binding, opcode table, and debug view).

## Packages

| Package ID | Contents |
|---|---|
| `HereticalSolutions.DiligentScript.Bytecode` | The bytecode data model: `DiligentValue`, `EDiligentValueKind`, `DiligentInstruction`, `EDiligentOpcode`, `DiligentOperand`, `EDiligentOperandKind`, `DiligentProgram` (+ `DiligentProgramMetadata`, `DiligentDebugMap`, `DiligentShapeInfo`, `DiligentFunctionInfo`), `DiligentBytecodeBuilder`, `DiligentProgramVerifier` (+ `DiligentVerificationError`), the `.dsbc` text `DiligentAssembler`/`DiligentDisassembler`, `DiligentOpcodeSignatures`, `DiligentMnemonics`, `DiligentList`, and `DiligentScriptObject`. Pure BCL; no first-party dependencies. |
| `HereticalSolutions.DiligentScript.VM` | The execution engine: `DiligentStackMachine` (fibers, call frames, mailbox, tick budgets), `DiligentFiber`/`DiligentFiberState`/`DiligentFiberSnapshot`, resumptions (`DiligentTimerResumption`, `DiligentEventResumption`, `DiligentTaskResumption`, `DiligentJoinResumption`, `DiligentFiberJoinResumption`, `IDiligentResumption`), clocks (`IDiligentClock`, `DiligentSystemClock`, `DiligentManualClock`), schedulers (`IDiligentScheduler`, `DiligentImmediateScheduler`, `DiligentUpdateScheduler`, `DiligentThreadPoolScheduler`, `DiligentDedicatedThreadScheduler`), host binding (`DiligentHost`, `DiligentHostBinder`, `DiligentBindingTable`, `DiligentEnvironmentManifest`, function/variable/event bindings, `DiligentScriptCallableAttribute`, reflection and typed bindings, marshalling), `DiligentOpcodeTable` + `DiligentDefaultOpcodes`, `DiligentTypeRegistry`, `DiligentTypeConversions`, `DiligentBlackboard`, and `DiligentDebugView`. |

Both packages target `net10.0` and are MIT-licensed. The VM package consumes
`HereticalSolutions.DiligentScript.Bytecode`, `HereticalSolutions.Logging.Interfaces`, and
`HereticalSolutions.Asynchronous` (all `0.1.0-alpha.1`); there are no runtime third-party
dependencies.

The source `DiligentScript.VM.Interfaces` folder lands inside the VM package rather than as a
separate `.Interfaces` package: its contracts (`IDiligentScheduler`, `IDiligentResumption`,
`IDiligentDebugView`, `IDiligentTypeRegistry`, `IDiligentTypeConversions`, `IDiligentClock`)
reference concrete VM types (`DiligentStackMachine`, `DiligentFiber`, `DiligentExecutionContext`,
`EDiligentFiberState`) and `DiligentValue`, so splitting them into their own project would
create a project cycle between the contracts and the implementation that consumes them. See
the [module dossier](../../docs/migration/modules/diligentscript-vm.md).

## Example

```csharp
using HereticalSolutions.DiligentScript;
using HereticalSolutions.DiligentScript.VM;

var table = new DiligentOpcodeTable();
DiligentDefaultOpcodes.Register(table);
table.Freeze();

var builder = new DiligentBytecodeBuilder("demo");
builder.Emit(EDiligentOpcode.LDI, DiligentOperand.Slot(0), DiligentOperand.Inline(21));
builder.Emit(EDiligentOpcode.LDI, DiligentOperand.Slot(1), DiligentOperand.Inline(21));
builder.Emit(EDiligentOpcode.MUL_I, DiligentOperand.Slot(0), DiligentOperand.Slot(0), DiligentOperand.Slot(1));
builder.Emit(EDiligentOpcode.HALT);

var machine = new DiligentStackMachine(table);
machine.LoadProgram(builder.Build());
machine.Run();

long result = machine.MainFiberExitFrame[0].Numeric; // 441
```

Host members are exposed to scripts explicitly: `DiligentHostBinder` scans a target object for
`[DiligentScriptCallable]` members, binds functions/events/variables, and produces the
`DiligentBindingTable` and `DiligentEnvironmentManifest` that `DiligentHost` drives. Sandboxing
is opt-in per process via `DiligentProcessOptions`; script-side type resolution goes through
`IDiligentTypeRegistry` (the whitelist), and value conversion through `IDiligentTypeConversions`
(an explicit, checked matrix — no truthiness of arbitrary values).

## Scope

This module is the DiligentScript VM/Bytecode family (family inventory B.10, import-order
Wave D step 6). The `DiligentScript.Lang` (ANTLR4 front-end) and `DiligentScript.Node`
(Newtonsoft.Json node executor) packages are separate modules and are not imported here; the
VM does not inherit ANTLR or Newtonsoft dependencies. `DiligentScript.Unity` (UPM adapter) is
deferred. The Stanley Script/Stanley VM families are superseded entirely by DiligentScript
(owner decision 2026-12-17) and are excluded. No Unity payload, `.meta` files, or asmdefs are
included.

## Verification

From the product repository root:

```sh
python3 eng/verify-module.py modules/DiligentScript.VM
python3 eng/release-manifest.py --verify
python3 eng/import-module.py modules/DiligentScript.VM --verify
```

This validates both packages, the 105 re-hosted tests, package contents and dependency
metadata, exact source provenance at the pinned revision, and clean consumers for the
bytecode-only and full VM package closures from the produced local packages.

See the [module dossier](../../docs/migration/modules/diligentscript-vm.md).