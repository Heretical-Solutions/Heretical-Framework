# HereticalSolutions.Entities.ArchECS

Arch ECS entity backend for the Heretical Framework entity runtime: one Arch
world per entity manager, backend-truth liveness, and component access through
Arch's typed and non-generic object-based APIs — no reflection anywhere. The
package lands the `ArchECSEntityManager`/`ArchECSEntityDescriptor` pair over the
already-landed `HereticalSolutions.Entities` core (staged spawn pipeline,
generation-counter refs, registry, teardown) and the
`HereticalSolutions.Entities.Interfaces` contracts.

## Package

- `HereticalSolutions.Entities.ArchECS`: the backend source types —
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
   `HereticalSolutions.Entities.Interfaces`,
   `HereticalSolutions.Entities.Prototypes`,
   `HereticalSolutions.Entities.Flyweight.Interfaces`,
   `HereticalSolutions.Entities.Universe.Interfaces`, and `Arch` `[2.1.0]` (exact) at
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

## Prototype default materialization

Prototype component defaults are stored once per prototype in a shared
`IReadOnlyList<object>`. The manager therefore materializes class-valued
defaults per spawn under the declared policy surface
(`HereticalSolutions.Entities.Prototypes.PrototypeDefaultPolicies`):

- **Value-type defaults** are copied into Arch storage per spawn by Arch
  itself — no policy needed.
- **Class-valued defaults** are materialized per spawn through a registered
  deep-copy policy (`IComponentCopier`), or promoted shared only when their
  type is explicitly declared deeply immutable
  (`RegisterSharedImmutable`). The copier's result must have the component's
  type and be fully independent of the source; a null or mismatched result
  fails the spawn.
- **Class-valued defaults without a policy are rejected** at spawn time
  (failed stage `PROTOTYPE_APPLICATION`) instead of being silently aliased
  across spawned entities and the shared prototype list.

Consumer-visible behavior change: spawning a prototype whose default list
contains a class-valued component now fails unless the manager is constructed
with `defaultPolicies` declaring a copier or a shared-immutable declaration
for that component type. Previously the same instance was silently shared by
every spawned entity and the prototype list.

```csharp
var policies = new PrototypeDefaultPolicies();
policies.RegisterCopier<BagComponent>(new BagCopier());

using var manager = new ArchECSEntityManager(defaultPolicies: policies);
```

The clone path (`TryApplyCloneSource`) still copies component **references**
from the source entity (shallow for reference values) — the declared copy
policy governs prototype defaults only.

## Flyweight binding and deviations

The package lands the flyweight binding and deviation surface over the
backend-neutral intrinsic registry (`HereticalSolutions.Entities.Flyweight.Interfaces`).
`FlyweightBinding` is the local Arch component that attaches one domain entity to one
exact intrinsic record in its primary owning domain: zero or one binding per logical
entity, the same binding type in every bound archetype (never a type per intrinsic
definition), pinning the record reference, a binding version for tracking and cache
invalidation, and compact suppression metadata keyed by stable registry-local component
ordinals — an inline mask for ordinals 0 through 63 plus a spill array that stays null
while no spilled suppression exists, so an entity with no suppressions never allocates.
The binding never caches effective component values.

`FlyweightEntityAccess` resolves effective component state (local deviation, then
suppression, then the shared intrinsic value — the effective-presence truth table),
performs the write-operation matrix (`SetEffective`, `GetWritable`, `RemoveEffective`,
`Revert`, `RevertAllDeviations`, `RebindAndReset`, `MaterializeAndUnbind`,
`UnbindAndDropDefaults`, `ResetToPrototype`, plus `NormalizeDeviations` and
`TryInspect`), retains bound records through registry leases (binding acquires a
retention lease; unbind, rebind, or `ReconcileBindings` releases it so a bound record is
never retired while referenced), and reports logical effective changes to the change
tracker through `EntityChangeTracker.RecordEffectiveComponentChange` — a first override
of an inherited value is reported as a component change, never as a component add.

Binding creation, removal, rebinding, suppression changes, and the deviation write
operations are structural-boundary operations, not mid-enumeration. An unresolved or
stale record reference is an invalid/pending binding reported through the read surface,
never silently treated as absence. Deviations reuse Arch storage — the local component
is the deviation, and the first write materializes an isolated copy, so sibling entities
never alias a shared inherited value. Reference-type intrinsic payloads are frozen
shared instances the surface reports rather than isolates. The flyweight core and
contracts stay backend-neutral; the binding component, deviation accessors, and
effective resolution live in this adapter.

Snapshot participation: the binding surface implements the flyweight binding
snapshot contract. `CaptureBindings` declares the surface's resolvable bindings —
the exact record reference, binding version, and suppression state of each valid
binding — sorted by entity reference, so a universe snapshot names which registry
records it retains and validates; a binding whose record does not resolve is
entity-local state and is not declared. `RebuildBindingLeases` runs after a
registry snapshot restore (which invalidated the surface's leases): it drops the
stale leases and re-acquires one registry retention lease per resolvable live
binding, so bound records are retained again across the restore. The binding
component itself travels with the domain's world snapshot, and the persistence
format reconstructs it (and the record reference it pins) through a
readonly-field struct converter.

## Flyweight system templates

The package lands the intrinsic-aware system-template surface over the binding
surface and the existing typed-stream path. A template's filters name their
component source explicitly — `EFlyweightFilterSource.Local` (the entity's
actual local component, including deviations and local extras outside the
intrinsic schema), `EFlyweightFilterSource.Intrinsic` (the bound shared record's
component, ignoring local override and suppression), or
`EFlyweightFilterSource.Effective` (the resolved effective value: local
deviation, then suppression, then intrinsic fallback) — and their cardinality:
All, Any (an empty type set imposes no type restriction), None, or the
separately named OptionalOutput, which never filters and declares a
value/source/absence output for the execution phase. Typed value predicates run
over the selected source and never match an absent component.

Four execution modes compose the existing seams rather than a parallel system
framework:

- **Local entity templates** (`FlyweightLocalEntityTemplate`) compose the
  existing typed-stream path (`ArchEntityStream<T>`): no intrinsic-registry
  lookup, no flyweight semantics — local-component queries behave identically
  whether or not entities carry bindings.
- **Intrinsic-record templates** (`FlyweightIntrinsicRecordTemplateBuilder` /
  `FlyweightIntrinsicRecordTemplate<T>`) compute a pure shared result once per
  record actually used by matching entities — not once per registry entry — in
  first-use order, entirely before any combine call; the shared phase depends
  only on the intrinsic record and explicitly versioned tick-global inputs and
  never sees per-entity state. The combine phase preserves ordinary entity
  iteration order and owns entity events and effects.
- **Effective-entity templates** (`FlyweightSystemTemplateBuilder` /
  `FlyweightEffectiveEntityTemplate`) run once for every qualifying entity,
  including entities whose intrinsics qualify with no local components: an
  entity with no local component qualifies through its record, a local
  deviation qualifies through that deviation, and a suppressed component does
  not qualify through the effective source. Candidate discovery is the
  correctness-first cold path — an ordinary bound-only backend query, bindings
  whose pinned records do not resolve excluded, effective presence and values
  resolved through `FlyweightEntityAccess` and the registry's resolution-support
  queries. The binding requirement is Required in this initial surface:
  `RequireBinding` must be declared before `Build`, and bound/unbound union
  queries are a later explicit design. An optional deterministic ordering sorts
  candidates by entity-reference identity.
- **Grouped intrinsic-entity templates** (`FlyweightIntrinsicGroupTemplateBuilder` /
  `FlyweightIntrinsicGroupTemplate<TSharedResult>`) are the grouped, cached
  execution path over the same candidate discovery, filters, and controlled
  reads as the effective-entity template: bound entities are grouped by the
  intrinsic record they carry, the pure shared result is computed once per
  distinct record group actually used by a matching entity (entirely before any
  combine call — the shared phase structurally cannot observe per-entity state),
  and the combine phase applies the per-entity result to every qualifying
  entity of each group, preserving the ordinary per-entity read semantics
  through the same `FlyweightTemplateContext`. Grouping changes iteration
  order, so the stable re-grouped order must be declared explicitly
  (`StableGroupOrder`): groups ordered by intrinsic definition identity and
  revision, entities within a group by ascending entity-reference identity —
  never by backend chunk layout or dictionary enumeration. Order-sensitive
  shared computation must keep the per-entity path.

  The grouped path maintains two derived, non-owning caches over the binding
  surface's monotonic structural epoch: a group index (record reference to
  bound candidate entities) and a match cache (per-group candidates with their
  build-time filter qualification and local presence facts). Both hold
  generation-safe references and entity handles — never leases, record content,
  or effective values — so they never extend a record's lifetime, and a cached
  record retires when no lease or binding holds it. The surface advances its
  epoch on every tracked mutation and at the snapshot restore's
  lease-rebuild point, and the epoch never decreases: a stale cache can never
  resolve after a structural change, a record retirement, or a restore, even
  when the restore brings a record's slot and generation back to values a
  stale entry referenced. Idempotent no-op calls do not advance the epoch, so
  caches stay useful across repeated no-op boundary operations. Within a fresh
  cache, enumeration still revalidates the cheap untracked facts — entity
  liveness, per-group record resolution, and local component presence — so the
  grouped path stays equivalent to the per-entity path across entity death and
  ordinary local component PRESENCE changes; a local-source value predicate's
  qualification is sampled at cache build and is not re-evaluated until the
  structural epoch advances (a value-only local write does not advance it), so
  value-predicate results converge on the next surface mutation rather than
  instantly. Raw writes that bypass the flyweight surface are outside the
  supported mutation contract. The template exposes its cache statistics
  (`GroupIndexRebuildCount`, `MatchCacheHitCount`, `MatchCacheMissCount`) for
  measurement; the caches are single-consumer derived state (one template
  instance executes on one thread, statistics are not synchronized).

Reads return values and read-only effective views (`FlyweightTemplateContext`:
`TryGetLocal`, `TryGetIntrinsic`, `TryResolveEffective`,
`ReadEffectiveReadonly`) — there is no transparent effective reference or span
over mixed shared and local storage, and no writable reference into an
intrinsic table entry; writes go through the binding surface's controlled
accessors. Every template builds its universe scheduling declaration through
`BuildAccessDeclaration`: the declared domain reads the binding component and
every component type its filters name (intrinsic-only readers are declared
conservatively as readers of the named types), writes nothing, and claims no
structural state — so a template conflicts with any operation writing the same
type in the same domain (including a deviation writer of a type it reads
effectively) and composes the universe's declared-access scheduled tick
operations instead of introducing a second scheduler. Template execution is a
structural-stable operation: run it while the world's storage is stable.

```csharp
var template = new FlyweightSystemTemplateBuilder(manager, access, registry)
    .RequireBinding()
    .EffectiveAll(typeof(MovementConfig))
    .Where(EFlyweightFilterSource.Effective,
        (MovementConfig movement) => movement.Speed >= 5f)
    .Build();

template.Run((entity, context) =>
{
    var effective = context.ReadEffectiveReadonly<MovementConfig>(entity);
    // ... per-entity work; writes go through the access surface.
});

universe.ScheduleTickOperation(1, template.BuildAccessDeclaration(domainId), body);
```

The grouped mode declares the binding requirement and the stable re-grouped
order, then the shared phase:

```csharp
var grouped = new FlyweightIntrinsicGroupTemplateBuilder(manager, access, registry)
    .RequireBinding()
    .StableGroupOrder()
    .EffectiveAll(typeof(MovementConfig))
    .Shared(record => DeriveLoad(record));   // once per used record group

grouped.Run((entity, sharedLoad, context) =>
{
    // Per-entity work; the shared load was computed once for the entity's
    // record group, before any combine call. Writes go through the access
    // surface. The caches invalidate on structural change, record
    // retirement, and snapshot restore.
});
```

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