# Heretical Solutions FlowPipeline

Engine-independent flow pipeline for engine-free .NET: a fluent graph builder that constructs a
frozen pipeline DAG, a structural validator, async/sync pipeline compilers that execute the graph
as structured waves of operations, operation wrappers for cross-cutting concerns, a component
factory, a module composition manager, and a persistence integration that serializes the graph
structure to and from DTOs. Nothing here depends on Unity, on a native runtime, or on a DI container.

## Packages

- `HereticalSolutions.FlowPipeline.Interfaces`: the flow-pipeline contracts (graph builder, frozen
  graph snapshot, validator, node/stage-boundary contracts, async/sync compiler contracts, factory,
  and module composition contracts). It depends on nothing (BCL only). See the
  [FlowPipeline.Interfaces module](../FlowPipeline.Interfaces/README.md).
- `HereticalSolutions.FlowPipeline`: the pipeline implementation — `FlowGraphBuilder<TOperation>`,
  `FlowGraph<TOperation>`, `FlowGraphValidator<TOperation>`, `AsyncPipelineCompiler<TOperation>`,
  `SyncPipelineCompiler<TOperation>`, `FlowNodeWrappers`, `FlowPipelineFactory`,
  `FlowModuleManager<TOperation>`, `FlowModuleContext<TOperation>`, and the internal node types.
  It depends on FlowPipeline.Interfaces at `0.1.0-alpha.1`.
- `HereticalSolutions.FlowPipeline.Persistence`: the persistence integration — `FlowGraphSerializer`
  plus `FlowGraphDTO`, `FlowNodeDTO`, and `FlowEdgeDTO`. It depends on FlowPipeline and
  FlowPipeline.Interfaces at `0.1.0-alpha.1`.

All packages target `net10.0`; tests target `net10.0`. The packages are independent of the Unity
source repository and contain no `.meta` or asmdef files. Source `HereticalSolutions.FlowPipeline.V2`
namespaces are normalized to the accepted unversioned `HereticalSolutions.FlowPipeline` namespace
(and the `.Builders`/`.Compilers`/`.Factories`/`.Modules`/`.Persistence`/`.Tests` sub-namespaces).

## Graph construction

`FlowGraphBuilder<TOperation>` is a fluent, stage-centric, cursor-based builder. Position the cursor
(`AtPipelineStart`, `AtStageStart`, `AtStageEnd`, `BeforeStage`, `AfterStage`, `AfterNode`,
`BeforeNode`), then insert operations at the cursor (`Add`, `AddParallel`). Stages are declared with
`AddStage`, `AddStageAfter`, or `AddStageBefore`. `Build()` returns an immutable `IFlowGraph<TOperation>`
snapshot with resolved edges, stage boundaries, and node lookups.

## Pipeline execution

`AsyncPipelineCompiler<TOperation>` compiles a validated graph into an executable async pipeline
delegate using pre-computed execution waves. Nodes in the same wave have all dependencies satisfied
by previous waves. The pipeline executes synchronously when all operations are synchronous; it only
yields to the thread pool when an operation returns a non-completed task. `SyncPipelineCompiler<TOperation>`
wraps the async compiler and exposes a synchronous `Action<CancellationToken>` entry point.

## Persistence

`FlowGraphSerializer` converts a flow graph to a `FlowGraphDTO` (nodes, edges, stages, pipeline
boundaries) and back. Operation payloads are not serialized; the consumer rebinds them via an
`operationRebinder` callback during deserialization, using the `OperationHint` strings captured
during serialization.

## Scope

This module is the FlowPipeline core implementation and its persistence integration. The contracts
package (`HereticalSolutions.FlowPipeline.Interfaces`) landed separately as its own module
(`modules/FlowPipeline.Interfaces/`). The DI binder (`FlowPipelineV2Binder`) defers to a future
`FlowPipeline.DI` module per the D-102 Messaging precedent. The V1 `Flow pipeline` family is superseded
per D-007 and is not imported. The V1 FSM compiler (`FSMPipelineCompiler` and `NamedFlowTransitionEvent`)
is explicitly removed per the module-inventory sanctioned branch; a redesign against the key-based
V2 FSM API is a separate future assignment. The `.meta` sidecars and PLAN/PROGRESS process documents
are excluded. There is no Unity adapter source for this family.

## Verification

Run from the product repository root:

```sh
python3 eng/verify-module.py modules/FlowPipeline
```

The verifier performs locked restore, Release builds, NUnit tests, package/provenance inspection,
and isolated consumers using only local packages. See `docs/migration/modules/flowpipeline.md` for
the approved migration scope and verification evidence.