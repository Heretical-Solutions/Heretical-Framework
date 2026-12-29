# HereticalSolutions.Entities.Transform.Interfaces

Engine-independent ECS transform contracts for Heretical Framework: the transform domain over the
entity hierarchy — transforms have hierarchy, hierarchy exists without transforms.

## Packages

| Package ID | Contents |
|---|---|
| `HereticalSolutions.Entities.Transform.Interfaces` | The `LocalTransform` value (position/rotation/scale with row-vector TRS composition), the `WorldTransformSnapshot` value (resolved matrix + change version), the `ILocalTransformProvider` seam, and the `IEcsWorldTransformResolver` resolution contract. |

The package targets `net10.0`, is MIT-licensed, and depends on
`HereticalSolutions.Entities.Hierarchy.Interfaces` (the `IEcsHierarchy` the resolver composes
over) and `HereticalSolutions.Entities.Interfaces` (canonical `EntityRef` identity). It is
engine-backend agnostic: no entity-backend, rendering, or Unity dependency.

## Design notes

- **Transforms sit on hierarchy, one way.** The resolution contract composes local matrices down
  the parent chain of an `IEcsHierarchy`; the hierarchy domain knows nothing about transforms and
  does not depend on this package.
- **World transforms are a service, not a render detail.** `IEcsWorldTransformResolver` composes
  local matrices over any `ILocalTransformProvider`, so world positions are available to
  simulations as well as render; the render path may keep a faster private resolve, but the
  shared/consumed version lives here.
- **Change-versioned snapshots.** Snapshot versions start at 1 and bump only on an actual matrix
  change, letting downstream consumers (bounds, culling, replication, render snapshot write-back)
  skip unchanged entities.

## Example

```csharp
using HereticalSolutions.Entities;
using HereticalSolutions.Entities.Hierarchy;
using HereticalSolutions.Entities.Transform;

var hierarchy = new EcsHierarchy();                          // hierarchy package
var provider = ...;                                          // any ILocalTransformProvider
var resolver = new WorldTransformResolver(hierarchy, provider); // Transform package

resolver.ResolveAll();                                       // memoized local->world composition
resolver.TryGetWorldTransform(child, out var snapshot);      // matrix + change version
```

See the `HereticalSolutions.Entities.Transform` implementation package README for the concrete
`WorldTransformResolver` and the component shapes; backend-specific providers live in separate
backend-named modules.