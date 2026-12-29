# HereticalSolutions.Entities.Interfaces

Engine-independent entity contracts for Heretical Framework.

## Package

- Package ID: `HereticalSolutions.Entities.Interfaces`
- Package version: `0.1.0-alpha.1` (initial pre-release; unpublished)
- Target frameworks: `net10.0`
- Runtime dependencies: `HereticalSolutions.Handles.Interfaces` (the `IHandle`
  contract `EntityRef` implements — interface-only, no implementation
  dependency)
- License: MIT

Contains the entity contract surface: the canonical identity contracts (`EntityRef`,
`PrototypeRef`, `StableStringHash`, `EEntityOwnership`, `EEntityScope`), the entity descriptor
contracts (`IEntityDescriptor`, `IEntityDescriptor<T>`, `IReadOnlyEntityWithComponents`,
`IEntityWithComponents`, `IDebuggableEntityDescriptor`, `IEntityWithOwnership`,
`IEntityWithPrototype`, `IReusableEntity` and their read-only counterparts), the entity manager
contracts (`IReadOnlyEntityManager`, `IEntityManager`, `IEntityManagerWithPrototypes`), the
prototype repository contracts (`IPrototypeRepository`, `IPrototypeRepository<T>`), and the staged
spawn-pipeline request model (`SpawnRequest`, `ComponentOverride`, `SpawnError`, `ESpawnStage`,
`TransformSeed`, `ViewBindingRequest`). It does not contain the ECS core implementation
(ArchECS backend, systems, snapshots, events, prototypes, multiworld, view binding,
MonoBehaviour integration), its tests, the superseded predecessor persistence DTO, `.meta` files,
asmdefs, or the discarded `Core` assembly.

## Identity and liveness queries

The manager contracts define registration and liveness as separate concepts:

- **World qualification.** A reference resolves in a manager only when its
  `EntityRef.WorldId` names that manager's world or the world-agnostic `-1`
  sentinel (no world constraint — resolution is purely local). Any other world
  id is foreign and never resolves, even when its slot id and generation
  collide with a local entity.
- **Live entity.** `HasEntity`/`TryGetEntity` mean the reference is valid,
  world-qualified, generation-current, registered, and the backend reports the
  native entity alive. An entity whose native entity was destroyed directly
  through the backend is not live: these queries return false while its
  registration record survives.
- **Registration.** `IsRegistered` (added to `IReadOnlyEntityManager` —
  consumer-visible contract addition) reports whether the manager holds a
  registration record for the exact reference, regardless of native liveness.
- `AllRefs`/`AllEntities` enumerate registrations, not liveness; filter with
  `HasEntity` or `IEntityDescriptor.IsAlive` (backend truth) for liveness.
- `TryDespawn` reconciles a registration whose native entity was destroyed
  directly through the backend (best-effort native destruction, registration
  removal, slot recycle).

## Example

```csharp
using HereticalSolutions.Entities;

// `manager` comes from the entities core implementation package.
SpawnRequest request = new SpawnRequest()
    .WithPrototype("hero")
    .WithOwnership(EEntityOwnership.LOCAL)
    .WithScope(EEntityScope.LOCAL_SIM)
    .WithOverride(ComponentOverride.Create<HealthComponent>(100));

if (manager.TrySpawn(request, out IEntityDescriptor descriptor, out SpawnError error))
{
    EntityRef reference = descriptor.Ref;
    manager.TryDespawn(reference);
}
```

## Scope

This package is the contracts boundary of the Entities family (D-026/D-027): the source
contracts folder is imported as its own module. The target namespace and package identifiers
drop the source generation suffix per the product generation-suffix policy; original identifiers
remain only in `sourcePath`/provenance (see the dossier). The Entities core ECS family, its
tests, and the superseded predecessor persistence DTO are separate migration candidates. There is
no DI package in the source contracts.

## Verification

Run from the product repository root:

```sh
python3 eng/verify-module.py modules/Entities.Interfaces
```

Builds the package on `net10.0`, runs the authored contract tests, inspects package/provenance, and
compiles an interface-only consumer with the exact declared closure (the package plus
`HereticalSolutions.Handles.Interfaces`).

See the [module dossier](../../docs/migration/modules/entities-interfaces.md).