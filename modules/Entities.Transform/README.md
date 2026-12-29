# HereticalSolutions.Entities.Transform

Engine-independent ECS transform service for Heretical Framework: per-frame world-transform
resolution over the entity hierarchy, so simulation worlds — not just render — can consume world
positions. Transforms have hierarchy: the resolver walks the hierarchy to compose world transforms;
the hierarchy domain itself carries no transform math and does not depend on this package.

## Packages

| Package ID | Contents |
|---|---|
| `HereticalSolutions.Entities.Transform` | The `WorldTransformResolver` (memoized local-to-world composition with change-versioned snapshots and a defensive cycle guard) and the `LocalTransformComponent` / `WorldTransformSnapshotComponent` component shapes (plain backend-neutral structs). |

The package targets `net10.0`, is MIT-licensed, and depends on
`HereticalSolutions.Entities.Transform.Interfaces`, `HereticalSolutions.Entities.Hierarchy.Interfaces`,
and `HereticalSolutions.Entities.Interfaces`. Backend-agnostic: no entity-backend, rendering,
Unity, or engine dependency — backend-specific local-transform providers ship in separate
backend-named modules (one per backend).

## Design notes

- **Resolution is memoized, not per-query ancestor walks.** `ResolveAll` composes each entity's
  local matrix with its parent's resolved world matrix once per pass (row-vector convention:
  `local * parentWorld`, identical composition to the render math's TRS). An entity without a
  local transform contributes identity but still propagates its ancestors' chain (grouping nodes).
- **Cycle protection, twice over.** The hierarchy contract (`IEcsHierarchy`) rejects cycles at
  construction; `WorldTransformResolver` additionally seeds an identity before recursing, so even
  a corrupted external parent chain cannot recurse infinitely.
- **Snapshots persist across passes.** Entities outside the current provider set keep their last
  resolved snapshot; `TryRemoveEntity` is the explicit eviction point for despawned entities.
  Versions start at 1 and bump only on an actual matrix change.
- **Components are plain structs.** `LocalTransformComponent` and `WorldTransformSnapshotComponent`
  carry no backend attributes — any ECS component store (or your own provider) can hold them.

## Example

```csharp
using HereticalSolutions.Entities;
using HereticalSolutions.Entities.Hierarchy;
using HereticalSolutions.Entities.Transform;

var hierarchy = new EcsHierarchy();
var provider = ...;                        // any ILocalTransformProvider over your component
                                           // store — backend-named modules ship ready-made ones

var resolver = new WorldTransformResolver(hierarchy, provider);
resolver.ResolveAll();

if (resolver.TryGetWorldTransform(child, out var snapshot))
{
    // snapshot.Matrix is the composed world transform; snapshot.Version
    // bumps only when the matrix actually changed.
}
```

Tests cover root/local identity, multi-level composition, rotation/scale composition, grouping
nodes (ancestors without transforms), version semantics across passes, reparenting effects,
snapshot eviction, provider-driven re-resolution, and the defensive cycle guard over a corrupted
parent chain.