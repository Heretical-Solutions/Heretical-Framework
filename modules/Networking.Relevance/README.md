# HereticalSolutions.Networking.Relevance

The default relevance enforcement engine for Heretical Framework: an
application-facing layer that lets a game express how RELEVANT an entity is to a
player — visibility, occlusion, priority, importance — and enforces it through
the levers the merged LiteEntitySystem (LES) adapter actually exposes. Relevance
is the consumer's concern: this package carries no position, distance, or
occlusion logic. A game supplies its own relevance computation through an
`IRelevancePolicy` and maps relevance tiers to levers through
`RelevanceTierRule`; the engine evaluates and enforces.

This is an AUTHORED implementation (no source import; its provenance is its
`authoredFiles` target hashes recorded in the module's `migration.json`).

## What relevance is here

Relevance is not about space. Two cases are both relevance:

- **Visibility / occlusion** — entities in a closed room 1 m away are not
  propagated to players in another room.
- **Priority / importance** — some entities are less relevant than others and
  should update less frequently (the Unreal Engine sense of relevance).

The engine wraps relevance on top of LES's available levers. It never computes
relevance itself — the consumer's policy is the single decision point.

## The three levers

The engine enforces a relevance tier through the three levers LES 1.3.0 makes
available:

1. **Sync-group gating (per-player field visibility).** A tier's `Visible` flag
   drives the per-player interest registry (`LesInterestManager`): a visible
   tier enables the entity's declared sync group for the player, a gated tier
   disables it. The group-gated fields stop reaching the gated player while
   ungated fields still flow. This is the lever the adapter's
   `LesInterestManager` already provides; the engine drives it, it does not
   rebuild it.
2. **Change-tick throttling (update frequency).** A tier's `UpdateIntervalTicks`
   gates the cadence at which the replicated fields are written. LES emits a
   field diff only when the field's change tick is newer than the player's
   watermark, and the change tick is stamped when the server writes the field.
   By gating the write cadence for throttled tiers, the engine makes LES emit
   diffs only every N ticks for low-relevance entities while a high-relevance
   tier still emits every tick. The mechanism and its honest limits are recorded
   below.
3. **Dynamic lifecycle (network existence).** A tier's `Exists` flag spawns or
   destroys the network entity when the aggregate relevance crosses the
   existence threshold. The creation-event leak (LES lifecycle events reach
   every client, not only interested ones) is recorded below.

## Consumer usage

A game plugs in its own game logic through the contracts package
(`HereticalSolutions.Networking.Relevance.Interfaces`):

```csharp
// 1. The game's relevance computation — distance, occlusion, faction,
//    importance, quest state, whatever the game uses. No LES types, no
//    engine internals; the context carries the player id, the canonical
//    entity, and the tick, and nothing spatial.
sealed class MyRelevancePolicy : IRelevancePolicy
{
    public RelevanceTier Evaluate(RelevanceContext context)
    {
        // Example: a non-spatial importance tag decides the tier.
        return myGame.ImportanceOf(context.Canonical) > 0
            ? RelevanceTier.High
            : RelevanceTier.Normal;
    }
}

// 2. The tier-to-lever mapping the game configures.
var rules = new[]
{
    new RelevanceTierRule((int)RelevanceTier.Hidden,   visible: false, updateIntervalTicks: 1, exists: false),
    new RelevanceTierRule((int)RelevanceTier.Low,      visible: false, updateIntervalTicks: 8, exists: true),
    new RelevanceTierRule((int)RelevanceTier.Normal,   visible: true,  updateIntervalTicks: 1, exists: true),
    new RelevanceTierRule((int)RelevanceTier.High,     visible: true,  updateIntervalTicks: 1, exists: true),
};

// 3. The engine composes the merged LES adapter's seams.
var relevance = new RelevanceService(
    serverSession.EntityManager,
    replicationAdapter,
    interestManager,
    new MyRelevancePolicy(),
    rules);

// 4. Publish replicated fields through the engine so throttling applies, and
//    track the players and entities relevance governs.
relevance.RegisterChangeHandler<MyProbeState>(PublishProbe);
relevance.TryTrackPlayer(player);
relevance.TryTrack(probeCanonical, recreate: c => replicationAdapter.AddNetworkEntity<MyProbe>(c, init));
interestManager.SetInterestGroup(probeCanonical, SyncGroup.SyncGroup1);

// 5. Run enforcement on the replication tick the game composes (the driver's
//    pre-universe phase, so tier changes land before publication).
driver.PhaseExecuted += (phase, tick) =>
{
    if (phase == LesTickPhase.BeforeUniversePhase) relevance.Evaluate();
};
```

The consumer never touches LES internals — only the relevance interfaces, their
policy, and the adapter seams it already composes.

## Change-tick throttling: mechanism and limits

LES 1.3.0's per-field change tick (`StateSerializer._fieldChangeTicks`) is
internal and cannot be manipulated from outside the assembly, and the
per-player diff gate (`MakeDiff`) keys on it. The clean, non-corrupting signal
the engine can control is the WRITE cadence: a field's change tick is stamped
when the server writes the replicated value, and LES emits a diff for a player
only when that tick is newer than the player's received-state watermark. The
engine therefore throttles at the publication path — it gates the dispatch of
change handlers registered through `RegisterChangeHandler`, so a throttled
tier's replicated fields are written (and thus diffed) at most every
`UpdateIntervalTicks` ticks. The pending store is keyed BY COMPONENT TYPE:
each throttled component type has its own pending-publish slot, so a
suppressed write for one component type is never overwritten by another
component type's suppressed write. When the gate reopens, every deferred
component type's write is re-attempted against current authoritative state, so
no suppressed write is lost.

Honest limits of Lever 2:

- **Per-entity, not per-player, frequency.** LES's field change tick is
  per-entity server-side state, so two players cannot receive the same field at
  different frequencies. Throttling applies to all players who see the field;
  per-player differentiation of WHAT is seen is Lever 1 (sync groups), and
  per-player differentiation of HOW OFTEN is not expressible over LES 1.3.0.
- **Aggregate tier governs throttling.** The interval comes from the entity's
  aggregate (most-relevant) tier across the players currently tracking it, so a
  single high-relevance observer keeps the entity un-throttled for everyone.
- **Sequence observation.** A throttled dispatch may defer a change record; the
  handler re-reads current authoritative state by contract, so correctness is
  preserved, but a throttled entity's handler does not observe a strictly
  monotonic record sequence. Within one throttle window, a component type whose
  state changes repeatedly keeps only its latest change pending — intermediate
  values are coalesced (the handler reads current state at dispatch, so the
  latest value is what replicates).

## Creation-event leak (Lever 3 limitation)

LES lifecycle events (spawn/destroy) are broadcast to every client regardless
of per-player interest, so per-player existence is not expressible over
LES 1.3.0. The engine approximates existence per entity via the aggregate
relevance tier: the network entity is destroyed when every tracking player's
tier says it must not exist, and re-created through the consumer's factory when
any player's tier says it must. The destroy/re-create events still reach every
client — this is recorded as the honest behaviour, not papered over.

## Other recorded limitations

- **Interest re-assertion after re-creation.** After a lifecycle re-creation the
  engine re-asserts per-player interest on the fresh network object; a player
  whose interest did not change still converges because the interest registry's
  toggle is change-convergent and re-applied on re-creation.
- **No debounce.** Tier flapping enforces each crossing immediately (no
  debouncing); LES state stays coherent (the engine converges interest,
  throttling, and existence to the latest tier), but rapid flapping causes real
  lifecycle churn. Consumers should debounce their policies if that matters.
- **No spatial assumptions.** The engine and the relevance context carry no
  position; distance/occlusion are purely the consumer policy's inputs.

## Package

- Package ID: `HereticalSolutions.Networking.Relevance`
- Package version: `0.1.0-alpha.1` (initial pre-release; unpublished)
- Target frameworks: `net10.0`
- First-party dependencies (project references):
  - `HereticalSolutions.Networking.LiteEntitySystem` `0.1.0-alpha.1` (the merged
    LES adapter: `LesInterestManager`, the replication adapter, the identity map)
  - `HereticalSolutions.Networking.Relevance.Interfaces` `0.1.0-alpha.1` (the
    relevance contracts)
  - `HereticalSolutions.Entities.Universe.Interfaces` `0.1.0-alpha.1` (the
    canonical entity reference and change records)
- Third-party dependencies: `LiteEntitySystem` `[1.3.0]` (exact pin, already
  introduced by the LES adapter module; this package consumes the same pin and
  introduces no new third-party dependency). LiteEntitySystem types stay
  confined to this implementation package; the contracts package is LES-free.
- License: MIT (first-party code). LiteEntitySystem is MIT (upstream).

## Relationship to the contracts package

The relevance vocabulary (`RelevanceTier`, `RelevanceContext`,
`IRelevancePolicy`, `RelevanceTierRule`, `RelevanceChange`) lives in the
LES-free `HereticalSolutions.Networking.Relevance.Interfaces` package so a
consumer's policy never depends on a replication library. This package is the
default enforcement engine that composes the LES adapter; a consumer could swap
in a different enforcement backend without touching its policy.