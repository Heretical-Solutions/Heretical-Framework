# Heretical Solutions FloatingOrigin

Engine-independent world rebasing for large worlds. Gameplay and data retain stable global coordinates while presentation objects remain near the engine origin. The core uses `System.Numerics.Vector3`; it has no Unity, physics-engine, streaming, logging, or third-party runtime dependency.

## Packages

- `HereticalSolutions.FloatingOrigin.Interfaces`: `GlobalPosition`, `RebaseArgs`, `ERebasePhase`, and the policy/provider/handler contracts. No dependencies.
- `HereticalSolutions.FloatingOrigin`: `ThresholdRebasePolicy`, `RebaseRegistry`, `WorldOffsetProvider`, and the `RebaseEvent` facade. Depends only on the interfaces package.
- `HereticalSolutions.FloatingOrigin.DI`: optional default composition through the accepted `HereticalSolutions.DI.Interfaces` abstraction. The core remains DI-free.

All three target `net10.0`. Unity transform/camera/particle adapters and the WorldStreaming bridge are excluded from this core migration.

## Coordinate spaces

```text
presentation = global - CurrentOffset
global       = presentation + CurrentOffset
```

`GlobalPosition` is a float-backed value type; its range comes from logical rebasing, not from double-precision coordinates. Store global coordinates for gameplay/save data and resolve engine presentation positions through the provider.

```csharp
using System.Numerics;
using HereticalSolutions.FloatingOrigin;

var provider = new WorldOffsetProvider(new ThresholdRebasePolicy());
provider.Tick(new Vector3(0f, 0f, 150f), deltaTime: 1f);

Vector3 presentation = provider.ToPresentation(new GlobalPosition(0f, 0f, 150f));
GlobalPosition global = provider.ToGlobal(presentation);
```

The default threshold is 100 units, cooldown 0.5 seconds, and snap quantum 1 unit. Constructor values must be finite; threshold/cooldown are non-negative and snap quantum is strictly positive.

## Rebase orchestration

Rebases are synchronous and discrete on the caller's thread. Handlers run by ascending `Order`, preserving registration order for ties, through:

1. `Prepare`: the provider still exposes the old offset; consumers snapshot state.
2. `Apply`: the provider exposes the new offset; consumers move presentation objects by `-args.Delta`.
3. `Settled`: consumers resume normal activity.

A handler exception is isolated and reported through `HandlerException`; later handlers and phases still run. `RebaseCompleted` fires after `Settled`. Nested rebases from a handler are refused. Registration uses a stable snapshot per phase; registrations made during a phase participate in the next phase.

`RebaseEvent` is a facade that creates and exposes one provider/registry pipeline. Do not compose an independent registry or a second `RebaseEvent` and expect it to share another provider's state.

## DI composition

`FloatingOriginBinder` constructs one default policy and one provider, then registers the same provider instance as both `WorldOffsetProvider` and `IWorldOffsetProvider`. This explicit instance approach avoids backend-specific constructor selection and multi-service/factory lifetime differences. It also registers the default policy as `IRebasePolicy`.

The binder constructs its defaults eagerly. A host needing a custom policy must replace the composed provider registrations too; replacing only `IRebasePolicy` does not reconfigure the already-created provider. Resolve the concrete provider to tick/advance time or access its registry. The binder does not register a separate registry or `RebaseEvent`.

The adapter does not modify DI or any DI backend and does not require a concrete container package.

## Verification

From the Framework repository root:

```bash
python3 eng/verify-module.py modules/FloatingOrigin
```

The module includes all 56 source tests plus four migration tests for finite policy validation and shared-instance DI registration. Fresh command-level evidence is recorded in `docs/migration/modules/floating-origin-verification.md` after validation. See `docs/migration/modules/floating-origin.md` for the exact source allowlist, dependency decisions, and provenance.

Source revision: `e095e8099479b0028f83e968934f43380af4cd0d`. Source `FloatingOrigin` is already unversioned, so no generation-suffix normalization is required.
