# HereticalSolutions.Entities.ArchECS

Arch ECS entity backend for the Heretical Framework entity runtime: one Arch
world per entity manager, backend-truth liveness, and component access through
Arch's typed and non-generic object-based APIs — no reflection anywhere. The
package lands the `ArchECSEntityManager`/`ArchECSEntityDescriptor` pair over the
already-landed `HereticalSolutions.Entities` core (staged spawn pipeline,
generation-counter refs, registry, teardown) and the
`HereticalSolutions.Entities.Interfaces` contracts.

## Package

- `HereticalSolutions.Entities.ArchECS`: four source types —
  `ArchECSEntityManager` (owns or wraps an Arch `World`; implements only the
  core manager's native-entity hooks: native entity creation/destruction,
  backend-truth liveness, descriptor creation, prototype application from
  `IReadOnlyList<object>` component defaults, clone application by copying the
  source entity's components, and world teardown on disposal) and
  `ArchECSEntityDescriptor` (liveness queries the world, never a cached flag;
  typed and `Type`-based Has/Get/Add/Remove/Replace component paths; prototype
  and clone support; debug component enumeration through the debuggable
  interface only), plus the typed-stream access layer (`ArchEntityStream<T>` and
  `ArchEntityStream<T0, T1>` — chunk-at-a-time typed streams over one world's
  storage with `ArchEntityChunkView<T>`/`ArchEntityChunkView<T0, T1>` read-only
  views exposing entity identities, `ref` component access, and live-row
  spans; batch copy via `TryCopyTo`; structural mutation during enumeration is
  a documented caller-contract violation, not a guarded operation). It depends
  on `HereticalSolutions.Entities`,
  `HereticalSolutions.Entities.Interfaces`, and `Arch` `[2.1.0]` (exact) at
  `0.1.0-alpha.1`.

The package targets `net10.0`; tests target `net10.0`. Source namespace
`HereticalSolutions.Entities.V2.ArchECS` becomes `HereticalSolutions.Entities.ArchECS`
(D-015). `Arch` is the maintained upstream Arch ECS library
(<https://github.com/genaray/Arch>, Apache-2.0); the exact pin and its
transitive closure (`Arch.LowLevel`, `Collections.Pooled`,
`CommunityToolkit.HighPerformance`, `Microsoft.Extensions.ObjectPool`,
`ZeroAllocJobScheduler`) are recorded in the third-party notices and the
module dossier. The landed files carry no Unity references; the source's
Unity-editor maintenance note about parameterless `Create` is retained as an
inline comment only.

## Native escape hatch and liveness reconciliation

The `World` property is a documented native escape hatch. Destroying an entity
directly through `World` (bypassing the manager) leaves the manager's
registration record in place until it is reconciled, under this contract:

- `HasEntity`/`TryGetEntity` report a natively destroyed entity as **not live**
  (backend-truth liveness through the descriptor), while
  `IsRegistered` keeps the registration detectable;
- manager despawn (`TryDespawn`/`TryDespawnToStasis`) reconciles the dead
  registration: best-effort native destruction (already-dead natives are not
  an error), registration removal, and slot recycle with a generation bump;
- a pre-allocated spawn claim takes over a natively destroyed registration
  ("already in use" applies only to live registrations).

Logical slot ids and Arch native entity ids are independent identity spaces:
the generation (ABA) guarantee lives in the logical space, native liveness is
`World` truth, and no invariant equates the two.

## Example

```csharp
using HereticalSolutions.Entities;
using HereticalSolutions.Entities.ArchECS;

using var manager = new ArchECSEntityManager();

// Prototypes are component default lists in the manager's repository.
manager.Prototypes.TryAddPrototype(
    new PrototypeRef("Enemy"),
    (object)new List<object> { new TestPosition() });

var entityRef = manager.Spawn(new SpawnRequest().WithPrototype("Enemy"));

if (manager.TryGetEntity(entityRef, out var descriptor)
    && descriptor is ArchECSEntityDescriptor archDescriptor)
{
    // Type-based component paths resolve through Arch's component-type cache.
    archDescriptor.TryAddComponent(typeof(TestHealth), new TestHealth());
}
```