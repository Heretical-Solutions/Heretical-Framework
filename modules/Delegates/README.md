# Heretical Solutions Delegates

Engine-independent delegates for engine-free .NET: non-allocating publishers, broadcasters, and pingers with pooled invocation-context snapshots, plus plain and pool-backed subscription factories. Nothing here depends on Unity, on a native runtime, or on a DI container.

## Packages

- `HereticalSolutions.Delegates.Interfaces`: the publisher/broadcaster/pinger contracts, the subscribable and subscription contracts, the invokable contracts, and the `IPublisherFactory`/`ISubscriptionFactory` contracts. It depends on `HereticalSolutions.Bags.Interfaces` (the `LinkedListEnumerable<T>` struct returned by `AllSubscriptions`, the same dependency-free contract type used by the merged bag API) and on `HereticalSolutions.LifetimeManagement.Interfaces` (`ICleanuppable`/`IDisposable` lifecycle bases) at `0.1.0-alpha.1`.
- `HereticalSolutions.Delegates`: `Pinger`, `BroadcasterSingleArg<T1>`, `BroadcasterTwoArgs<T1,T2>`, `BroadcasterThreeArgs<T1,T2,T3>`, `SubscriptionBase`, the four concrete subscription types, `PublisherFactory`, `SubscriptionFactory`, and `PooledSubscriptionFactory`. It depends on Delegates.Interfaces, Bags.Interfaces, ObjectPools.Interfaces, ObjectPools, Allocations, Logging, and LifetimeManagement.Interfaces at `0.1.0-alpha.1`.
- `HereticalSolutions.Delegates.DI`: the optional `DelegatesBinder` registering the accepted publisher/subscription factories plus the null-root logger resolver and the accepted non-alloc bag factory over the already-registered `IPoolCoreFactory` (from `ObjectPools.DI`). It depends on Delegates, Delegates.Interfaces, Bags.NonAlloc, Bags.Interfaces, ObjectPools.Interfaces, ObjectPools.DI, DI.Interfaces, Logging, and Logging.Interfaces at `0.1.0-alpha.1`.

All packages target `net10.0`; tests target `net10.0`. The packages are independent of the Unity source repository and contain no `.meta` or asmdef files. Source `HereticalSolutions.Delegates.V2` namespaces are normalized to the accepted unversioned `HereticalSolutions.Delegates` namespace (and the base `.Factories`/`.DI`/`.Tests` sub-namespaces); the `.Interfaces` package keeps the base/contract namespace, matching the merged Collections and Repositories convention.

## Pool and bag construction

`PublisherFactory` and `PooledSubscriptionFactory` constructor-inject the accepted merged contracts rather than the absent V1 concrete factories:

- `HereticalSolutions.ObjectPools.IPoolCoreFactory` (the accepted rung-1 pool core factory) replaces the absent V1 `ConfigurableStackPoolFactory`. Each pool is built with `IPoolCoreFactory.Build<T>(new StackStorage<T>(8), policy, new AllocationContext<T>(default, allocationDelegate, null), NullSyncStrategy.Instance, logger)` and then populated with `INumericalResizable.Resize(8)`, preserving the V1 eager initial allocation.
- The V1 `AllocationDescriptor` pairs `{Rule = ADD_PREDEFINED_AMOUNT, Amount = N}` map to the accepted `PoolPolicy` (`AllocationAmount.Fixed(N)` initial population, `GrowthRule.Fixed(N)` growth, `EDrainResponse.EXPAND`), preserving the exact source amounts: **8 / 8** for both factories.
- `HereticalSolutions.Bags.Factories.INonAllocBagFactory` replaces the V1 concrete `NonAllocLinkedListBagFactory`; `BuildNonAllocLinkedListBag<T>()` is unchanged, and the factory is injected, never constructed, so the core package takes no Bags.NonAlloc edge (the `Delegates.DI` binder supplies the concrete `NonAllocBagFactory` as the registered `INonAllocBagFactory`).
- The pool-of-bags nesting is preserved: `PublisherFactory` builds `IPool<IBag<ISubscription…>>` snapshot-context pools whose allocation delegate constructs a bag through the injected bag factory.

The public publisher/subscription/broadcaster/pinger surface is unchanged; only internal pool/bag construction is retargeted.

## Behavior contracts

- `Publish` copies the current subscription set into a pooled bag snapshot, invokes handlers one by one, and returns the snapshot to the pool in `finally` even when a handler throws. Mutation during a publish therefore takes effect from the next pass only.
- A subscription is attached to at most one publisher at a time (`Active`); double-subscribe, subscribing to a second publisher while active, and detaching an inactive subscription return `false` without throwing. `UnsubscribeAll`, `Cleanup`, and `Dispose` deactivate subscriptions.
- Publishers, broadcasters, pingers, and subscriptions are **not thread-safe**; use one thread or your own lock. Concurrent wrappers are a separate, unmigrated satellite scope.
- Steady-state publish/subscribe/unsubscribe produces no GC allocations after warm-up; the subscriptions are stored in node-pooled bags and the snapshot contexts are pooled. Handler closures and delegates are the caller's responsibility.
- `PooledSubscriptionFactory` is explicit opt-in: instances are recycled on `Cleanup()`/`Dispose()` and must not be used afterwards. `SubscriptionFactory` allocates a fresh instance per build.
- `Cleanup`/`Dispose` cascade into the subscription bag and the pooled context bag; do not store items whose lifetime is managed elsewhere.

## DI composition

`HereticalSolutions.Delegates.DI` lands the deferred binder inside this module (covered by the existing `verify-delegates` step; no new workflow step) as an **owner-approved Option-A rework** (D-043), not a 1:1 landing. The source binder wired the accepted factories through V1 concretes absent from the product and registered four V1 `Delegates.NonAlloc.Factories` targets that no longer exist; those are dropped as superseded. The reworked `DelegatesBinder` (priority 10, module `Delegates`, `dependencies: [ObjectPoolsBinder]`) registers only the accepted surface: `RegisterInstance<ILoggerResolver>(new LoggerResolver(null, null, true))`, `RegisterSingleton<INonAllocBagFactory, NonAllocBagFactory>`, `RegisterFactory<IPublisherFactory>`, and `RegisterFactory<ISubscriptionFactory>`. The `IPoolCoreFactory` it resolves is owned by `ObjectPools.DI` (declared as a binder dependency, never re-registered); `PooledSubscriptionFactory` is not registered (no interface contract; Option B was not chosen). See `docs/migration/modules/delegates.md` for the full dropped/added disclosure.

## Deferred scope

- The `DelegatesV2.Async`/`.Async.Interfaces` and `DelegatesV2.Concurrent` satellites and their two test fixtures are separate satellite rungs; the contracts package ships no async or concurrent contracts of its own.
- The ten V1 `Delegates*` families remain parked legacy and are not imported (D-007).

## Verification

From the Framework repository root:

```bash
python3 eng/verify-module.py modules/Delegates
```

The verifier performs locked restore, both-TFM Release builds, NUnit tests (43 cases, including the authored `DelegatesBinderTests`), package/provenance inspection, and isolated interface-only, implementation, and DI consumers using only local packages. See `docs/migration/modules/delegates-verification.md` for actual results and `docs/migration/modules/delegates.md` for the approved migration scope. Unity/UPM, live CI, publication, and real-feed verification are not included.
