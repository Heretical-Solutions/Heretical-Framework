# HereticalSolutions.Networking.Relevance.Interfaces

Engine-independent relevance contracts for Heretical Framework: the vocabulary a
game uses to express how relevant an entity is to a player, and the seams the
enforcement engine consumes. The package is replication-library-free — it names
no networking type — and game-logic-agnostic: it carries no position or spatial
state, so distance, occlusion, faction, or importance are the consumer policy's
own concern.

## Package

- Package ID: `HereticalSolutions.Networking.Relevance.Interfaces`
- Package version: `0.1.0-alpha.1` (initial pre-release; unpublished)
- Target frameworks: `net10.0`
- Runtime dependencies (first-party): `HereticalSolutions.Entities.Universe.Interfaces` `0.1.0-alpha.1`
  (project reference — the canonical entity reference `UniverseEntityRef` the
  relevance context is keyed on).
- Runtime dependencies (third-party): none.
- License: MIT (first-party code).

## Contracts

- `RelevanceTier` — one ordered relevance tier: how relevant an entity is to a
  single player. A tier is a plain ordered value (any integer), so a game can
  define its own tier scheme; the well-known `Hidden`/`Low`/`Normal`/`High`/
  `Critical` values are conveniences, not a closed set. Higher values are more
  relevant.
- `RelevanceContext` — the inputs one evaluation sees: the replication player
  id, the canonical entity reference, and the current replication tick. It
  deliberately carries no position or spatial state.
- `IRelevancePolicy` — the consumer-implemented relevance seam: given one
  (player, entity) evaluation context, produce the entity's relevance tier for
  that player. The enforcement engine calls this per tracked pair on its
  evaluation tick; it is the single relevance decision point.
- `RelevanceTierRule` — one tier's lever mapping: whether the entity is visible
  to the player (per-player interest), the minimum replication ticks between
  two replicated field updates, and whether the entity replicates at all (its
  network existence).
- `RelevanceChange` — one enforced relevance change: the tier of one
  (player, entity) pair moved from one value to another, raised by the engine
  after it drives the levers.

## Relationship to the enforcement engine

These contracts are the consumer-facing surface only. The default enforcement
engine that translates tiers into replication levers lives in the separate
`HereticalSolutions.Networking.Relevance` package, which composes the
LiteEntitySystem adapter. A consumer implements `IRelevancePolicy` with its own
game logic and configures `RelevanceTierRule` mappings; the engine does the
enforcement. Keeping the contracts replication-library-free lets a consumer
swap enforcement backends without touching its policy.