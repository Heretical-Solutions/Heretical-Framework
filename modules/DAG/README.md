# HereticalSolutions.DAG

Engine-independent directed acyclic graph contracts and implementation.

## Packages

| Package | Contents | Dependencies |
|---|---|---|
| `HereticalSolutions.DAG.Interfaces` | Read-only and mutable graph/node contracts | None |
| `HereticalSolutions.DAG` | `DAG<T>`, `DAGNode<T>`, and `DAGFactory` | DAG.Interfaces |

Both are version `0.1.0-alpha.1`, target `net10.0`, and have no third-party runtime dependencies.

## Example

```csharp
using HereticalSolutions.DAG;
using HereticalSolutions.DAG.Factories;

var graph = new DAGFactory().BuildDAG<string>();
var root = graph.AddNode("root");
var child = graph.AddNode("child");
graph.AddEdge(root, child);

foreach (var node in graph.TopologicalSort())
{
    // Parents are returned before children.
}
```

Adding an edge that would create a cycle is rejected. Graph and node APIs preserve reciprocal parent/child links.

## Scope

Unrelated graph/tooling, hierarchy, and codegen modules are excluded. No `.meta`, asmdef, Unity, or `Core` source is included. No DI binder is added for the simple factory/graph types.

## Verification

```sh
eng/verify-dag.sh
```

Builds both packages, runs focused graph/node tests, inspects package/provenance, and validates interface-only and implementation consumers with exact dependency closures.

See the [module dossier](../../docs/migration/modules/dag.md) and [verification evidence](../../docs/migration/modules/dag-verification.md).
