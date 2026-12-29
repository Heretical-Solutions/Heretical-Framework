# HereticalSolutions.Networking.LiteEntitySystem

Engine-independent LiteEntitySystem replication adapter over the EntityUniverse: the
AUTHORED proof-of-integration that binds the landed universe stack (canonical spawn,
change tracking, domain membership, projection domains) to the LiteEntitySystem
replication library over real LiteNetLib transport. The module carries the adapter
seams the networking architecture designates — the session-scoped network identity
mapping store (`LesNetworkIdentityMap`, generation-safe `(slot, version)` keys bound to
`UniverseEntityRef` + domain `EntityRef` with duplicate rejection and tombstoning), the
server publication adapter (`LesServerReplicationAdapter`: canonical↔network-object
binding, explicit lifecycle primitives, change-record routing to declared replication
handlers at the publication phase, and the server-interest sync-group seam), the client
projection adapter (`LesClientProjectionAdapter`: network-object lifecycle projected into
the projection domain through the universe's spawn pipeline with a client-side prototype
allow-list registry, plus the LES-owned prediction lifecycle — rollback/replay state
observation, predicted-entity projection with server-confirmed recreation reconciliation,
and the input-freshness seam), the server-side per-player interest registry
(`LesInterestManager`: interest gating of field visibility through each entity's declared
sync group, owner exemption preserved), the tick-driver composition (`LesUniverseTickDriver`:
replication manager update aligned with the universe's declared tick phases — composition
only), and the LiteNetLib session composition (`LesServerSession`/`LesClientSession`:
loopback-only transport hosting, connection approval, deterministic inbound packet
impairment).

The adapters are the only place LiteEntitySystem (and LiteNetLib) types appear; the
framework side stays replication-library-free. The module is a single implementation
package: the server-authoritative proof needs no consumer-facing contract surface, so no
`.Interfaces` satellite is carried (recorded decision — the adapter types are concrete
composition services bound to the replication library, and a contracts satellite would
force speculative interface design without a second consumer).

## Package

- Package ID: `HereticalSolutions.Networking.LiteEntitySystem`
- Package version: `0.1.0-alpha.1` (initial pre-release; unpublished)
- Target frameworks: `net10.0`
- Runtime dependencies (first-party): `HereticalSolutions.Entities.Interfaces`,
  `HereticalSolutions.Entities.Universe.Interfaces`, `HereticalSolutions.Entities.Multiworld`,
  and `HereticalSolutions.Entities.Flyweight.Interfaces`
  `0.1.0-alpha.1` (project references). The flyweight contracts edge carries the
  backend-neutral static-catalog network-proof surface (the versioned public intrinsic
  catalog and its definition identity); the catalog contracts stay replication-library-free.
- Runtime dependencies (third-party): `LiteEntitySystem` `[1.3.0]` (Apache-2.0, exact pin —
  owner-approved dependency election 2026-12-20) and `LiteNetLib` `[2.1.5]` (MIT — the
  landed exact CPM floor; the session composition binds the LiteNetLib API directly, and
  the direct declaration also floors the transitive resolution, because central package
  management does not floor transitives: a transitive-only consumer would resolve
  LiteEntitySystem's declared `2.0.1`). `K4os.Compression.LZ4` `1.3.8` arrives as a
  LiteEntitySystem transitive and matches the landed exact pin with no movement.
- Test-only dependency: `LiteNetLib` `[2.1.5]` (the integration harness wires the
  transport directly) plus the repository's NUnit/Test.Sdk pins.
- License: MIT (first-party code); LiteEntitySystem Apache-2.0 and LiteNetLib MIT rides
  with the dependency declarations (see `THIRD_PARTY_NOTICES.md` and
  `docs/migration/third-party-ledger.md`).

## Proof-of-integration slice

The integration suite (`HereticalSolutions.Networking.LiteEntitySystem.Tests`) runs one
LiteEntitySystem server and two real clients over loopback LiteNetLib transport (ephemeral
ports, `127.0.0.1`/`::1` binds only) and exercises the server-authoritative slice:

- topology: two clients connect; both receive the replicated entity with matching synced
  values (`SyncVar<int>` score, `SyncVar<float>` integrity, replicated prototype key);
- replication: an authoritative state change replicates to both clients through the
  change tracker → publication phase → synced-field path;
- input: continuous client input is validated (finite, per-axis magnitude cap) before
  applying to authoritative state; over-cap and non-finite input is rejected and never
  applied;
- requests: the reliable class-request path (the reflective LiteNetLib serialization path
  the compatibility proof targets) delivers both an accept and a reject verdict;
- RPC: one server RPC (`SendToAll`) reaches both clients;
- lifecycle: probe and owned-pawn spawn/update/despawn run through the framework APIs
  (canonical spawn/despawn + adapter lifecycle primitives) and reflect on clients;
- resync: a client that misses an unacknowledged server change (deterministic state-diff
  drop) converges again after the server's forced-baseline resync timeout; a separate test
  pins the measured 1.3.0 limitation that a client-local mutation of an acknowledged stable
  field is not corrected by resync (the server re-delivers unacknowledged changes only);
- sync groups: a group-disabled client stops receiving the gated field while ungrouped
  fields continue; re-enable resumes with the current value; the owner toggle is ignored;
  construction/destruction still replicates under a disabled group;
- impairment: dropped client input persists the stale last input (recorded finding) and
  recovery reverses the motion with fresh input;
- ordering/threading: client fields are applied before the constructed callback; the server
  request processes at tick start before entity updates in the same logic tick; sync-group
  changes are observed at baseline and on toggle; all replication callbacks were measured
  on the driver thread (no internal thread hops observed at 1.3.0);
- compatibility: the suite pins the resolved assembly versions (LiteEntitySystem 1.3.0 over
  LiteNetLib 2.1.5 on `net10.0`) — the OPEN-NET-01 runtime proof.

## Prediction and interest management

The prediction and interest slice extends the same suite (76 tests total across the
server-authoritative, prediction/interest, and static-catalog slices) over the
server-authoritative proof:

- immediate local prediction: an owned pawn flagged for local prediction applies its
  controller's current input to its synced position on the client ahead of any server
  round-trip — measured by stepping only the client while the authoritative state stays put;
- server-authoritative reconciliation: the server validates and applies the same input; a
  forced authoritative correction is adopted exactly once input is stabilized, and an
  over-cap input rejected by validation never contaminates authoritative state (prediction
  does not bypass validation);
- measured rollback/replay: a rejected prediction diverges and the rollback window is
  observed (`OnBeforeRollback`/`OnRollback` counts and updates inside the rollback state);
  rollback replay converges the predicted pawn to the authoritative state exactly;
- predicted-entity lifecycle: a client-spawned predicted marker is projected into the
  projection domain with its identity binding; the server-spawned marker replicates and the
  server despawn removes the projection. `OnEntityRecreated` server-confirmation
  reconciliation is recorded as measured behavior (the minimal harness does not drive the
  library's construct-RPC confirmation flow — recorded limitation);
- input freshness: the prediction boundary stamps input production
  (`NoteInputProduced`/`LastInputProducedTick`/`InputAgeInTicks`), distinguishing freshly
  produced input from input the simulation runs on after the production window passed;
- resync adjacent to predicted divergence: a forced baseline resync resets the client state
  machinery, rollback replay over cleared input history is a no-op, and the client converges
  to the resynced authoritative state with the adapter-owned identity mapping intact;
- determinism: two fresh harnesses run an identical input sequence with forced completion;
  the reconciliation endpoint is identical even though intermediate rollback-boundary counts
  vary with wall-clock scheduling (recorded);
- interest bandwidth evidence: an interested client receives the group-gated field updates
  while an uninterested client receives none (per-client delivered-update counts measured);
  a mid-session unsubscribe freezes delivery at the next boundary and a resubscribe resumes
  it with the current gated value; the ungrouped field still delivers to the uninterested
  client (field visibility composes with interest); the owner exemption is preserved.

## Static-catalog network proof

The static-catalog slice extends the same suite over the flyweight track's first network
stage: a versioned public intrinsic catalog lets a replicated flyweight binding travel as a
compact catalog reference instead of the full record payload. The server owns the catalog;
clients verify it and resolve references against it:

- catalog ownership and manifest: `LesFlyweightCatalogServer` owns the versioned public
  catalog, writes its manifest (schema version, catalog version, manifest hash) into a
  replicated anchor (`IFlyweightCatalogAnchor` + the unmanaged `CatalogManifestHash`), and
  resolves the compact alias a bound record replicates as — a record whose definition
  revision the catalog does not carry fails honestly and is never replicated under a
  substituted identity;
- connection verification and resolution: `LesFlyweightCatalogSync` verifies the server
  manifest against the client's expected catalog (schema version, catalog version, and
  manifest hash must all match) before any reference resolves, then resolves a replicated
  alias into the client's exact local record with the pinned content hash verified. While
  unverified — before the manifest arrives or after any mismatch — no reference resolves;
  every unknown alias, missing local record, or content-hash mismatch fails honestly with a
  counted reason, and nothing resolves "latest by name";
- the catalog is publication-time static: it is built once from the registry's
  allow-listed public records (default-deny — a non-public record is never cataloged or
  replicated) and never mutated for a session;
- sync-group composition: the catalog reference rides the existing replication path; a
  sync-group-disabled client still receives the ungated reference while the group's own
  gated field stops (field visibility composes; no whole-entity interest is attempted);
- measured bandwidth: `FlyweightBandwidthTests` measures the catalog-reference replication
  over real LES loopback transport against both baselines the design names — the
  full-default payload path and the existing PrototypeKey compact-key path — counting real
  wire bytes and packets per phase (initial spawn, steady local-state updates, late-join
  resync) through a transport observability seam (`LesTransportStatistics`, enabled per
  session without touching connection approval or the replication path). The measured
  finding is honest: the catalog reference beats the full-default payload path, but against
  a well-behaved PrototypeKey baseline — which already replicates a compact key and avoids
  resending defaults — the catalog reference carries a suppression mask plus a one-time
  catalog manifest, so it costs more, not less. Its value is shared runtime resolution,
  versioning, and dynamic content, not a claimed bandwidth saving over the compact-key
  baseline.

## Dynamic catalog and sparse predicted deviations

The dynamic-catalog and sparse-deviation slices extend the suite over the flyweight track's
runtime network stage: the catalog grows at runtime instead of being publication-time static,
and flyweight deviations replicate sparsely over the prediction lifecycle instead of riding
the full record payload.

- **runtime catalog delivery**: `LesFlyweightDynamicCatalogServer` delivers a catalog update
  produced by the authoritative backend-neutral publisher through a replicated anchor
  (`IFlyweightDynamicCatalogAnchor` + the bounded fixed-capacity `FlyweightCatalogUpdateWire`
  riding the reliable replication stream's raw-byte field synchronization). A delivery whose
  canonical encoding exceeds the wire capacity is refused honestly with a counted reason; the
  single-field anchor carrier delivers at most one update per replication tick, so a publisher
  paces updates accordingly.
- **honest client application**: `LesFlyweightDynamicCatalogSync` reads the anchor's update,
  decodes it, and applies it through the backend-neutral catalog applier seam
  (`IIntrinsicDynamicCatalogApplier`): application is idempotent per delivery sequence, a
  replayed or stale sequence is ignored, an undecodable payload fails honestly, and an
  applier refusal — a stale base version, a manifest mismatch, an unknown component schema,
  a content divergence — propagates with its counted reason and leaves the sequence unapplied
  so the update can be redelivered. A stale receiver requires the full-catalog resync the
  server delivers through the same seam.
- **sparse deviation replication**: `LesFlyweightDeviationPublisher` publishes a bound
  entity's deviation state through the consumer's declared wire fields — an inherited
  component sends its overridden state and never the shared intrinsic payload, an overridden
  component sends its full current override value beside it. `LesFlyweightDeviationApplier`
  applies the replicated (or locally predicted) state to the projection: an override is set
  or replaced, a return to the inherited state is an explicit replicated state that reverts
  (never an omitted value), application is state-based and idempotent, and a full state and
  incremental changes converge the projection to identical content. An override equal to the
  intrinsic value is still an override — the replicated state is authoritative, never derived
  from value comparison.
- **the prediction boundary**: predicted deviation state rides the prediction lifecycle's
  rollback-tracked wire fields — a client-local prediction the projection applies before
  server confirmation; when the server's authoritative state diverges, the rollback window
  fires and the predicted deviation is discarded, the projection converges to the
  server-authoritative state through the same idempotent application surface, and the
  predicted value is never adopted. The client's prediction never authoritatively changes the
  server state.
- **measured deviation bandwidth**: `FlyweightDeviationBandwidthTests` measures the sparse
  predicted-deviation replication against the full-replication baseline over real LES loopback
  with the prediction lifecycle exercised (predicted entity, rollback, convergence), counting
  the predicted client's received bytes per phase. The measured finding is honest: the sparse
  shape beats the full-record baseline per deviation round (1.57x at the measured payload
  scale — framing overhead dilutes the 4x payload ratio, and the advantage grows with record
  size), the prediction write itself costs no wire (predicted state is client-local), and the
  fixed-capacity update carrier sends its whole packing per delivered update.

## Example

```csharp
using HereticalSolutions.Networking.LiteEntitySystem;

// Server side: session + universe + publication adapter + tick driver.
var types = MyTypes.Build();
var server = new LesServerSession(types, headerByte: 0x5A, framesPerSecond: 120,
    ServerSendRate.EqualToFPS);
server.Start(0); // ephemeral loopback port

var universe = new EntityUniverse(universeId: 1);
var world = new ArchECSEntityManager();
universe.TryRegisterDomain(1, world);
var identities = new LesNetworkIdentityMap(sessionEpoch: 1);
var publication = new LesServerReplicationAdapter(server.EntityManager, universe, 1, identities);
var driver = new LesUniverseTickDriver(server.EntityManager, universe);

// Bind a replicated entity after the framework spawn, publish drained changes at the
// phase boundary, and run one driver step per frame.
var canonical = universe.TrySpawnCanonical(request, 1, out _, out _);
publication.AddNetworkEntity<MyProbe>(canonical);
driver.PhaseExecuted += (phase, tick) =>
{
    if (phase == LesTickPhase.AfterUniversePhase)
        publication.PublishChanges(changeTracker);
};
driver.RunTick(tick);
server.Update(); // transport pump
```

## Limitations and findings

- Prediction is LES-owned and client-local only: the predicted pawn advances from local
  input and the server stays authoritative (validation gates authoritative application; a
  rejected prediction is corrected, never adopted). Whole-Arch (entity-state) rollback over
  the universe worlds stays deferred by the program — only the replication library's owned
  prediction state rolls back and replays.
- Interest management gates field visibility through sync groups only: a per-player interest
  registry enables/disables each entity's declared sync group, so an uninterested client
  stops receiving the group-gated field updates. Whole-entity gating is out of the
  sync-group mechanism's reach — entity construction/destruction and ungrouped fields still
  replicate to every client regardless of interest (the OPEN-NET-03 lifecycle/ungrouped-field
  bandwidth gap; whole-entity PVS would need dynamic entity lifecycle/application partitioning
  or another explicit mechanism, a separate architecture decision).
- `OnEntityRecreated` server-confirmation reconciliation of a predicted marker is recorded as
  measured behavior, not asserted: the minimal harness does not drive the library's
  construct-RPC confirmation flow, so the predicted projection and the server-marker
  lifecycle are proven independently.
- The input-freshness seam stamps client input production at the prediction boundary; the
  server side still reuses the previous input while none arrives (documented 1.3.0 behavior —
  the server applies input per tick and may reuse the prior input when a tick's input is
  missing), and driver-level translation coalesces multiple logic ticks to the latest input.
- The resync path re-delivers unacknowledged changes only; a full server-side re-baseline
  of a diverged-but-acknowledged client is not performed by 1.3.0 (pinned by a test).
- Loopback/ephemeral transport only; the session binds explicit loopback addresses and the
  connection key is optional (empty accepts — proof-only posture). The authenticated
  handshake and reconnection protocol remain a separate session-design stage (OPEN-NET-04).
- The static catalog is publication-time static: it is built once from the registry's
  allow-listed public records (default-deny) and never mutated for a session. The dynamic
  catalog service (bounded record publication, catalog-miss request, full-catalog/entry
  resync) and the wire-level sparse predicted-deviation rollback are later stages, not this
  surface. Only the binding's inline suppression mask (component ordinals 0–63) replicates
  on this wire; spilled suppression (ordinals 64 and above) is not replicated and would ride
  a full-state-correction path. The measured bandwidth steady phase captures LES's
  real-time-rate-driven delta emission (a steady pump duration is required for deltas to
  emit), so the arm comparison is driven by the initial-spawn and late-join resync baselines
  where the payload-versus-catalog-reference difference manifests; against the compact-key
  PrototypeKey baseline the catalog reference costs more (mask + one-time manifest), reported
  honestly rather than claimed as a saving.