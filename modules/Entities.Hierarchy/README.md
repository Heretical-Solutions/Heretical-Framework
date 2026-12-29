# HereticalSolutions.Entities.Hierarchy

Engine-independent ECS hierarchy for Heretical Framework: a shared parent/child service over
canonical entity references — the pure hierarchy domain. Hierarchy is about hierarchy: this
package carries no world-position math and no entity-backend dependency, so hierarchy exists
without them and works standalone; the world-position domain lives in its own module and depends
on these contracts one-way — never the reverse. The
render module's hierarchy path is a candidate consumer of the hierarchy contract (adaptation is
a separate task).

## Packages

| Package ID | Contents |
|---|---|
| `HereticalSolutions.Entities.Hierarchy` | The `EcsHierarchy` dictionary-backed parent/child service: cycle-rejecting reparenting, child re-parenting on entity removal, child enumeration, ancestry queries, and `ParentChanged` events over canonical `EntityRef`s. |

The package targets `net10.0`, is MIT-licensed, and depends on
`HereticalSolutions.Entities.Hierarchy.Interfaces` and `HereticalSolutions.Entities.Interfaces`
(`EntityRef`). No entity-backend, rendering, Unity, or engine dependency.

## Design notes

- **Builds on the published ECS identity.** The service is keyed by the canonical `EntityRef`
  (slot id, generation, world), so recycled slots and foreign worlds never collide. It owns
  structure only — existence and liveness validation belong to the entity manager.
- **Cycle protection.** `TrySetParent` rejects cycles at construction: a proposed parent that is
  the child itself or one of the child's descendants fails and changes nothing, so the structure
  can never contain a cycle and every ancestry walk terminates.
- **Removal re-parents children.** `TryRemoveEntity` detaches the entity and re-parents each child
  to the removed entity's former parent (or leaves it a root), raising `ParentChanged` for every
  affected link.
- **Single-threaded contract.** Mutations and queries run from one thread and must not be reentrant
  (same contract as the rest of the ECS satellites).

## Example

```csharp
using HereticalSolutions.Entities;
using HereticalSolutions.Entities.Hierarchy;

var hierarchy = new EcsHierarchy();

hierarchy.TrySetParent(child, parent);   // rejected if it would create a cycle
hierarchy.TryRemoveEntity(parent);       // children re-parent to the grandparent (or become roots)
hierarchy.GetAncestors(child);           // nearest ancestor first
```

Tests cover parent linkage, reparenting, child enumeration, ancestry, cycle rejection (including
a deep chain), entity removal with child re-parenting, change events, and generation/world-qualified
reference identity.