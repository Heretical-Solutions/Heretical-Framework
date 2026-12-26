# HereticalSolutions.Entities

Engine-independent entity runtime packages for the Heretical Framework. The
contracts — entity and prototype identity, entity descriptors, entity
managers, prototype repositories, and the staged spawn-pipeline request model —
live in the separate module
[`modules/Entities.Interfaces`](../Entities.Interfaces/README.md); this module
folder collects the implementation packages.

| Package | Contents |
|---|---|
| `HereticalSolutions.Entities.Snapshots` | Snapshot/resimulation/determinism-audit layer: per-tick world snapshot capture (boxed component copies under a declared copy policy, ownership, and declared capture exclusions), snapshot ring buffer with ref-id-ordered capture and full-reconcile restore that reports failure honestly, an external-snapshot store seam (`TryStore`) retaining externally captured snapshots under the same retention, eviction, and capacity rules and restoring them through the same reconcile path and copy policy, tick-history ring with late-record rejection, resimulation driver with a defined end-of-tick snapshot and half-open replay contract, and a BCL-only IL-scanning determinism auditor that flags non-deterministic APIs (UnityEngine.Random, Time.deltaTime, unseeded System.Random, Guid.NewGuid, wall-clock) and iteration-order-sensitive collection enumeration. Depends on `HereticalSolutions.Entities.Interfaces`. |
| `HereticalSolutions.Entities` | Core entity implementation: the abstract entity descriptor (`AEntityDescriptor` — identity, prototype link with applied-override deviation set, ownership, stasis, pooling via `Initialize`/`Reset`), the core entity manager (`AEntityManager` — generation-counter ref allocation with ABA safety, descriptor registry, staged spawn pipeline with transactional rollback, teardown protocol, disposal), the prototype repository (`PrototypeRepository`, `PrototypeRepository<T>`), the spawn-pipeline hooks (`ISpawnStage`, `IPostSpawnHandler`, `IViewBinder`, `SpawnContext`), and the pooled spawn-request runtime (`SpawnRequestPool`). Depends on `HereticalSolutions.Entities.Interfaces`, `HereticalSolutions.ObjectPools.Interfaces`, `HereticalSolutions.ObjectPools`, `HereticalSolutions.Allocations`. |
| `HereticalSolutions.Entities.Prototypes` | JSON-driven prototype compilation: raw prototype definitions, multi-level inheritance resolution with cycle detection and factory-registry validation, the string-keyed component factory registry, reflection-based component construction, per-component-type prototype default policies (`PrototypeDefaultPolicies`, `IComponentCopier` — deep-copy materialization or explicit shared-immutable declaration for class-valued defaults), and registration of compiled prototypes into an `IPrototypeRepository`. Depends on `HereticalSolutions.Entities.Interfaces` and Newtonsoft.Json 13.0.3 (exact). |
| `HereticalSolutions.Entities.Flyweight.Interfaces` | Engine-independent contracts for shared intrinsic content: the stable intrinsic definition identity (`IntrinsicDefinitionId`), the generation-safe intrinsic record reference (`IntrinsicRef` — issuing-registry epoch, record slot, slot generation, exact revision), resolved record metadata (`IntrinsicRecordInfo` — definition, revision, SHA-256 content hash, owning domain), the publication component entry (`IntrinsicComponentEntry`), the domain-scoped typed registry contract (`IIntrinsicRegistry` — component registration, immutable record publication, retained revisions, unboxed typed reads, definition/revision resolution, lifetime leases, generation-bumping retirement), the lifetime lease handle (`IntrinsicLease`), and the reference-payload deep-freeze/canonicalization policy (`IFlyweightPayloadPolicy`), and the flyweight snapshot contracts — the captured registry state (`IntrinsicRegistrySnapshot` with its `IntrinsicComponentRegistrationSnapshot` / `IntrinsicRecordSnapshot` capture types and the versioned component-value encode/decode), the binding declarations (`IntrinsicBindingSnapshot` / `IntrinsicDomainBindingSnapshot`), and the snapshot participation contracts (`IFlyweightRegistrySnapshotSource` capture/validate/restore/retention-lease/decode and `IFlyweightBindingSnapshotSource` binding capture/lease-rebuild). BCL-only; no framework or backend dependencies. |
| `HereticalSolutions.Entities.Flyweight` | Domain-scoped typed registry of immutable intrinsic records (`IntrinsicRegistry`): generation-safe references with registry epochs and slot generations, stable definition identities with retained immutable revisions, SHA-256 content hashes over canonical component encoding (schema version, definition identity, revision, and field-wise canonical value bytes — no padding, no uninitialized memory), typed per-component row tables with unboxed `ref readonly` reads, component registration enforcing one schema id per component type and one owning domain per record, deep-freeze/canonicalization policies for reference payloads, rejection of live entity references anywhere in a component's value graph (including array element types and generic collection arguments) and of pointer-typed or `IntPtr`/`UIntPtr` payloads as built-in, lifetime leases with underflow/overflow/duplicate/stale-release contract failures, and explicit retirement that bumps the slot generation so stale references stay invalid. The registry also participates in universe snapshots (the snapshot partial): it captures its complete semantic state (component catalog, every published record with its pinned content hash, and the allocator state), validates a candidate restore before any write (schema version, registry epoch, catalog compatibility, pinned content hashes recomputed from the captured values, and allocator sanity), restores exactly into the same registry, holds all-or-nothing snapshot retention leases on the captured records, and decodes policy payloads through its own component registrations. Engine-independent: no ECS backend, no networking, no Unity dependencies. Depends on `HereticalSolutions.Entities.Flyweight.Interfaces`, `HereticalSolutions.Entities.Interfaces`, and `HereticalSolutions.Entities.Universe.Interfaces` (live-entity-reference rejection). |
| `HereticalSolutions.Entities.Multiworld` | Multi-world bridge/registry layer: world registry (optional string-name lookup, int world ids), a one-way world bridge that mirrors entities across worlds (spawn-on-new-authority, full-generation-safe authority→projection mappings, component add/replace/remove mirroring per pass, despawn-on-authority-death or required-marker-loss, re-projection when a mapped target is lost, registered copy policies for reference-type and entity-reference-carrying components, once-per-frame sync-stage drive, full-copy/no-dirty-tracking, bounded-duplication/not-shared-state, single-threaded non-reentrant contract, idempotent per-authority projection removal as the lifecycle cleanup seam), and an entity universe coordinator (`EntityUniverse` — canonical generation-safe references, eager primary domain memberships, explicit secondary attachments with deferred attach/detach protocols whose delayed completions are rejected by operation token, one-owning-domain component registration, scope/world-routing policies, tombstone-then-destroy despawn with registered-projection cleanup, a tick-aligned structural command queue with a fixed catch-up budget and deferral overflow, attach idempotency for the same operation id, universe-managed bridge-projection and projected-component registration with a one-way ownership policy, canonical cross-domain projection resolution, and a declared change-tracking layer (`EntityChangeTracker` — explicit-recording, system-declared-write, and snapshot-comparison policies selected at construction, structural versions kept separate from value changes, pending records drained in sequence order; `TrackedEntityDescriptor` recording wrapper; change-driven `WorldBridge.SyncChanges` as an additive seam over the full-copy path). Versioned universe-snapshot persistence (`UniverseSnapshotPersistence`) saves a captured complete declared universe state into a self-contained versioned payload behind the capture barrier — a versioned DTO envelope with an explicit schema version, component types carried as consumer-resolved names, and component values serialized as captured under the declared copy policies — and loads it back through the settled restore transaction, rejecting unsupported schema versions, foreign universes, and corrupt or truncated payloads honestly before any state is written. Universe relations compose the engine-agnostic relation-graph node contracts into first-class universe state on the coordinator — canonical generation-safe relation endpoints with liveness-validated adds, per-domain resolver-mediated endpoint resolution, wildcard relation enumeration in both directions, explicit bidirectional cleanup cascades, keep-stale-and-reject composition with universe despawn, and relation-edge capture in universe snapshots, and flyweight snapshot participation — the universe snapshot carries the participating intrinsic registries' semantic state and every resolvable binding declaration, semantic structural equality compares them by stable content identity rather than operational bookkeeping, the snapshot store attaches registries and binding surfaces with capture retention leases, pre-write validation, exact registry restore, and lease reconstruction, and the versioned persistence format carries the flyweight sections through a readonly-field struct converter so binding components and their record references restore exactly. Depends on `HereticalSolutions.Entities.Interfaces`, `HereticalSolutions.Entities.Universe.Interfaces`, `HereticalSolutions.Entities.Snapshots`, `HereticalSolutions.Entities.Flyweight.Interfaces`, `HereticalSolutions.Relations.Interfaces`, `HereticalSolutions.Relations`, and `HereticalSolutions.Repositories`. |
| `HereticalSolutions.Entities.Universe.Interfaces` | Entity universe contracts: the canonical universe entity reference (`UniverseEntityRef` — a generation-safe logical identity separate from backend-native, domain-entity, and network identities), the domain membership record (`DomainMembership` — canonical reference, domain id, full domain entity reference, lifecycle state, operation token), and the domain membership state vocabulary (`EDomainMembershipState`). Also carries the change-record contract (`EntityChangeRecord` — domain entity reference, component type, change kind, monotonic sequence; `EEntityChangeKind` — entity spawned/despawned and component added/removed/changed, structural vs value distinction). BCL-only over `HereticalSolutions.Entities.Interfaces`. |

## Entity identity and liveness

Reference-based manager queries are **world-qualified** and **truthful about
liveness**:

- A reference resolves in a manager only when it names that manager's world or
  the world-agnostic `-1` sentinel (no world constraint — resolution is purely
  local). Any other world id — including other negative values — is foreign
  and never resolves, even when its slot id and generation collide with a
  local entity. This applies to `HasEntity`, `TryGetEntity`, `IsRegistered`,
  `TryDespawn`, `TryDespawnToStasis`, `TryRespawn`, clone-source validation,
  and pre-allocated spawn claims.
- `HasEntity`/`TryGetEntity` mean a **live entity**: the reference is
  valid, world-qualified, generation-current, registered, and the backend
  reports the native entity alive. An entity whose native entity was destroyed
  directly through the backend (for example `ArchECSEntityManager.World`) is
  **not live**: these queries return false while its registration record
  survives.
- `IsRegistered` is the registration-only query: the manager holds a
  registration record for the exact reference (id + generation + world),
  regardless of native liveness. It keeps a natively destroyed registration
  detectable until it is reconciled.
- **Reconciliation:** `TryDespawn`/`TryDespawnToStasis` operate on the
  registration, not on liveness — they reconcile a natively destroyed
  registration (best-effort native destruction, registration removal, slot
  recycle with a generation bump). A pre-allocated spawn claim takes over a
  natively destroyed registration ("already in use" applies only to live
  registrations); this is what lets snapshot restore respawn an entity under
  its original reference after native destruction.
- `AllRefs`/`AllEntities` enumerate **registrations**, not liveness: a
  natively destroyed registration is still enumerated until reconciled. Filter
  with `HasEntity` or `descriptor.IsAlive` for liveness.
- **Stasis** leaves the registration surface: a stasis entity is neither
  registered nor live. `TryRespawn` validates the reference (valid,
  world-qualified, generation-current) before re-running the retained spawn
  request; a stale, foreign, or non-stasis reference fails.
- **Preallocation guarantees:** a pre-allocated id + generation is honored;
  the manager stamps its own world id onto the allocated reference (a
  world-agnostic pre-allocation does not override the manager's world); the
  fresh-allocation counter advances past pre-allocated ids so fresh spawns
  never hand out a registered pre-allocated id; freed slots recycle with a
  generation bump. Logical slot ids and backend native entity ids are
  **independent identity spaces** — no invariant equates them, and native
  liveness is backend truth.

Consumer-visible corrections over the previous behavior: `HasEntity`/
`TryGetEntity` no longer resolve a registered-but-natively-destroyed entity as
live, and no longer resolve foreign-world references; `IsRegistered` was added
to the read-only manager contract; despawn-after-native-destruction and
pre-allocation-takeover reconciliation are now defined behavior.

## Snapshot and resimulation contract

The snapshot/resimulation layer (`HereticalSolutions.Entities.Snapshots`)
captures and restores one entity manager's state with a declared contract:

- **Capture coverage.** A capture covers every live entity whose descriptor
  exposes `IDebuggableEntityDescriptor`, with its component values under the
  store's copy policy and its ownership. Registered entities without that
  facet cannot be enumerated: they are recorded as declared exclusions
  (`WorldSnapshot.ExcludedEntityRefs`) and are preserved untouched by restore
  rather than destroyed — the snapshot never observed them, so it never
  discards them. Natively dead registrations are skipped; restore reconciles
  and respawns them under their original refs. The prototype link,
  replication scope, stasis membership, view bindings, event queues, RNG
  state, and system-internal state are outside the snapshot contract.
- **Replay contract.** A snapshot at tick S represents the state at the end of
  tick S: apply the tick's inputs, step the fixed graph, then call
  `RecordTick(S, inputs)`, which records the inputs and captures the
  end-of-tick snapshot. `Resimulate(S, N)` restores snapshot S and replays the
  half-open input interval (S, N] — ticks S+1..N, one fixed-graph step per
  tick — so the result is exactly the end-of-tick-N state. An empty interval
  (S == N) is a restore only. Replay fails honestly (returns false) when the
  snapshot or a required input-history tick was evicted; a target tick below
  the snapshot tick throws. Input recording is non-decreasing by tick: a
  record older than the oldest retained input tick is rejected as late, so
  late commands cannot corrupt a replay window.
- **Restore semantics.** Restore is a full reconcile, not an incremental
  no-op: live entities the snapshot neither captured nor excluded are
  despawned; captured entities that are missing or natively dead are respawned
  under their original pre-allocated refs; component state and ownership are
  overwritten to match exactly. Restoring the tick that is already active is
  therefore a documented rebuild and is idempotent. Restore reports failure
  honestly — false when any component write or despawn fails (the world may be
  partially reconciled and must not be trusted until a later restore or re-sync
  succeeds), and it throws when a required respawn fails.
- **Component copy policy.** Value types and strings copy directly (a boxed
  struct is an independent copy). Other reference types require a registered
  copy translator (`RegisterCopyTranslator`, applied at capture and again at
  restore so snapshot and live state never alias) or an explicit
  immutable/shareable declaration (`AllowSharedComponent`, which shares the
  reference by design); an unregistered reference type throws from capture
  before the snapshot is stored, so a rejected capture never lands in the ring.
  Deep-copy granularity is the component value: a struct component whose
  fields are reference types shares those fields unless a translator isolates
  them. Embedded entity references stay valid across restore because restore
  preserves logical refs.
- **Determinism boundary.** The layer captures and replays entity component
  state and input payloads only. Deterministic replay additionally requires
  the game-code contract: fixed timestep, deterministic math and physics,
  stable entity/iteration ordering, and seeded RNG only.

Consumer-visible corrections over the previous behavior: `RecordTick` now
actually records its inputs (it previously captured only); restore no longer
reports success after a partial component-write failure; non-debuggable
entities are no longer silently skipped but recorded as declared exclusions;
reference-type components are no longer silently shared with live state;
restoring the active tick is a defined idempotent rebuild; and evicted
snapshot or input history fails replay honestly instead of silently replaying
a shortened input stream.

## Entity universe

`EntityUniverse` (in `HereticalSolutions.Entities.Multiworld`) coordinates one
universe of canonical entities over registered domains (each domain is one
entity manager). The contracts — `UniverseEntityRef`, `DomainMembership`,
`EDomainMembershipState`, `CanonicalEntitySnapshot` — live in
`HereticalSolutions.Entities.Universe.Interfaces`.

- **Canonical identity:** a canonical entity is identified by the full triple
  `(UniverseId, Id, Generation)`. Canonical slots recycle with a generation
  bump, so stale references never resolve; references from another universe
  never resolve here; canonical identity is separate from domain-entity
  references (each membership records the domain's full `EntityRef`) and from
  backend-native ids.
- **Membership:** a canonical spawn creates an eager primary membership in the
  declared domain; additional domains are attached explicitly
  (`TryAttachDomain`) or through the deferred protocols
  (`TryBeginDeferredAttach`/`TryCompleteDeferredAttach`,
  `TryBeginDeferredDetach`/`TryCompleteDeferredDetach`). One owning domain may
  be registered per mutable component type
  (`TryRegisterComponentOwnership`); spawn overrides must carry types owned by
  the primary domain. A primary membership is never detached in isolation —
  primary removal is a canonical despawn — so no operation can silently
  produce an authority-less entity. A deferred completion
  carries the membership operation token: a completion whose token no longer
  matches the current membership (retired, replaced, or a recycled canonical
  slot) is rejected and can never touch a newer membership. A duplicate
  completion carrying the current token is an idempotent success and never
  creates a second domain entity; a failed deferred attach leaves no partial
  membership, and a failed deferred detach leaves the membership Detaching —
  a defined state in which it no longer resolves and the completion is
  retryable. The synchronous protocols commit atomically, so the Creating and
  Detaching states are only observable through the deferred protocols.
- **Attach idempotency:** queued attaches carry an operation id
  (`QueueAttachDomain`); redelivery of the same operation id while its
  membership is live (Active) is a successful no-op that never creates a
  second domain entity, while a different operation id — or a redelivery
  during a deferred detach — against an existing membership is a rejected
  duplicate. The idempotency window is the membership's lifetime — after
  retirement (detach or despawn) a replayed operation id is an ordinary fresh
  attach.
- **Structural command queue:** structural operations are queued during
  iteration (`QueueSpawn`, `QueueDespawn`, `QueueAttachDomain`,
  `QueueDetachDomain`, `QueueAddComponent`, `QueueRemoveComponent`) and applied
  at the declared boundary (`DrainStructuralCommands`) in FIFO order. Playback
  validates the full canonical reference, membership state, and domain
  ownership: a command referencing a stale or recycled reference, an
  unowned component type, or a non-owning domain is rejected honestly and
  discarded — never retried and never applied through a stale reference. Each
  drain processes at most the universe's catch-up budget (constructor
  parameter, default 64); commands beyond the budget stay queued for the next
  drain — overflow defers, never drops. Commands queued during playback apply
  at the next drain. Component commands mutate authoritatively only in the
  owning domain, and a component added twice is a rejection, never a silent
  replacement.
- **Scope and routing policies:** the spawn scope is retained and queryable
  (`TryGetCanonicalEntityScope`); a `VisualOnly` scope is rejected at canonical
  spawn (the primary membership is an eager authority membership); a
  world-qualified `SpawnRequest.WorldId` must name the routed domain's world,
  so routing is never silently redirected.
- **Despawn:** the documented ordering validates the full reference first,
  tombstones the record, removes all memberships, despawns each domain entity
  through its domain manager with the full recorded reference, removes every
  registered bridge projection of those domain entities through the registered
  projection path, then retires the canonical slot with a generation bump. A
  repeated despawn of a retired reference is an honest false, not a second
  destruction.
- **Projections:** a `WorldBridge` can be registered as a universe-managed
  projection (`TryRegisterProjection`, whose source manager must be the
  registered domain's manager); a canonical despawn then removes the bridge's
  projections of the despawned domain entities immediately, and the next
  `Sync` pass has nothing left to clean for them. `TryResolveProjection`
  resolves a canonical entity's live projection (membership and backend-truth
  liveness validated). A component type can be registered as projected
  one-way from its owning domain into a target domain
  (`TryRegisterProjectedComponent`): the target domain can never become the
  type's owning domain, so authoritative structural commands cannot mutate a
  projection copy — only the bridge's copy engine writes it.
- **Failure honesty:** ordinary stale, foreign, or unknown references fail with
  false from every Try/Has/Is query; programmer-contract violations (null
  arguments, unknown domains, non-positive universe ids, queueing on a
  disposed universe) throw. A failed canonical spawn, deferred attach, or
  queued command leaves no partial record or membership.
- **Relations and wildcards:** relations are first-class universe state,
  composed over the engine-agnostic relation-graph node contracts
  (`HereticalSolutions.Relations`) — not component-embedded references. The
  relation surface lives on `EntityUniverse`: relation endpoints are
  canonical `UniverseEntityRef` values exclusively (the full
  generation-safe triple); relation graph nodes are keyed by the full
  triple, so a recycled slot (a new generation on the same slot id) is a
  distinct node and stale edges never alias it, and a foreign-universe
  reference never matches. Adding a relation requires both endpoints to be
  live canonical entities of this universe — foreign, invalid, retired, or
  natively destroyed endpoints are rejected honestly at add time — and a
  duplicate key never replaces the stored target. Graph queries and
  enumeration (`TryGetRelation`, `RelationsOf`, `RelationsTo`) report the
  declared graph state in both directions: the graph mirrors every edge onto
  the target's received relations. Live endpoint access is
  resolver-mediated: `TryResolveRelation` requires a live source and resolves
  the target through the settled cross-domain resolution per named domain —
  there is no fake global join, and domain-local typed streams are not joined
  with relation traversal. The target-despawn policy composes with the
  settled keep-stale-and-reject policy: universe despawn never touches the
  relation graph — edges to despawned or natively destroyed endpoints survive
  as declared graph state, queries report them, and live resolution fails
  honestly against them. Explicit cleanup (`TryCleanupRelations`) exposes the
  relation graph's cleanup cascade — removing every edge touching the entity
  in both directions and dropping its node — as the application-driven
  teardown seam; no automatic graph-wide cleanup is claimed. Relation
  mutations are synchronous: they are not structural commands, change
  records, or scheduled operations, and resolution inside a scheduled
  operation body follows that operation's declared domain-access contract.
  Relation edges are captured in universe snapshots (see below).

The universe is single-threaded like the bridge: drive structural operations
from one thread. The declared-access scheduler below is the documented
exception: it runs declared-independent operations concurrently across
domains, but the settled sequential lifecycle (spawn, despawn, attach,
detach, command drain) stays on the calling thread.

## Declared-access tick scheduling

`EntityUniverse` also exposes a declared-access tick scheduler: scheduled
operations declare the component access they perform per domain and whether
they claim structural state, and a scheduled tick runs the declared-independent
work concurrently while the settled sequential lifecycle stays on the calling
thread. The declaration contracts — `UniverseAccessDeclaration`,
`UniverseDomainAccess`, `UniverseOperationContext`, and
`UniverseTickOperationBody` — live in `HereticalSolutions.Entities.Universe.Interfaces`;
the scheduler is the `EntityUniverse.Scheduling` composition in
`HereticalSolutions.Entities.Multiworld`.

- **Declaration:** each operation declares per-domain read and write component
  types and whether it touches structural state. Two operations whose declared
  accesses are disjoint and that claim no structural state are independent and
  may run concurrently; any overlap or any structural claim serializes them.
  The declaration is the scheduler's reasoning unit.
- **Phase model:** a scheduled tick drains the structural command queue on the
  backbone, then resolves the schedule's rendezvous dependencies into
  dependency levels, runs structural-claiming operations alone on the calling
  thread, and runs declared-independent operations concurrently across
  domain-disjoint batches. Parallel work runs around the settled lifecycle at
  these phase boundaries — the sequential lifecycle itself is never
  parallelized.
- **Parallelism axis:** concurrency is across domains, never within one — a
  domain's entity manager is not thread-safe, so two operations sharing a
  domain are serialized even when their declared component sets are disjoint.
  Each operation's context hands it only the managers for its declared
  domains; an undeclared domain resolves to an honest false.
- **Rendezvous:** an operation declares the ids of prior operations in the same
  tick it waits for. The scheduler resolves those dependencies per tick; a
  circular dependency, a self-rendezvous, or an id that names no scheduled
  operation is a reported programmer error, never a deadlock. An operation
  whose dependency failed is skipped, so a failure propagates honestly.
- **Failure isolation:** an operation body that throws is isolated — the tick
  reports failure, the failed operation's dependents are skipped, and the
  remaining independent work completes. A disposed universe returns false from
  a scheduled tick and throws from scheduling.
- **Determinism:** independent operations access disjoint state, so the
  declared end state of a tick does not depend on the order independent
  operations complete in.
- **Capture barrier:** the universe snapshot capture is refused while scheduled
  work is in flight (the documented quiescence policy), and a completed tick
  leaves the universe quiescent for capture.
- **Enforcement boundary:** the scheduler validates declarations against each
  other and against component ownership (a write must name a type the declared
  domain owns), and it rejects capture mid-flight — but it cannot verify that
  an operation body actually restricted its access to the declared types, so
  access enforcement beyond validation is contract-only. A body that mutates
  declared-read-only state is a declaration violation the framework does not
  detect.

## Universe snapshots and replay

`UniverseSnapshotStore` (in `HereticalSolutions.Entities.Multiworld`) captures
and restores the complete declared universe state at a tick, composing each
domain's `SnapshotRingBuffer` from `HereticalSolutions.Entities.Snapshots`
unchanged. `UniverseResimulationDriver<TInput>` rolls the universe back to a
snapshot and replays the recorded input stream across all domains.

- **Capture barrier:** a capture proceeds only when the universe is quiescent
  — the structural command queue is drained and no in-flight operation exists
  (no despawn in progress, no `Creating` or `Detaching` membership). A
  non-quiescent capture throws before any state is written.
- **Captured state:** the canonical allocator state (next canonical id, every
  slot generation, the free-slot stack), the canonical registry and membership
  mappings (reference, retained scope, primary domain, and every membership
  with its full domain reference, state, and operation token), the membership
  token counter, the queued-attach ledger, the relation edges (every directed
  edge — source canonical reference, key, and target canonical reference —
  sorted by source and key; a keep-stale edge whose endpoint was despawned
  before the capture is captured declared state and restores verbatim,
  failing resolution honestly against the restored state), the
  component-ownership registry, the projected-component definitions, the
  registered bridge-projection source domains, and every domain's world
  snapshot at the same tick. Outside the
  contract: RNG state, system-internal state, event queues, network state (no
  network participation exists yet), view bindings, prototype links, stasis
  membership, and bridge projection mappings (the next bridge sync reconciles
  them).
- **Restore transaction:** restore validates the schema version, the universe
  id, and the complete restore plan — including the structural integrity of
  the captured relation edges (valid canonical references of this universe,
  non-empty keys, one edge per source key) — before any write, then applies
  the captured canonical state, rebuilds the relation graph from the captured
  directed edges (the mirrored received indexes are reconstructed from them),
  and reconciles every captured domain through its
  ring. A failed restore never reports success; a failed restore may leave
  partially reconciled state, so the universe must not be trusted until a
  later restore succeeds. Validation-phase failures write nothing. Restoring
  the active tick is an idempotent rebuild.
- **Replay:** the driver restores the universe to the snapshot at tick S and
  replays the half-open input interval (S, N] — the universe replays the same
  input stream across all domains at the declared boundary, and the snapshot
  at S already reflects tick S's inputs. An evicted snapshot or input history
  fails the replay honestly instead of silently replaying a shortened stream.
- **Eviction:** the store retains the last `Capacity` captured ticks; each
  domain ring retains its own last `Capacity` ticks. Restoring an evicted or
  pruned tick fails honestly.

## Flyweight intrinsic registry

`HereticalSolutions.Entities.Flyweight` (contracts in
`HereticalSolutions.Entities.Flyweight.Interfaces`) is the domain-scoped typed
registry of immutable shared content records. The contracts are
backend-neutral: no ECS backend, no networking, no Unity references.

- **Records, not entities.** A record is shared immutable content (a
  definition's component values), retained by registry lifetime, leases, and
  bindings — it is not a gameplay entity and carries no native backend handle.
- **Identity.** `IntrinsicDefinitionId` is the stable logical content identity
  (revisions share it); `IntrinsicRef` is the generation-safe local handle to
  exactly one record revision in exactly one registry (issuing-registry epoch,
  slot, slot generation, revision). A stale, foreign, retired, or
  revision-mismatched reference never resolves.
- **Registration before publication.** Each component type registers a stable
  schema id, its owning domain, and — for reference payloads — a
  deep-freeze/canonicalization policy. Unmanaged value types and strings need
  no policy. Conflicting schema ids, conflicting ownership, a policy supplied
  for a built-in payload, live `EntityRef`/`UniverseEntityRef` values anywhere
  in a component's value graph (nested structs, array elements, and generic
  collection arguments included), and pointer-typed or `IntPtr`/`UIntPtr`
  payloads (non-canonicalizable under the field-wise encoding) are rejected at
  registration.
- **Immutable revisions.** Publication validates schema, domain uniformity,
  and payload contracts, freezes policy payloads (later caller mutation cannot
  alter the record), computes the record's SHA-256 content hash over the
  canonical component encoding, and stores the values in the component's typed
  table. `PublishRevision` creates a new revision; previous revisions are
  retained and keep resolving their exact content until explicitly retired.
- **Typed reads.** `GetComponent<T>` returns a `ref readonly T` straight into
  the typed row storage — no boxing — valid until the next structural change.
- **Resolution support for backends.** Alongside typed reads the registry
  exposes component schema-id, stable registry-local ordinal, and component-type
  lookups, record component-id enumeration, and copy-out typed reads, so a
  backend binding/deviation surface can resolve effective component state without
  boxing. Resolved record metadata (`IntrinsicRecordInfo`) carries the record's
  single owning domain. The Arch ECS backend's binding surface (see the
  `HereticalSolutions.Entities.ArchECS` README) consumes these to attach an
  entity to one record, resolve deviation/suppression/intrinsic effective state,
  retain bound records through leases, and report effective changes.
- **Lifetime.** `AcquireLease` retains a record against retirement; releasing
  an unissued, duplicate, stale, or foreign lease, reference-count
  underflow/overflow, and retirement with live references are contract
  failures. `TryRetire` is refused while leased; retirement bumps the slot
  generation so stale references stay invalid before and after slot reuse.
- **Single-consumer.** Registration, publication, and retirement are boundary
  operations; the registry is not thread-safe.

Consumer-visible behavior change (prototype defaults): class-valued prototype
component defaults are no longer silently aliased across spawned entities and
the shared prototype list. Backends materialize them per spawn through the
registered `PrototypeDefaultPolicies` deep-copy policy or an explicit
shared-immutable declaration, and reject class-valued defaults without either
(see the `HereticalSolutions.Entities.ArchECS` module README). Value-type
defaults are unaffected.

## Flyweight snapshots and persistence

The flyweight surface participates in universe snapshots and the versioned
persistence format, so a captured universe rolls back the shared intrinsic
content its bindings depend on — not just the binding components:

- **Registry snapshot participation.** Each participating intrinsic registry
  captures its complete semantic state — the component catalog, every published
  record with its definition identity, revision, component values, and pinned
  SHA-256 content hash, and the registry allocator state. A candidate restore is
  validated before any write (schema version, registry epoch, catalog
  compatibility, pinned content hashes recomputed from the captured values, and
  allocator sanity); a missing record, a content-hash mismatch, or a catalog
  incompatibility fails the restore honestly and writes nothing. Restore rebuilds
  the registry exactly into the same instance, and operational registry state
  (live reference counts, outstanding leases, table row indices) is never
  serialized — it is reconstructed at restore, which invalidates every
  pre-restore lease.
- **Snapshot retention.** A captured snapshot holds retention leases on the
  records it declares, acquired all-or-nothing, so a record a snapshot depends on
  cannot be retired while that snapshot is retained. The leases are released when
  the snapshot is overwritten, evicted, pruned, or cleared.
- **Binding declarations.** The binding surface declares its resolvable bindings
  (exact record references, binding versions, and suppression state) so the
  snapshot names which registry records it retains and validates. A binding whose
  record does not resolve is entity-local state, not registry content, and travels
  with the domain's world snapshot. After a restore the binding surface rebuilds
  its retention leases.
- **Payload representation.** Dynamic records are captured as their full
  canonical component values, each pinned by a content hash that the restore
  recomputes and verifies; the retained-content manifest representation is a later
  optimization, not a correctness dependency. Policy payloads travel through the
  registry's versioned component-value encoding.
- **Persistence.** The versioned universe save carries the flyweight registry
  sections and binding declarations alongside the canonical universe state. A
  readonly-field struct converter reconstructs the binding component and its
  record reference (the runtime serializer does not write readonly fields back on
  deserialization by default). A loaded record whose flyweight sections do not
  validate is rejected before any ring write; a record payload whose value cannot
  round-trip through the JSON format fails content-hash validation honestly rather
  than restoring incorrectly.

Restore never substitutes defaults and never resolves "latest by definition
name": a snapshot that cannot validate its declared records fails before it
writes, and a stale or retired record reference does not resolve after restore.

## Static public intrinsic catalog

`IntrinsicCatalogBuilder` (in `HereticalSolutions.Entities.Flyweight`) builds a
versioned public intrinsic catalog (`IntrinsicCatalog` / `IntrinsicCatalogEntry` in
`HereticalSolutions.Entities.Flyweight.Interfaces`) from the registry's live published
records. The catalog is the source a network wire references: a replicated flyweight
binding references a catalog entry by a compact alias instead of resending the full record
payload, which is the bandwidth-saving mechanism the networking track measures.

- **Default-deny visibility.** The builder catalogs exactly the live revisions of the
  definitions the caller declares public (the allow-list). A record outside the allow-list
  is never cataloged and never replicated — a record can never leak into public catalog
  content by omission — and an allow-listed definition with no live published revision fails
  the build honestly.
- **Entry identity and wire representation.** Each entry carries its exact definition
  identity and revision, the pinned SHA-256 content hash, the component schema (sorted
  schema ids with the parallel registry-local ordinals suppression is keyed by), the owning
  domain, and the wire representation — the canonical encoding of every component value
  (payload policy when registered, built-in canonical encoding otherwise), reproduced so the
  entry's bytes correspond exactly to its pinned content hash.
- **Deterministic aliases and manifest.** Aliases are assigned deterministically from the
  entry order (definition identity ordinally, then revision), so two processes building the
  same catalog content assign identical aliases and compute identical manifest hashes without
  negotiation; an alias is catalog-scoped content identity, never a durable registry handle.
  The manifest hash is a SHA-256 digest over the catalog's canonical encoding (schema version,
  catalog version, and every entry in alias order), so two catalogs agreeing on schema
  version, catalog version, and manifest hash carry identical content.
- **Immutable and validated.** The catalog is immutable once built: a duplicate alias or a
  duplicate definition identity is rejected at construction, lookups resolve by alias or by
  exact definition identity and revision (never "latest by name"), and an alias outside the
  catalog resolves to nothing — the caller fails honestly rather than substituting.

## Dynamic catalog and predicted deviations

`IntrinsicDynamicCatalogPublisher` and `IntrinsicDynamicCatalogReceiver` (in
`HereticalSolutions.Entities.Flyweight`) extend the publication-time baseline catalog at
runtime: the server catalogs newly published record revisions and new definitions, and
receivers extend their shipped baseline with the produced updates. `IntrinsicCatalogUpdate`
(in `HereticalSolutions.Entities.Flyweight.Interfaces`) carries a delta (new entries with
server-assigned aliases, extending a base version) or a full catalog (a resync), with the
manifest hash over the full catalog's canonical encoding at the produced version.

- **Server-authoritative alias negotiation.** The publishing server assigns every alias:
  existing entries keep theirs, new entries receive fresh ones, and a receiver applies the
  delivered aliases without renegotiating the baseline. A receiver never authors catalog
  content — it only applies server updates.
- **Exact chaining, honest negotiation.** A delta applies only when its base version matches
  the receiver's current catalog version exactly; a stale or diverged receiver is refused
  with a counted reason and requires a full-catalog resync — never a silent adoption and
  never a substitution. Every applied update's manifest hash is recomputed over the full
  catalog and must match; a schema-version mismatch, an unknown component schema, a content
  divergence, or a revision-chain divergence all fail honestly.
- **Record materialization from the wire.** Each new entry's record is decoded from the
  entry's canonical wire representation (`IntrinsicCanonicalDecoder` — the exact counterpart
  of the built-in canonical encoding), re-encoded to verify the decode round-trips
  byte-identically, published at the entry's exact revision, and validated against the
  entry's pinned content hash. Re-applying an entry whose record is already published is
  idempotent while the content hash matches, so a resync never double-publishes.
  Dynamically cataloged records must use the built-in canonical encoding — a record carrying
  a payload policy is refused honestly, because a receiver cannot materialize
  policy-encoded content without a decode contract.
- **Default-deny visibility, bounded content.** Only definitions on the declared public
  allow-list can be dynamically cataloged — a non-public record never enters catalog or
  replicated content, even at runtime. Record wire bytes, catalog entry count, and update
  size are bounded; a bound violation fails publication honestly rather than growing
  unbounded catalog content.
- **The predicted-deviation boundary.** The receiver's binding-reference resolution
  (`TryResolveBindingReference`) resolves a replicated binding's catalog alias into the
  receiver's exact local record with the pinned content hash verified — the same exact,
  honest resolution the static catalog provides, now covering runtime-cataloged content.
  A stale receiver's catalog lacks the alias: the reference fails honestly and nothing
  resolves "latest by name".

## Dependencies

`HereticalSolutions.Entities.Interfaces` (entity identity, entity descriptors,
entity managers, and the spawn-pipeline request contracts); for the universe
coordinator, `HereticalSolutions.Entities.Universe.Interfaces` (canonical
references, domain membership records, membership states),
`HereticalSolutions.Entities.Snapshots` (the per-domain snapshot ring buffers
the universe snapshots compose), `HereticalSolutions.Entities.Flyweight.Interfaces`
(the flyweight snapshot contracts the universe snapshot's flyweight sections
compose), and for the universe relations
`HereticalSolutions.Relations.Interfaces` and `HereticalSolutions.Relations`
(the relation-graph node contracts and implementation the relation surface
composes) plus `HereticalSolutions.Repositories` (the repository-construction
surface backing the composed relation nodes). The flyweight registry depends on
`HereticalSolutions.Entities.Flyweight.Interfaces` (same module),
`HereticalSolutions.Entities.Interfaces`, and
`HereticalSolutions.Entities.Universe.Interfaces` (live-entity-reference
rejection); its contracts package is BCL-only. Beyond these first-party edges
the packages are BCL-only (`System`, `System.Collections.Generic`) and target
`net10.0`.

## Usage

```csharp
using HereticalSolutions.Entities;
using HereticalSolutions.Entities.Multiworld;

// Register worlds by id, with an optional friendly name.
var registry = new WorldRegistry();
registry.Register(0, authorityManager, "main");
registry.Register(1, projectionManager);

if (registry.TryGet("main", out var main))
{
    // Mirror the listed component types from authority to projection.
    var bridge = new WorldBridge(
        main,
        projectionManager,
        mirroredComponentTypes);

    // Drive once per frame from the synchronization stage of your
    // update pipeline; every Sync() copies every listed component type.
    bridge.Sync();
}
```

`WorldBridge` keeps no dirty tracking by design: each pass re-copies the
listed component types. This is documented, bounded duplication — the bridge
never shares state between the two managers.

### Mappings, lifecycle, and copy policies

Projection mappings are keyed by each authority's **full entity reference**
(slot id, generation, and world). `TryGetProjection` matches the exact full
reference only, so:

- a recycled authority slot (same numeric id, new generation) gets a fresh
  projection instead of inheriting the stale one;
- references from another world — including world-agnostic (`-1`) and
  fabricated-generation references — never alias into a mapping.

Lifecycle policy: an authority whose registration or native liveness is lost
has its projection despawned on the next `Sync`. When the optional marker
component is removed from an authority, its projection is despawned and
unmapped; re-adding the marker creates a fresh projection. When a mapped
projection is lost or destroyed on the target side (manager despawn or
external native destruction), the bridge reconciles by spawning a fresh
projection for the same authority; a stale mapping entry is never written
through, and a target slot reused by an unrelated entity is never touched
because its generation no longer validates. Removing a mirrored component
from the authority removes it from the projection within the same pass.

Component values follow an explicit copy policy — nothing is silently
shared:

- value types and strings copy directly (strings are immutable);
- other reference types require either a registered copy translator
  (`RegisterCopyTranslator`, which receives the source value and returns the
  isolated projected value) or an explicit immutable/shareable declaration
  (`AllowSharedComponent`, which shares the reference by design);
- component types that embed `EntityRef` fields (struct or class) require a
  registered translator that translates or rejects the embedded references —
  the bridge never interprets entity references inside component values;
- an unregistered reference-type or entity-reference-carrying mirrored
  component throws `InvalidOperationException` from `Sync`.

`Sync` is single-threaded and non-reentrant: call it once per frame from one
thread; a reentrant call throws `InvalidOperationException`. The bridge is
not thread-safe. Each bridge instance owns its mappings and copy policies;
two bridges over the same authority/target pair project independently.

### Entity universe

```csharp
using HereticalSolutions.Entities;
using HereticalSolutions.Entities.Multiworld;
using HereticalSolutions.Entities.Universe;

// One universe; each domain is one entity manager (any backend).
using var universe = new EntityUniverse(universeId: 1);
universe.TryRegisterDomain(simulationDomainId: 1, simulationManager);
universe.TryRegisterDomain(presentationDomainId: 2, presentationManager);

// Register the owning domain before a mutable component type is first
// materialized through a canonical spawn.
universe.TryRegisterComponentOwnership(typeof(SimHealth), simulationDomainId: 1);

// Canonical spawn: an eager primary membership in the simulation domain.
universe.TrySpawnCanonical(
    new SpawnRequest().WithScope(EEntityScope.LOCAL_SIM),
    simulationDomainId: 1,
    out var entity,
    out var error);

// Explicit secondary membership, then explicit cross-domain random access.
universe.TryAttachDomain(entity, presentationDomainId: 2);
universe.TryResolveLive(entity, presentationDomainId: 2, out var presentation);

// Or defer the domain-entity creation: the begin reserves the operation
// token, and a delayed completion carrying a stale token is rejected.
if (universe.TryBeginDeferredAttach(entity, audioDomainId: 3, out var token))
{
    // ... the domain entity is created later, by your own scheduling ...
    universe.TryCompleteDeferredAttach(entity, audioDomainId: 3, token);
}

// Queue structural changes during iteration; the drain boundary applies
// them in order under the fixed catch-up budget.
universe.QueueAddComponent(
    entity, simulationDomainId: 1, ComponentOverride.Create(new SimHealth { Value = 10 }));
universe.DrainStructuralCommands();

// Register a bridge as a universe-managed projection: a canonical despawn
// removes its projections immediately through the registered path, and a
// projected component type can never be authoritatively owned by the target
// domain.
var projectionBridge = new WorldBridge(
    simulationManager, presentationManager, mirroredComponentTypes);
universe.TryRegisterProjection(projectionBridge, simulationDomainId: 1);
universe.TryRegisterComponentOwnership(typeof(RenderTransform), simulationDomainId: 1);
universe.TryRegisterProjectedComponent(
    typeof(RenderTransform), simulationDomainId: 1, presentationDomainId: 2);
universe.TryResolveProjection(entity, out var projectedEntity);

// Despawn removes every membership, reconciles both domain entities, and
// removes the registered bridge projections of the despawned entities.
universe.TryDespawnCanonical(entity);
```

The bridge composes with the universe as the projection primitive: the
universe coordinates canonical lifecycle, `WorldBridge.Sync()` copies
authority state into the projection domain, and a registered bridge's
projections are removed immediately when its authority despawns through the
universe lifecycle (the bridge's own cleanup pass still handles authorities
destroyed outside the universe). `WorldBridge.TryRemoveProjection` is the
idempotent per-authority cleanup seam the registered path uses; the bridge
remains the copy engine.