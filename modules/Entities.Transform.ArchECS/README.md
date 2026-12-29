# HereticalSolutions.Entities.Transform.ArchECS

Arch ECS backend for Heretical Framework entity transforms: the Arch-backed local-transform
provider that feeds the backend-agnostic `WorldTransformResolver`
(`HereticalSolutions.Entities.Transform`). Following the repository convention, backend-specific
code lives in a module with the backend named at the end; the transform domain itself stays
engine-agnostic.

## Packages

| Package ID | Contents |
|---|---|
| `HereticalSolutions.Entities.Transform.ArchECS` | The `ArchLocalTransformProvider`: reads `LocalTransformComponent` from an `Arch.Core.World` and maps canonical `EntityRef`s to native entities through the entity manager's registration. |

The package targets `net10.0`, is MIT-licensed, and depends on
`HereticalSolutions.Entities.Transform`, `HereticalSolutions.Entities.Transform.Interfaces`,
`HereticalSolutions.Entities.Interfaces`, and `Arch` 2.1.0 (exact, central pin — the landed pin
reused from `HereticalSolutions.Entities.ArchECS` / `HereticalSolutions.Entities.Events`; no new
version elected).

## Design notes

- **Thin glue over the manager registration.** The provider resolves a canonical reference to its
  native `Entity` through `IEntityManager` (live, generation-current, world-qualified) and reads
  the component through the Arch world; a reference that does not resolve in the manager carries
  no transform.
- **Enumeration follows registrations.** `GetTransformEntities` walks the manager's registrations
  and keeps the references whose native entity currently carries the component; entities despawned
  through the manager or destroyed natively drop out once the manager reconciles them.
- **The world must be the manager's world.** The provider reads components from the
  `Arch.Core.World` the entity manager spawns into; pairing it with a different world yields no
  transforms.

## Example

```csharp
using Arch.Core;

using HereticalSolutions.Entities.ArchECS;
using HereticalSolutions.Entities.Hierarchy;
using HereticalSolutions.Entities.Transform;
using HereticalSolutions.Entities.Transform.ArchECS;

var world = World.Create();
var manager = new ArchECSEntityManager(world);

var root = manager.Spawn(new SpawnRequest());
var child = manager.Spawn(new SpawnRequest());

// ... add LocalTransformComponent to the native entities, and link
// root/child through an EcsHierarchy ...

var provider = new ArchLocalTransformProvider(world, manager);
var resolver = new WorldTransformResolver(new EcsHierarchy(), provider);
resolver.ResolveAll();
```

Tests cover resolution through the real `ArchECSEntityManager` registration, enumeration skipping
entities without the component, despawned- and natively-destroyed-entity drop-out, and
unregistered-reference rejection.