# HereticalSolutions.Entities.Hierarchy.Interfaces

Engine-independent ECS hierarchy contracts for Heretical Framework: parent/child management over
canonical entity references. This is the pure hierarchy domain — hierarchy is about hierarchy:
parent/child structure only, with no world-position math types and no entity-backend dependency.

## Packages

| Package ID | Contents |
|---|---|
| `HereticalSolutions.Entities.Hierarchy.Interfaces` | The `IEcsHierarchy` parent/child contract: cycle-rejecting set/remove links, child enumeration, ancestry queries, and `ParentChanged` change events, keyed by canonical `EntityRef`. |

The package targets `net10.0`, is MIT-licensed, and depends only on the BCL and
`HereticalSolutions.Entities.Interfaces` (canonical `EntityRef` identity). It is engine-backend
agnostic: no entity-backend, rendering, or Unity dependency.

## Design notes

- **Entity-reference-keyed structure.** The hierarchy is keyed by full `EntityRef` (slot id,
  generation, world), so recycled slots and foreign worlds never collide. The service owns
  structure only — existence and liveness validation belong to the entity manager.
- **Cycle protection is a contract, not a best effort.** `TrySetParent` rejects a proposed parent
  that is the child itself or one of the child's descendants and leaves the hierarchy unchanged,
  so the structure can never contain a cycle and every ancestry walk terminates.
- **Hierarchy is its own domain.** This package is the pure parent/child domain: structure,
  ancestry, and change events only. World-position composition is a separate domain that consumes
  these contracts one-way — it depends on this package, never the reverse — and carries none of
  its types here. Hierarchy exists without it and works standalone.

## Example

```csharp
using HereticalSolutions.Entities;
using HereticalSolutions.Entities.Hierarchy;

var hierarchy = new EcsHierarchy(); // implementation package

hierarchy.TrySetParent(child, parent);          // rejected if it would create a cycle
hierarchy.GetChildren(parent);                  // insertion-order snapshot
hierarchy.GetAncestors(child);                  // nearest ancestor first
hierarchy.ParentChanged += (child, newParent) => { /* newParent is EntityRef.None when detached */ };
```

See the `HereticalSolutions.Entities.Hierarchy` implementation package README for the concrete
`EcsHierarchy` service. The world-position domain that consumes these contracts lives in its own
module and depends on this package one-way — never the reverse.