# Quick Start

## Current CI and publication workflow

Read the [Framework CI and publication quickstart](ci-publication-quickstart.md) for the current custom-image provisioning, absolute-path Woodpecker CLI commands, package publication, real-feed verification, and troubleshooting. It also explains why the custom image was chosen and why a blanket “no shared cache” rule was not an owner-approved requirement.

This document covers module/package consumption and local verification.

## Build and consume Math locally

Requirements: the .NET SDK selected by `global.json` (minimum `10.0.301`, `latestFeature`), Bash, and Python 3. For Unity 7+ CoreCLR package planning and dependency projection, see [Unity CoreCLR, NuGet, and UPM](unity-coreclr.md).

```sh
eng/verify-math.sh
eng/verify-logging-interfaces.sh
eng/verify-asynchronous.sh
eng/verify-di.sh
eng/verify-lifetime-management.sh
eng/verify-builders.sh
eng/verify-stateful.sh
eng/verify-dag.sh
eng/verify-random.sh
eng/verify-uuid-generation.sh
eng/verify-text-enrichers.sh
eng/verify-metadata.sh
eng/verify-blackboard.sh
eng/verify-bags.sh
python3 eng/verify-module.py modules/BidirectionalMaps
python3 eng/verify-module.py modules/MVVM
python3 eng/verify-module.py modules/SpacePartitioning
python3 eng/verify-module.py modules/Frustum
python3 eng/verify-module.py modules/Volumes
python3 eng/verify-module.py modules/Grid
python3 eng/verify-module.py modules/Culling
python3 eng/verify-module.py modules/Particles
python3 eng/verify-module.py modules/Networking.FileTransfer
python3 eng/verify-module.py modules/Readline
python3 eng/verify-module.py modules/ObjectPools.Interfaces
python3 eng/verify-module.py modules/Collections
python3 eng/verify-module.py modules/ObjectPools
python3 eng/verify-module.py modules/FloatingOrigin
python3 eng/verify-module.py modules/Synchronization
eng/verify-allocations.sh
eng/verify-logging.sh
```

These create 96 local `0.1.0-alpha.1` packages across Math, Logging.Interfaces, Logging core, DI, LifetimeManagement, Builders, Stateful, DAG, Random, UUID.Generation, TextEnrichers, Metadata, Blackboard, Bags, BidirectionalMaps, MVVM, SpacePartitioning, Frustum, Volumes, Grid, Culling, Particles, Networking.FileTransfer, Readline, FSM.Interfaces, ObjectPools.Interfaces, Collections, Collections.Concurrent, Collections.Unmanaged, ObjectPools, ObjectPools.DI, ObjectPools.Decorators, ObjectPools.Decorators.Adoption, ObjectPools.Decorators.Cleanup, Repositories, Repositories.DI, the four Repositories satellites (Async.Interfaces, Async, Concurrent, TypeExtensions), Delegates, Delegates.Interfaces, Delegates.Async.Interfaces, Delegates.Async, Delegates.Concurrent, Delegates.DI, FloatingOrigin, Asynchronous, and Allocations, with isolated .NET 8 consumers. None has a runtime third-party package dependency; all target `net10.0`. FSM.Interfaces is the 7-file BCL-only rung-1 FSM data model with zero first-party dependencies. SpacePartitioning includes attributed Bepu/Box2D source adaptations but no third-party library. First-party package dependencies are resolved from the local feed, including the Allocations.Async → Allocations.Async.Interfaces → Asynchronous → Logging.Interfaces chain and SpacePartitioning → SpacePartitioning.Interfaces. FloatingOrigin.DI → FloatingOrigin → FloatingOrigin.Interfaces is another explicit first-party chain; the DI adapter also references DI.Interfaces. Frustum → Frustum.Interfaces + SpacePartitioning.Interfaces preserves the public AABB contract without adding Math, DI, or SpacePartitioning implementation. Volumes.Interfaces → SpacePartitioning.Interfaces and Volumes → Volumes.Interfaces + SpacePartitioning.Interfaces + SpacePartitioning preserve both the public contracts and the actual LooseOctree dependency. Grid → Grid.Interfaces is the complete Grid closure; no SpacePartitioning, Persistence, or DI dependency is added. Culling.Interfaces → Frustum.Interfaces + SpacePartitioning.Interfaces + Volumes.Interfaces and Culling → those plus Culling.Interfaces + Frustum + SpacePartitioning keep the frustum/index implementation edges while dropping the unused source Volumes implementation edge. Particles → Particles.Interfaces is the complete Particles closure; the self-contained core adds no existing-module edge. Networking.FileTransfer.Interfaces has no dependency (its unused source Logging.Interfaces edge is dropped); Networking.FileTransfer → Networking.FileTransfer.Interfaces + Logging.Interfaces is its complete closure, with no DI or PersistenceV3 edge. Readline.Interfaces has no dependency; Readline → Readline.Interfaces is the complete container-agnostic core closure, and Readline.DI → Readline + Readline.Interfaces + DI.Interfaces is the optional `ICommandRegistry` singleton composition edge; no Logging/Math/Persistence/Unity dependency is added. ObjectPools.Interfaces → Allocations.Async.Interfaces + Allocations.Interfaces + Asynchronous + Logging.Interfaces + Metadata.Interfaces is the complete contracts-only closure at rung 1 (D-041). Collections.Interfaces → LifetimeManagement.Interfaces and Collections → Collections.Interfaces + Allocations + LifetimeManagement.Interfaces + Logging + ObjectPools + ObjectPools.Interfaces is the complete closure: the pooled-node B+ tree set/map and circular buffer consume the accepted `IPool<T>` contract with no V1 dependency, and at rung 3 the rewired `CollectionFactory` adds the ObjectPools/Allocations/Logging implementation edges; at rung 4 `HereticalSolutions.Collections.DI` → Collections + Collections.Interfaces + DI.Interfaces adds the `CollectionsBinder` inside the same module, and the satellite rung (D-045) adds `HereticalSolutions.Collections.Concurrent` → Collections.Interfaces + Logging and `HereticalSolutions.Collections.Unmanaged` → *no first-party dependency* (BCL only) inside the same module. ObjectPools → ObjectPools.Interfaces + Allocations + Allocations.Interfaces + Allocations.Async.Interfaces + Asynchronous + Builders + LifetimeManagement.Interfaces + Logging.Interfaces + Metadata.Interfaces is the complete rung-3 implementation closure: no Collections or decorator package is referenced, and at rung 5 `HereticalSolutions.ObjectPools.DI` → ObjectPools + ObjectPools.Interfaces + DI.Interfaces adds the `ObjectPoolsBinder` inside the same module (the two Metadata-backed lease builders remain deferred, D-041). The decorator rung (D-044) adds three dependency-clean packages inside the same module: `HereticalSolutions.ObjectPools.Decorators` → ObjectPools.Interfaces + Asynchronous + LifetimeManagement.Interfaces + Logging.Interfaces + Repositories.Interfaces (the `CompositePoolRouter` uses `IRepository<TKey,ILeasePool<T>>` through the merged contracts only); `HereticalSolutions.ObjectPools.Decorators.Adoption` → ObjectPools.Decorators + ObjectPools.Interfaces + Asynchronous + LifetimeManagement.Interfaces; and `HereticalSolutions.ObjectPools.Decorators.Cleanup` → ObjectPools.Decorators + ObjectPools + ObjectPools.Interfaces + Asynchronous + LifetimeManagement.Interfaces (the `Address`/`Timers`/`Variants` families and the Unity adapter remain deferred). Repositories.Interfaces → Collections.Interfaces + LifetimeManagement.Interfaces and Repositories → Repositories.Interfaces + Collections.Interfaces + LifetimeManagement.Interfaces + Stateful.Interfaces + Logging is the complete Wave C item 4 closure: the B+ tree backing consumes only the accepted Collections **contracts** (the injected factory is the `ICollectionFactory` interface, not the concrete `CollectionFactory`), so no Collections implementation, Allocations, ObjectPools, DI, or Persistence package is referenced (D-042); at the Repositories.DI rung `HereticalSolutions.Repositories.DI` → Repositories + Repositories.Interfaces + DI.Interfaces adds the `RepositoriesBinder` inside the same module, and the satellite rung adds `Repositories.Async.Interfaces` → LifetimeManagement.Interfaces, `Repositories.Async` → Async.Interfaces + Repositories.Interfaces + Repositories, `Repositories.Concurrent` → Repositories.Interfaces + Repositories + LifetimeManagement.Interfaces, and `Repositories.TypeExtensions` → Repositories.Interfaces inside the same module (the `.Persistence` seam and any satellite-DI rung remain deferred). Delegates.Interfaces → Bags.Interfaces + LifetimeManagement.Interfaces and Delegates → Delegates.Interfaces + Bags.Interfaces + ObjectPools.Interfaces + ObjectPools + Allocations + Logging + LifetimeManagement.Interfaces is the complete Wave C item 5 closure (D-043): the contracts package needs `Bags.Interfaces` because `ISubscribable*.AllSubscriptions` expose `LinkedListEnumerable<T>`, the implementation package injects the accepted `IPoolCoreFactory`/`INonAllocBagFactory` and carries **no** `Bags.NonAlloc` edge (the `Delegates.DI` binder supplies the concrete bag factory), and the V1 pool/bag/descriptor types are gone. The `Delegates.DI` binder lands inside the same module as an owner-approved Option-A rework: it registers only the accepted surface (null-root logger resolver, `INonAllocBagFactory`/`NonAllocBagFactory` singleton, publisher/subscription factories) over the `ObjectPools.DI`-owned `IPoolCoreFactory`, so `Delegates.DI → Delegates + Delegates.Interfaces + Bags.NonAlloc + Bags.Interfaces + ObjectPools.Interfaces + ObjectPools.DI + DI.Interfaces + Logging + Logging.Interfaces` is its complete closure (no V1 concrete wiring, no V1 `Delegates.NonAlloc.Factories` target, and `PooledSubscriptionFactory` not registered). `Delegates.Async.Interfaces → Delegates.Interfaces + Asynchronous + LifetimeManagement.Interfaces` is the contracts satellite's complete closure (owner Option C; resolved closure exactly 6 packages, since `Bags.Interfaces` is transitive via `Delegates.Interfaces` and `Logging.Interfaces` via `Asynchronous`); it extends the merged public core contracts and references no implementation, pool, or decorator. `Delegates.Async → Delegates.Async.Interfaces + Delegates.Interfaces + Delegates + Bags.Interfaces + ObjectPools.Interfaces + ObjectPools + Allocations + Logging + LifetimeManagement.Interfaces + Asynchronous` (resolved closure 16 packages) and `Delegates.Concurrent → Delegates.Interfaces + Delegates + Bags.Interfaces + ObjectPools.Interfaces + ObjectPools + Allocations + Logging + LifetimeManagement.Interfaces` (resolved closure 15 packages) are the implementation satellites' complete closures; each takes a within-module one-directional edge to the core impl `Delegates` for the now-public/protected lifecycle handshake (`ISubscriptionLifecycle` public, `SubscriptionBase` ctor protected — owner Option B; no `InternalsVisibleTo`) and references no decorator/V1/DI. `.Async` uses `NullSyncStrategy.Instance`; `.Concurrent` uses `new LockSyncStrategy()`.

For an application that should consume the local package, add a NuGet source pointing to the repository's `artifacts/packages/` directory and reference `HereticalSolutions.Math` version `0.1.0-alpha.1`. See the [Math README](../modules/Math/README.md) for its small API example. This is a local development flow, not a published-package claim.

## GitHub Packages consumer flow

The previous 41-package train has a documented GitHub Packages publication/consumer flow. SpacePartitioning, FloatingOrigin, Frustum, Volumes, Grid, Culling, Particles, Networking.FileTransfer, Readline, FSM.Interfaces, ObjectPools.Interfaces, Collections, Collections.Concurrent, Collections.Unmanaged, ObjectPools, and Collections.DI packages added after that milestone remain local-only until separately approved publication. Private GitHub Packages consumption uses `https://nuget.pkg.github.com/Heretical-Solutions/index.json` and a `read:packages` credential supplied through the user's NuGet credential mechanism, never embedded in a project file or URL. Existing consumer scripts cover only their documented package set and do not prove availability of new module packages before publication.

Do not use the Unity source repository's ignored standalone shadow projects as a substitute for a Framework package reference.

## Future Unity consumer flow

Math.Unity is not in this import. Its later scope will document:

- the UPM distribution mechanism and supported Unity editor;
- the required versioned Math NuGet package and pinned NuGetForUnity bootstrap;
- serialized-data/GUID compatibility;
- Unity conversion tests and a clean UPM consumer.

A NuGet core package and its Unity adapter are independently versioned outputs even when they belong to the same module folder.
