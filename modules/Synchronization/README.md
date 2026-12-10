# HereticalSolutions.Synchronization

Engine-independent synchronization, time, and timer modules for Heretical Framework.

## Packages

All packages share version `0.1.0-alpha.1` (initial pre-release; unpublished), target `net10.0`, and are MIT.

Rung 1 — contracts:

- `HereticalSolutions.Synchronization.Interfaces`
  - Runtime dependencies: `HereticalSolutions.Delegates.Interfaces`
  - Root contracts: `ISynchronizable`, `ISynchronizableWithDelta<TDelta>`, `ISynchronizationProvider`, `ISynchronizationWithDeltaProvider<TDelta>`, `ISynchronizationSubscriber`.
- `HereticalSolutions.Synchronization.Time.Timers.Interfaces`
  - Runtime dependencies: `HereticalSolutions.Synchronization.Interfaces`, `HereticalSolutions.Delegates.Interfaces`
  - Timer contracts: `ETimerState`, `IDateTimeProvider`, `ITimer`, `IValueTimer<TValue>`, `IFloatTimer`, `ITickTimer`, `IWallClockTimer`, `ITimerValueMath<TValue>`.

Rung 2 — Timers implementation + plain Persistence DTOs:

- `HereticalSolutions.Synchronization.Time.Timers`
  - Runtime dependencies: `Synchronization.Time.Timers.Interfaces`, `Synchronization.Interfaces`, `Synchronization.Time.Timers.Persistence`, `Delegates.Interfaces`, `LifetimeManagement.Interfaces`
  - `ValueTimer<TValue>` core, `FloatTimer`/`TickTimer`/`WallClockTimer`, value math, `SystemDateTimeProvider`, `TimerConsts`, and the two factories; plus an inlined `MathHelpers`.
- `HereticalSolutions.Synchronization.Time.Timers.Persistence`
  - Runtime dependencies: `Synchronization.Time.Timers.Interfaces`
  - Plain, format-agnostic state DTOs (`FloatTimerDTO`, `TickTimerDTO`, `WallClockTimerDTO`). All third-party serializer attributes are stripped and deferred to a later licensed Persistence-format rung.

Rung 3 — Time + TimerManagers (the ladder's last code rung):

- `HereticalSolutions.Synchronization.Time.Interfaces`
  - Runtime dependencies: `Synchronization.Interfaces`, `Synchronization.Time.Timers.Interfaces`
  - `ITimeUpdater`, `ITickUpdater`, and the interface-exposed `TimeUpdaterDescriptor`, `TickUpdaterDescriptor`, `EFixedDeltaOverflowPolicy`.
- `HereticalSolutions.Synchronization.Time`
  - Runtime dependencies: `Synchronization.Time.Interfaces`, `Synchronization.Interfaces`, `Synchronization.Time.Timers.Interfaces`, `Synchronization.Time.Timers`, `Delegates.Interfaces`, `LifetimeManagement.Interfaces`, `Logging.Interfaces`, `Logging`
  - `TimeUpdater`, `TickUpdater`, `TimeUpdaterFactory`; plus an inlined `MathHelpers`.
- `HereticalSolutions.Synchronization.Time.TimerManagers.Interfaces`
  - Runtime dependencies: `Synchronization.Time.Interfaces`, `Synchronization.Time.Timers.Interfaces`
  - `ITimerManager`, `ITimerHandle`.
- `HereticalSolutions.Synchronization.Time.TimerManagers`
  - Runtime dependencies: `Synchronization.Time.TimerManagers.Interfaces`, `Synchronization.Time.Interfaces`, `Synchronization.Time`, `Synchronization.Time.Timers.Interfaces`, `Synchronization.Time.Timers`, `ObjectPools.Interfaces`, `ObjectPools`, `Allocations.Interfaces`, `Allocations`, `Delegates.Interfaces`, `Logging.Interfaces`, `Logging`, `LifetimeManagement.Interfaces`
  - `TimerManager`, `TimerHandle`, `TimerManagerFactory` (pool-backed, 128/128 initial/growth).

DI rung — composition:

- `HereticalSolutions.Synchronization.DI`
  - Runtime dependencies: `Synchronization.Time.Timers`, `Synchronization.Time`, `Synchronization.Time.TimerManagers`, `Delegates.Interfaces`, `Delegates.DI`, `ObjectPools.Interfaces`, `ObjectPools.DI`, `DI.Interfaces`
  - `SynchronizationBinder` (priority 20, module "Synchronization") registers `TimerFactory`, `TimeUpdaterFactory`, `TimerManagerFactory` over the accepted V2 contracts, resolving `IPublisherFactory`/`ISubscriptionFactory` from `DelegatesBinder` and `IPoolCoreFactory` from `ObjectPoolsBinder` (Option-A-style rework per Delegates.DI #44 / ObjectPools.DI #39; the source's 4 absent V1 resolves dropped; no resolver args; `WallClockTimerFactory` intentionally not registered).

No package contains the third-party serializer formats, Unity integration, `.meta` files, asmdefs, or the discarded `Core` assembly.

This is the owner-approved corrected root-first Synchronization ladder (decision D-046). Rungs 1-3 plus the DI binder are complete (Wave C item 6 composition complete); Persistence-format (licensed third-party) and Unity integration remain deferred to their own owner instructions.

## Example

```csharp
using HereticalSolutions.Synchronization.Time;
using HereticalSolutions.Synchronization.Time.Timers;

// Timer and time-updater implementations arrive in the rung-2/3 packages.
IFloatTimer timer = /* constructed via TimerFactory */;
TimeUpdater updater = /* constructed via TimeUpdaterFactory */;
```

## Scope

Source namespaces `HereticalSolutions.Synchronization.V2[.Time[.Timers[.TimerManagers]]]` are normalized to `HereticalSolutions.Synchronization[.Time[.Timers[.TimerManagers]]]` (D-015); original `V2` names remain only in `sourcePath`/provenance. The V1 `Delegates.NonAlloc` and `ObjectPools.Configurable` surfaces are retargeted to the accepted V2 contracts (`INonAllocSubscription`→`ISubscription`, `INonAllocSubscribable`→`ISubscribableSingleArg<ITimer>`, `NonAllocBroadcasterGeneric<T>`→`IBroadcasterSingleArg<T>`, `NonAllocPinger`→`IPinger`, `ConfigurableStackPoolFactory`→`IPoolCoreFactory`) — behavior-preserving. The interface-exposed descriptors/enum sit with the `Time.Interfaces` contracts (Option A; a `Time.Interfaces`↔`Time` cycle otherwise), and `MathHelpers.EPSILON`/`Clamp<T>` are inlined.

## Verification

Run from the product repository root:

```sh
python3 eng/verify-module.py modules/Synchronization
```

Builds all nine packages for both target frameworks, runs the 97 tests, inspects packages/provenance, and compiles nine exact local-package consumers.

See the [module dossier](../../docs/migration/modules/synchronization-interfaces.md) and [verification evidence](../../docs/migration/modules/synchronization-interfaces-verification.md).
