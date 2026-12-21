# HereticalSolutions.FlowPipeline.Interfaces

Engine-independent contracts for Heretical Framework flow pipelines.

## Package

- Package ID: `HereticalSolutions.FlowPipeline.Interfaces`
- Package version: `0.1.0-alpha.1` (initial pre-release; unpublished)
- Target frameworks: `net10.0`
- Runtime dependencies: none (BCL only)
- License: MIT

Contains the flow-pipeline contract surface: the fluent graph builder (`IFlowGraphBuilder<TOperation>`),
the frozen graph snapshot (`IFlowGraph<TOperation>`), the structural validator (`IFlowGraphValidator<TOperation>`,
`FlowValidationError`, `EFlowValidationSeverity`), the node and stage-boundary contracts
(`IFlowNode<TOperation>`, `IStageBoundaryNode<TOperation>`), the async/sync pipeline compiler contracts
(`IAsyncPipelineCompiler<TOperation>`, `ISyncPipelineCompiler<TOperation>`), the component factory
(`IFlowPipelineFactory`), and the module composition contracts (`IFlowModule<TOperation>`,
`IFlowModuleContext<TOperation>`, `IFlowModuleManager<TOperation>`). It does not contain the pipeline
implementation, compilers, validator implementation, module manager implementation, Persistence/FSM
integrations, Unity integration, `.meta` files, asmdefs, or the discarded `Core` assembly.

## Example

```csharp
using System.Threading;
using System.Threading.Tasks;
using HereticalSolutions.FlowPipeline;

// `factory` comes from the flow pipeline implementation package.
IFlowGraphBuilder<int> builder = factory.CreateBuilder<int>();
builder.AddStage("Combat")
    .AtStageStart("Combat")
    .Add(Initialize)
    .AtStageEnd("Combat")
    .Add(Cleanup);
IFlowGraph<int> graph = builder.Build();

Func<CancellationToken, IProgress<float>, Task> pipeline =
    factory.CreateAsyncCompiler<int>().Compile(graph);
```

## Scope

This package is the contracts boundary of the FlowPipeline family (D-026/D-027): the source
contracts folder is imported as its own module. The target namespace and package identifiers
drop the source generation suffix per the product generation-suffix policy; original identifiers
remain only in `sourcePath`/provenance (see the dossier). The pipeline core implementation, its
test suite, the Persistence integration, and the superseded predecessor family are separate
migration candidates. There is no DI binder in the source contracts (D-017 binder-less).

## Verification

Run from the product repository root:

```sh
python3 eng/verify-module.py modules/FlowPipeline.Interfaces
```

Builds the package on `net10.0`, runs the authored contract tests, inspects package/provenance, and
compiles an interface-only consumer with the exact declared closure (the package itself).

See the [module dossier](../../docs/migration/modules/flowpipeline-interfaces.md).