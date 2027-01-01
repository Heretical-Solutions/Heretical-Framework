# Packaging

## Canonical SemVer & changelog rules (current per-package publish workflow)

Current `publish` workflows (`publish-framework` on public `Heretical-Framework`) execute
`eng/publish-changed-packages.sh`, which uses the shared Python engine in `eng/per_package_publish.py`:

- **SemVer core**: `Major.Minor.Patch`. Default bump level is **patch** (`patch+1`); `--minor` bumps minor
  and sets patch to 0; `--major` bumps major and sets minor & patch to 0. Flags are mutually exclusive.
  Legacy `0.1.0-alpha.1.1.1` strings in feed listings are read for ranking only and normalized to clean SemVer on bump.
- **Suffix**: pre-release labels pass exclusively via `--suffix LABEL` (e.g. `--suffix alpha`); no suffix argument produces
  the plain numeric core (`0.2.0`). Dots and `+` inside `--suffix` are rejected. CLI flags win over default level;
  environment arguments are available via `PUBLISH_BUMP` (`patch`/`minor`/`major`), `PUBLISH_SUFFIX`, `PUBLISH_PACKAGES`,
  `PUBLISH_ARGS` (tokenized via Python `shlex`, never executed by a shell), and `PUBLISH_DRY_RUN=1`.
- **Changelogs**: published inside each `.nupkg`'s NuSpec `<releaseNotes>` field AND archived into
  `packaging/changelogs/<PackageId>/<Version>.md` with master list `packaging/changelogs/CHANGELOG.md`. Each changelog is
  computed from the package `<Description>` XML element diff between baseline and target, plus non-bookkeeping commits
  and in-scope file diffs. No package uploads if any selected package fails pack or inspection.
- **Exact versions and dependencies**: intra-repo `<Version>` is set on the project element itself (never `-p:Version`),
  so ProjectReference nuspec dependencies reflect actual referenced package versions; packages upload in topological
  `ProjectReference` order. Only manifest-published intra-repo IDs appear as local tar aligned dependencies.
- **Safety and credentials**: `--confirm-publish` requires clean working tree and allowed branch (`master` by default);
  dry run never touches tracked project/state files. NuGet pushes pass `--configfile` private credentials (`--api-key`
  never receives tokens, `$HOME/.nuget` is not overwritten). Bookkeeping commits land in an `automation/...` PR branch
  when `--bookkeeping-branch` option or CI enables it (never direct force-pushes to `master` or automatic tag push).
- **Public promotion**: promoting Dev → public preserves public package `<Version>` values on public csprojs, preserves
  `packaging/feed-state.json` (public commit baseline SHAs, pruned to new manifest package set) and
  `packaging/changelogs/`, and leaves `docs/api` and `.woodpecker/` intact. It never resets public versions to Dev's
  coordinated base text.

Common commands:
```sh
eng/publish-changed-packages.sh --dry-run                           # plan + draft changelogs (no uploads, no tracked edits)
eng/publish-changed-packages.sh --dry-run --minor --suffix alpha
eng/publish-changed-packages.sh --confirm-publish --major
eng/publish-changed-packages.sh --confirm-publish --package Namespace.PackageA --version 2.4.0 --suffix beta
```

> Note on historical sections: older paragraphs in this document describe earlier coordinated-train milestones
> (`RELEASE_VERSION` with coordinated `eng/publish-github-packages.sh` and fixed `0.1.0-alpha.1` package counts). The
> sections above and packaging/changelog behaviour from `eng/publish-changed-packages.sh` govern the current CI workflows.


## Outputs

- Engine-independent contracts and implementations: NuGet packages.
- Optional formats, serializers, backends, DI containers, and native bindings: separate NuGet packages where their dependencies differ.
- Unity behaviours, editor integration, serialization, and engine adapters: separate source-based UPM packages.
- Tests and samples: not runtime dependencies of the corresponding core package.

A module can own several package outputs without becoming a separate repository.

## Project/package boundaries

- One `.csproj` produces one library/package. Use `modules/<Module>/src/<Package>/` and `modules/<Module>/tests/`.
- Put contracts in a separate package when consumers need to depend on them without the implementation. Use the `.Interfaces` suffix for those packages, never `.Abstractions` or `.Contracts`. Source `.Interfaces` and implementation folders must remain separate target projects/packages, including `.Async.Interfaces` and `.Async`; do not merge them merely because their dependencies appear similar. Do not create a project for every incidental folder. Coherent `<Domain>.Helpers` modules are the explicit exception for reusable domain primitives: their own project, locks, package, tests, CI, provenance, and consumer are valid and preferred over duplicated helpers. See [helper modules](helper-modules.md).
- Package IDs should use the established `HereticalSolutions.*` source identity; final IDs are recorded in each module dossier before creation.
- Remove generation suffixes (`V2`, `V3`, etc.) from target package/assembly/namespace/public-type identifiers during migration. Source `DIV2` maps to target `DI`. Original source names remain only in source provenance and historical records.
- Use project references within the repository; generated NuGet dependencies must point to the corresponding package versions, not local DLLs.

## Unity/UPM relationship

NuGet packages contain no `.meta` or asmdef files. UPM packages contain Unity source/asmdefs and retain relevant `.meta` GUIDs. Legacy Unity consumers use NuGetForUnity with registered packages under `Assets/Plugins/NuGet/Packages/<id>.<version>/` and `manuallyInstalled="true"`. New Unity 7+ CoreCLR consumers use the [build-time UPM dependency projection](unity-coreclr.md): exact local nupkgs become linked content-only UPM packages with explicit TFM/RID/hashes, licenses, and deterministic metadata. Generated packages stay under ignored artifacts; no UPM `dependencies` entry can directly resolve a NuGet package.

## Native and tracked binaries

Prefer pinned NuGet/native packages with `runtimes/<rid>/native/` assets or a pinned, hash-verified fetch script. Never copy binaries manually from a developer machine. If a binary must be committed, follow the workspace `lib/<dependency>/<version>/manifest.json` requirements: exact source revision, toolchain, configuration, TFM/RID, hashes, licenses, and synchronization command. SpacePartitioning's BepuPhysics/Box2D adaptations are first-party managed source with attribution; no third-party binary or native library is included.

## GitHub Packages

- Registry: `https://nuget.pkg.github.com/Heretical-Solutions/index.json`.
- `RepositoryUrl` identifies `https://github.com/Heretical-Solutions/Heretical-Framework`; CI-produced packages identify their exact `RepositoryCommit`.
- Use SemVer for packages. Migration source versions (`V2`, `V3`) are not package release versions; the first package release version is a separate decision.
- Package publication remains a separately approved manual operation, not a build/merge side effect. ADR-0003 automatic publication is postponed.
- Validate contents, dependencies, license/notice files, symbols policy, and a clean consumer before publication.

## Dependency and release versions

See [Package versioning, dependencies, visibility, and retention](package-versioning.md) for exact/minimum/floating dependency constraints, coordinated SemVer bumps, public/private visibility, and manual obsolete-version review. A plain `PackageReference` version is a minimum inclusive constraint, not an exact-only constraint; use `[version]` for exact-only matching. Current first-party versions are coordinated by `eng/set-release-version.py`; no automatic latest-version or automatic deletion policy is enabled.

## Current state

`packaging/release-manifest.json` is authoritative: **117 projects at `0.1.0-alpha.1`**. Every package targets `net10.0` and contains its assembly/XML, MIT license, and module README. Runtime dependencies are first-party only.

SpacePartitioning adds:

| Package | Dependencies | Additional packaged evidence |
|---|---|---|
| `HereticalSolutions.SpacePartitioning.Interfaces` | None | Contract DLL/XML; no implementation-only physics notices |
| `HereticalSolutions.SpacePartitioning` | SpacePartitioning.Interfaces `0.1.0-alpha.1` | `THIRD_PARTY_NOTICES.md`, exact `licenses/BepuPhysics2-LICENSE.txt`, exact `licenses/Box2D-LICENSE.txt` |

FloatingOrigin adds:

| Package | Dependencies | Verification |
|---|---|---|
| `HereticalSolutions.FloatingOrigin.Interfaces` | None | Interface-only consumer |
| `HereticalSolutions.FloatingOrigin` | FloatingOrigin.Interfaces `0.1.0-alpha.1` | Core rebase/round-trip consumer |
| `HereticalSolutions.FloatingOrigin.DI` | FloatingOrigin, FloatingOrigin.Interfaces, DI.Interfaces `0.1.0-alpha.1` | Shared-instance binder consumer |

Frustum adds:

| Package | Dependencies | Verification |
|---|---|---|
| `HereticalSolutions.Frustum.Interfaces` | None | Interface-only consumer |
| `HereticalSolutions.Frustum` | Frustum.Interfaces and SpacePartitioning.Interfaces `0.1.0-alpha.1` | Extraction/classification/closest-point implementation consumer |

Volumes adds:

| Package | Dependencies | Verification |
|---|---|---|
| `HereticalSolutions.Volumes.Interfaces` | SpacePartitioning.Interfaces `0.1.0-alpha.1` | Contracts/payload/sample interface-only consumer |
| `HereticalSolutions.Volumes` | Volumes.Interfaces, SpacePartitioning.Interfaces, and SpacePartitioning `0.1.0-alpha.1` | Shape/registry/query implementation consumer |

Grid adds:

| Package | Dependencies | Verification |
|---|---|---|
| `HereticalSolutions.Grid.Interfaces` | None | Contracts/placement/permission interface-only consumer |
| `HereticalSolutions.Grid` | Grid.Interfaces `0.1.0-alpha.1` | Map/topology/occupancy implementation consumer |

Culling adds:

| Package | Dependencies | Verification |
|---|---|---|
| `HereticalSolutions.Culling.Interfaces` | Frustum.Interfaces, SpacePartitioning.Interfaces, and Volumes.Interfaces `0.1.0-alpha.1` | Contracts/view/culler/group interface-only consumer |
| `HereticalSolutions.Culling` | Culling.Interfaces, Frustum.Interfaces, Frustum, SpacePartitioning.Interfaces, SpacePartitioning, and Volumes.Interfaces `0.1.0-alpha.1` | Culler/filter-chain/group implementation consumer |

The two Culling packages are locally verified on `modules/Culling` but are not published by this PR. The core package drops the unused source Volumes implementation edge because the implementation consumes only `IVolume`/`EVolumeClassification`. `eng/release-manifest.py --verify`, `python3 eng/verify-module.py modules/Culling`, and full release preflight validate the current manifest and package contents. Generated packages remain ignored under `artifacts/`.

Particles adds:

| Package | Dependencies | Verification |
|---|---|---|
| `HereticalSolutions.Particles.Interfaces` | None | Contracts/settings/curves interface-only consumer |
| `HereticalSolutions.Particles` | Particles.Interfaces `0.1.0-alpha.1` | Emitter/pooling/updaters/render-expansion implementation consumer |

The two Particles packages are locally verified on `modules/Particles` but are not published by this PR. The core is self-contained (no existing-module edge) and uses unsafe/`Marshal` unmanaged pooling with BCL-only dependencies. `eng/release-manifest.py --verify`, `python3 eng/verify-module.py modules/Particles`, and full release preflight validate the current manifest and package contents. Generated packages remain ignored under `artifacts/`.

Networking.FileTransfer adds:

| Package | Dependencies (all `0.1.0-alpha.1`) | Consumer |
|---|---|---|
| `HereticalSolutions.Networking.FileTransfer.Interfaces` | None | Contracts/DTOs/serializer-seam interface-only consumer |
| `HereticalSolutions.Networking.FileTransfer` | Networking.FileTransfer.Interfaces and Logging.Interfaces | Client/runner/checkpoint/checksum implementation consumer |

The two Networking.FileTransfer packages are locally verified on `modules/Networking.FileTransfer` but are not published by this PR. The Interfaces package drops the unused source `Logging.Interfaces` edge; the core keeps the hand-rolled checkpoint JSON codec behind `ICheckpointSerializer` as the documented interim with no PersistenceV3 dependency (D-039). `eng/release-manifest.py --verify`, `python3 eng/verify-module.py modules/Networking.FileTransfer`, and full release preflight validate the current manifest and package contents. Generated packages remain ignored under `artifacts/`.

Readline adds:

| Package | Dependencies (all `0.1.0-alpha.1`) | Consumer |
|---|---|---|
| `HereticalSolutions.Readline.Interfaces` | None | Contracts plus all public payload types; interface-only consumer |
| `HereticalSolutions.Readline` | Readline.Interfaces | Console/tokenizer/registry/history/line-editor implementation consumer |
| `HereticalSolutions.Readline.DI` | Readline, Readline.Interfaces, and DI.Interfaces | `ICommandRegistry` singleton-binding DI consumer |

ObjectPools.Interfaces adds one contracts-only package:

| Package | Dependencies (all `0.1.0-alpha.1`) | Consumer |
|---|---|---|
| `HereticalSolutions.ObjectPools.Interfaces` | Allocations.Async.Interfaces, Allocations.Interfaces, Asynchronous, Logging.Interfaces, and Metadata.Interfaces | Pool contracts/policy model; interface-only consumer (no pool implementation package) |

Collections adds three packages (rungs 2–4 of the D-041 ladder):

| Package | Dependencies (all `0.1.0-alpha.1`) | Consumer |
|---|---|---|
| `HereticalSolutions.Collections.Interfaces` | LifetimeManagement.Interfaces | B+ tree/map contracts, pooled node types, and circular-buffer contract; interface-only consumer |
| `HereticalSolutions.Collections` | Collections.Interfaces, Allocations, LifetimeManagement.Interfaces, Logging, ObjectPools, and ObjectPools.Interfaces | B+ tree set/map and circular buffer; implementation consumer |
| `HereticalSolutions.Collections.DI` | Collections, Collections.Interfaces, and DI.Interfaces | `ICollectionFactory` singleton-binding DI consumer |

Rungs 2–4 of the D-041 ladder are locally verified on `modules/Collections` but are not published by this PR; the rung-3 `CollectionFactory` and the rung-4 `CollectionsBinder` are landed inside the module (the existing `verify-collections` step covers all three packages; no new workflow step), and the `Concurrent`/`Unmanaged` satellites remain deferred. `eng/release-manifest.py --verify`, `python3 eng/verify-module.py modules/Collections`, and full release preflight validate the current manifest and package contents. Generated packages remain ignored under `artifacts/`.

ObjectPools adds two packages (rungs 3 and 5 of the D-041 ladder):

| Package | Dependencies (all `0.1.0-alpha.1`) | Consumer |
|---|---|---|
| `HereticalSolutions.ObjectPools` | ObjectPools.Interfaces, Allocations, Allocations.Interfaces, Allocations.Async.Interfaces, Asynchronous, Builders, LifetimeManagement.Interfaces, Logging.Interfaces, Metadata.Interfaces, and Metadata | Sync/async pool cores, storage/sync strategies, policy engine, factories, core and lease builders, and lease runtime; implementation consumer (11-package closure). The `Metadata` impl edge was added by the lease-builder rung (D-057), which lands `LeaseObjectPoolBuilder`/`LeasePoolBuilderContext` for the `MetadataBuilder` they use. |
| `HereticalSolutions.ObjectPools.DI` | ObjectPools, ObjectPools.Interfaces, and DI.Interfaces | `IPoolCoreFactory`/`IPoolStorageFactory`/`IPoolLeaseFactory` binder DI consumer |
| `HereticalSolutions.ObjectPools.Decorators` | Asynchronous, LifetimeManagement.Interfaces, Logging.Interfaces, ObjectPools.Interfaces, and Repositories.Interfaces | Decorator bases (`ADecoratorPool`/`ADecoratorLeasePool`/async bases) and `CompositePoolRouter`; base-decorators consumer (10-package closure) |
| `HereticalSolutions.ObjectPools.Decorators.Adoption` | Asynchronous, LifetimeManagement.Interfaces, ObjectPools, ObjectPools.Decorators, and ObjectPools.Interfaces | The two adoption lease-pool decorators and their factory, plus the `AdoptionDecoratorPoolBuilder.DecoratedWithAdoption<T>` lease-builder extension; Adoption consumer (15-package closure). The `ObjectPools` impl edge was added by the decorator-builders rung (D-058). |
| `HereticalSolutions.ObjectPools.Decorators.Cleanup` | Asynchronous, LifetimeManagement.Interfaces, ObjectPools, ObjectPools.Decorators, and ObjectPools.Interfaces | The cleanup decorators, their factory, and the `ObjectPoolBuilder<T>` sync extensions plus the `LeaseObjectPoolBuilder<T>` lease extensions; Cleanup consumer (15-package closure) |
| `HereticalSolutions.ObjectPools.Decorators.Timers` | Delegates.Interfaces, LifetimeManagement.Interfaces, Logging.Interfaces, ObjectPools, ObjectPools.Decorators, ObjectPools.Interfaces, Synchronization.Time.TimerManagers.Interfaces, and Synchronization.Time.Timers.Interfaces | The timer lease-pool decorator, its factory, and the `TimerDecoratorPoolBuilder.DecoratedWithTimers<T>` lease-builder extension; Timers consumer (21-package closure). The `ObjectPools` impl edge was added by the decorator-builders rung (D-058). |
| `HereticalSolutions.ObjectPools.Decorators.Variants` | LifetimeManagement.Interfaces, Logging.Interfaces, ObjectPools, ObjectPools.Decorators, ObjectPools.Interfaces, Random.Interfaces, and Repositories.Interfaces | The weighted-random variant router (`VariantDecoratorLeasePool<T> : CompositePoolRouter<int,T>`), the `IContainsVariant`/`VariantMetadata` marker pair, the `VariantArgument` pop argument, the `VariantContainer<T>` weighted entry, its factory, and the `VariantDecoratorPoolBuilder.DecoratedWithVariants<…>` lease-builder extension; Variants consumer (16-package closure). `Metadata.Interfaces` is transitive via `ObjectPools.Interfaces`. Landed by the Variants decorator rung (D-062). |
| `HereticalSolutions.ObjectPools.Decorators.Address` | Logging.Interfaces, ObjectPools, ObjectPools.Decorators, ObjectPools.Interfaces, Repositories.Interfaces, UUID.Generation.Interfaces, and UUID.Mapping.Interfaces | The address/UUID router (`AddressDecoratorLeasePool<TUUID,T> : CompositePoolRouter<TUUID,T>`), the `IContainsAddress`/`AddressMetadata` marker pair, the `AddressArgument` pop argument, its factory, and the `AddressDecoratorPoolBuilder.DecoratedWithAddresses<…>` lease-builder extension; Address consumer (17-package closure). The two UUID edges are interface-only (`UUID.Mapping.Interfaces`/`UUID.Generation.Interfaces`); `LifetimeManagement.Interfaces`/`Asynchronous`/`Metadata` are transitive. Landed by the Address decorator rung (D-070). |

Rungs 3 and 5 of the D-041 ladder are locally verified on `modules/ObjectPools` but are not published by this PR; the rung-5 `ObjectPoolsBinder` is landed inside the module (the existing `verify-objectpools` step covers all packages; no new workflow step), its V1 `ConfigurableStackPoolFactory` registration is dropped per D-007, the two Metadata-backed lease builders are landed as two more files in the implementation package by the lease-builder rung (D-057; declared deps 9→10; no new package), and the decorator-builders rung (D-058) lands the three thin lease-decorator builders (Adoption declared deps 4→5 and Timers 7→8, both +`HereticalSolutions.ObjectPools`; Cleanup unchanged at 5; no new package). The Variants decorator rung (D-062) then lands `HereticalSolutions.ObjectPools.Decorators.Variants` as a NEW fifth decorator package inside the same module (existing `verify-objectpools` step; no new workflow step; 7 declared deps; `verify-objectpools` gains `depends_on: verify-random`), taking the manifest 104→105. The Address decorator rung (D-070) then lands `HereticalSolutions.ObjectPools.Decorators.Address` as a NEW sixth decorator package inside the same module (existing `verify-objectpools` step; no new workflow step; 7 declared deps; `verify-objectpools` gains `depends_on: verify-uuid-mapping` + `verify-uuid-generation`), taking the manifest 114→115. `eng/release-manifest.py --verify`, `python3 eng/verify-module.py modules/ObjectPools`, and full release preflight validate the current manifest and package contents. Generated packages remain ignored under `artifacts/`.

Repositories adds seven packages (Wave C item 4, D-042, including the DI rung and the four satellites):

| Package | Dependencies (all `0.1.0-alpha.1`) | Consumer |
|---|---|---|
| `HereticalSolutions.Repositories.Interfaces` | Collections.Interfaces and LifetimeManagement.Interfaces | Repository, instance-repository, and factory contracts; exact 3-package interface-only consumer with no implementation package |
| `HereticalSolutions.Repositories` | Repositories.Interfaces, Collections.Interfaces, LifetimeManagement.Interfaces, Stateful.Interfaces, and Logging | Dictionary and B+ tree repositories, the instance registry, both factories, and (D-067) the one-to-one map `DictionaryOneToOneMap<TValue1,TValue2>` + its `OneToOneMapFactory` (the factory's unread `CollectionFactory` seam dropped; no new package/edge); exact 7-package implementation consumer |
| `HereticalSolutions.Repositories.DI` | Repositories, Repositories.Interfaces, and DI.Interfaces | Optional `RepositoriesBinder` registering `RepositoryFactory`/`IRepositoryFactory` via factory (null resolver, hosts override); exact 9-package DI consumer, covered by the existing `verify-repositories` step (no new step) |
| `HereticalSolutions.Repositories.Async.Interfaces` | LifetimeManagement.Interfaces | Async repository/instance/factory contracts, self-contained (no core reference); exact 2-package interface-only consumer |
| `HereticalSolutions.Repositories.Async` | Async.Interfaces, Repositories.Interfaces, and Repositories | Async adapters whose factories constructor-inject the concrete core `RepositoryFactory`/`BPlusTreeRepositoryFactory`; exact 9-package consumer |
| `HereticalSolutions.Repositories.Concurrent` | Repositories.Interfaces, Repositories, and LifetimeManagement.Interfaces | Concurrent adapters implementing the `IConcurrentRepositoryFactory` contract (base `.Factories` namespace); exact 8-package consumer |
| `HereticalSolutions.Repositories.TypeExtensions` | Repositories.Interfaces | Extension methods over `IReadOnlyRepository<Type,TValue>`; exact 4-package consumer |

Repositories is locally verified on `modules/Repositories` but is not published by this PR; the mandated V1 Collections/BPlusTree dependency is replaced by the accepted merged Collections contracts with the injected factory retargeted to the `ICollectionFactory` interface, so the implementation package carries no Collections-implementation edge; the deferred DI binder now lands as `HereticalSolutions.Repositories.DI` inside the same module, and the four satellites (Async.Interfaces/Async/Concurrent/TypeExtensions) land as packages inside it (all covered by the existing `verify-repositories` step, no new step), while `.Persistence` (since landed as its own NEW module `modules/Repositories.Persistence`, D-063) and any satellite-DI rung remain deferred. The D-067 one-to-one-map implementation + factory then land into the already-merged `HereticalSolutions.Repositories` package (no new package/step/edge; the factory's unread V1-concrete `CollectionFactory` seam dropped), taking the module to 127 executed tests and closing the D-066 deferral. The D-061 module-boundary promotion moves `HereticalSolutions.Repositories.Interfaces` to its own module folder `modules/Repositories.Interfaces` (six packages remain here), verified by the NEW `verify-repositories-interfaces` step (`python3 eng/verify-module.py modules/Repositories.Interfaces`). `eng/release-manifest.py --verify`, `python3 eng/verify-module.py modules/Repositories`, and full release preflight validate the current manifest and package contents. Generated packages remain ignored under `artifacts/`.

Repositories `.Persistence` (D-063) adds one package, `HereticalSolutions.Repositories.Persistence` (`net10.0`, `0.1.0-alpha.1`), holding the `RepositoryVisitor<TKey, TValue>` engine-free persistence visitor over the merged Repositories/Persistence/Logging contracts, with the `GenerateVariantsAttribute` marker preserved as a build-time annotation (no generated partials ship). It declares five first-party dependencies (Repositories, Repositories.Interfaces, Persistence.Interfaces, Persistence.Codegen.Interfaces, Logging.Interfaces) and an exact 12-package consumer. It is its own NEW module folder `modules/Repositories.Persistence` rather than a package inside `modules/Repositories` because `verify-persistence` already depends on `verify-repositories` (the Persistence implementation consumes the Repositories implementation), so co-locating would close a workflow cycle; it rides a NEW `verify-repositories-persistence` step and no other step changes. Locally verified and not published by this PR, with 11 authored tests. `eng/release-manifest.py --verify` (106 packages), `python3 eng/verify-module.py modules/Repositories.Persistence`, and full release preflight validate the current manifest and package contents. Generated packages remain ignored under `artifacts/`.

Delegates adds six packages (Wave C item 5, D-043):

| Package | Dependencies (all `0.1.0-alpha.1`) | Consumer |
|---|---|---|
| `HereticalSolutions.Delegates.Interfaces` | Bags.Interfaces and LifetimeManagement.Interfaces | Publisher/broadcaster/pinger, subscribable, subscription, invokable, and factory contracts; exact 3-package interface-only consumer with no implementation package. The Bags.Interfaces edge is required by the public `ISubscribable*.AllSubscriptions` (`LinkedListEnumerable<T>`, D-031); the implementation, DI, Unity, and Bags-implementation packages are not referenced. |
| `HereticalSolutions.Delegates` | Delegates.Interfaces, Bags.Interfaces, ObjectPools.Interfaces, ObjectPools, Allocations, and Logging (plus LifetimeManagement.Interfaces) | Non-allocating `Pinger`, the three broadcasters, the four subscription types, and the publisher/plain/pooled subscription factories; exact 14-package implementation consumer. The factories inject the accepted `IPoolCoreFactory` and `INonAllocBagFactory`, so there is **no** Bags.NonAlloc edge in this package. |
| `HereticalSolutions.Delegates.DI` | Delegates, Delegates.Interfaces, Bags.NonAlloc, Bags.Interfaces, ObjectPools.Interfaces, ObjectPools.DI, DI.Interfaces, Logging, and Logging.Interfaces | Optional `DelegatesBinder`; exact 18-package DI consumer. Registers only the accepted surface (null-root logger resolver instance, `INonAllocBagFactory`/`NonAllocBagFactory` singleton, and the publisher/subscription factories) with `dependencies:[ObjectPoolsBinder]`, so `IPoolCoreFactory` comes from `ObjectPools.DI`; no V1 concrete pool/bag wiring and no V1 `Delegates.NonAlloc.Factories` target is registered. |
| `HereticalSolutions.Delegates.Async.Interfaces` | Delegates.Interfaces, Asynchronous, and LifetimeManagement.Interfaces | Async publisher/broadcaster/pinger, subscribable, subscription, invokable, and async factory contracts; exact 6-package interface-only consumer with no async implementation package. The contracts extend the merged public core `ISubscribable`/`ISubscription` contracts and reference no core-impl, internal, implementation, pool, or decorator type; an authored 11-case contract-test fixture verifies the surface. |
| `HereticalSolutions.Delegates.Async` | Delegates.Async.Interfaces, Delegates.Interfaces, Delegates, Bags.Interfaces, ObjectPools.Interfaces, ObjectPools, Allocations, Logging, and LifetimeManagement.Interfaces (plus Asynchronous) | Awaited `AsyncPinger`, the three async broadcasters, the four async subscriptions, and the async publisher/plain/pooled subscription factories; exact 16-package async consumer. Injects the accepted `IPoolCoreFactory`/`INonAllocBagFactory` with `NullSyncStrategy`; no Bags.NonAlloc, decorator, or DI edge. The package takes a within-module one-directional edge to `Delegates` for the owner Option-B public/protected lifecycle handshake. |
| `HereticalSolutions.Delegates.Concurrent` | Delegates.Interfaces, Delegates, Bags.Interfaces, ObjectPools.Interfaces, ObjectPools, Allocations, Logging, and LifetimeManagement.Interfaces | Thread-safe `ConcurrentPinger`, the three concurrent broadcasters, the four concurrent subscriptions (plus the inline `internal` contracts), and the concurrent publisher/plain/pooled subscription factories; exact 15-package concurrent consumer. Injects the accepted `IPoolCoreFactory`/`INonAllocBagFactory` with `new LockSyncStrategy()` (the V1 `ConcurrentDecoratorPool` replacement); no Bags.NonAlloc, decorator, or DI edge. The package takes a within-module one-directional edge to `Delegates` for the owner Option-B handshake. |

Delegates is locally verified on `modules/Delegates` but is not published by this PR; the mandated rework replaces the absent V1 `ConfigurableStackPoolFactory` with the injected `IPoolCoreFactory` (stack storage, accepted `PoolPolicy`/`AllocationAmount`/`GrowthRule` with the exact source 8/8 amounts, and eager `Resize(8)`), replaces the V1 concrete `NonAllocLinkedListBagFactory` with the injected `INonAllocBagFactory`, and preserves the pool-of-bags snapshot nesting and the public delegate API. D-048 adds the `SubscriptionExtensions` convenience surface to the impl package only (two synchronous arities over the erased `ISubscribable` base; ordinary unpooled subscriptions; no interface widening) — because the concrete subscription constructors are `internal`, a consumer of this surface needs `HereticalSolutions.Delegates` (impl) in its closure, not `.Interfaces` alone; no new package and no dependency-edge change result. The `Delegates.DI` binder lands inside the same module as an owner-approved Option-A rework (dedicated 18-package DI consumer with a dispatch-proxy binder check), and the `Delegates.Async.Interfaces` contracts satellite (owner Option C) lands as a fourth package (22 contracts normalized to the base `HereticalSolutions.Delegates.Async` namespace, extending the merged public core contracts, with an authored contract-test fixture and a 6-package interface-only consumer); the `.Async` and `.Concurrent` IMPLEMENTATION satellites land as the fifth and sixth packages after the owner resolved the core-impl internal handshake with **Option B** (the merged core impl promotes `ISubscriptionLifecycle` to public and `SubscriptionBase`'s ctor to protected — the only core changes; no `InternalsVisibleTo`), with the V1 `ConcurrentDecoratorPool` replaced by the accepted `LockSyncStrategy` (16- and 15-package consumers); all V1 `Delegates*` families are excluded (D-007). `python3 eng/verify-module.py modules/Delegates`, `eng/release-manifest.py --verify`, and the existing `verify-delegates` step validate the current manifest (99 packages, 36 steps) and package contents; the Collections satellite rung (D-045, owner Option A) logs `HereticalSolutions.Collections.Concurrent` and `HereticalSolutions.Collections.Unmanaged` inside the same module, covered by the existing `verify-collections` step (no new step). Generated packages remain ignored under `artifacts/`.

Synchronization adds eight packages (Wave C item 6, rungs 1-3 of the D-046 corrected root-first ladder). Rung 1 adds two contracts-only packages:

| Package | Dependencies (all `0.1.0-alpha.1`) | Consumer |
|---|---|---|
| `HereticalSolutions.Synchronization.Interfaces` | Delegates.Interfaces | Root contracts `ISynchronizable`, `ISynchronizableWithDelta<TDelta>`, `ISynchronizationProvider`, `ISynchronizationWithDeltaProvider<TDelta>`, `ISynchronizationSubscriber`; exact 4-package interface-only consumer with no implementation package. `ISynchronizationSubscriber.SynchronizationSubscription` is the accepted `ISubscription`. |
| `HereticalSolutions.Synchronization.Time.Timers.Interfaces` | Synchronization.Interfaces and Delegates.Interfaces | Timer contracts `ETimerState`, `IDateTimeProvider`, `ITimer`, `IValueTimer<TValue>`, `IFloatTimer`, `ITickTimer`, `IWallClockTimer`, `ITimerValueMath<TValue>`; exact 5-package interface-only consumer with no implementation package. The seven `ITimer.On*` events are the accepted `ISubscribableSingleArg<ITimer>`. |

Rung 2 adds the Timers implementation and its plain state snapshots:

| Package | Dependencies (all `0.1.0-alpha.1`) | Consumer |
|---|---|---|
| `HereticalSolutions.Synchronization.Time.Timers` | Synchronization.Time.Timers.Interfaces, Synchronization.Interfaces, Synchronization.Time.Timers.Persistence, Delegates.Interfaces, LifetimeManagement.Interfaces | The 10-file timer implementation (`ValueTimer<TValue>` core, `FloatTimer`/`TickTimer`/`WallClockTimer`, value math, `SystemDateTimeProvider`, `TimerConsts`, the two factories) plus the inlined `MathHelpers`; exact 7-package implementation consumer (stub `IPublisherFactory`/`ISubscriptionFactory`, so no Delegates-impl edge). V1 broadcaster/subscription types retargeted to the accepted V2 contracts (behavior-preserving). |
| `HereticalSolutions.Synchronization.Time.Timers.Persistence` | Synchronization.Time.Timers.Interfaces | Plain, format-agnostic state DTOs (`FloatTimerDTO`/`TickTimerDTO`/`WallClockTimerDTO`) with the third-party Newtonsoft/ProtoBuf/CsvHelper format attributes stripped and deferred; exact 6-package consumer (full transitive closure) that also proves no format attribute is present. |


Rung 3 adds the Time and TimerManagers layers (rungs 1-3 COMPLETE; Option-A descriptor/enum relocation into Time.Interfaces disclosed):

| Package | Dependencies (all `0.1.0-alpha.1`) | Consumer |
|---|---|---|
| `HereticalSolutions.Synchronization.Time.Interfaces` | Synchronization.Interfaces, Time.Timers.Interfaces | `ITimeUpdater`, `ITickUpdater`, `TimeUpdaterDescriptor`, `TickUpdaterDescriptor`, `EFixedDeltaOverflowPolicy`; exact 6-package consumer. |
| `HereticalSolutions.Synchronization.Time` | Time.Interfaces, Synchronization.Interfaces, Time.Timers.Interfaces, Time.Timers, Delegates.Interfaces, LifetimeManagement.Interfaces, Logging.Interfaces, Logging | `TimeUpdater`, `TickUpdater`, `TimeUpdaterFactory` + inlined `MathHelpers`; exact 11-package consumer (stub factories; no Delegates-impl edge). |
| `HereticalSolutions.Synchronization.Time.TimerManagers.Interfaces` | Time.Interfaces, Time.Timers.Interfaces | `ITimerManager`, `ITimerHandle`; exact 7-package consumer. |
| `HereticalSolutions.Synchronization.Time.TimerManagers` | TimerManagers.Interfaces, Time.Interfaces, Time, Time.Timers.Interfaces, Time.Timers, ObjectPools.Interfaces, ObjectPools, Allocations.Interfaces, Allocations, Delegates.Interfaces, Logging.Interfaces, Logging, LifetimeManagement.Interfaces | `TimerManager`, `TimerHandle`, `TimerManagerFactory` (pool 128/128 via `GrowthRule.Custom`); exact 21-package consumer. |


DI rung: `HereticalSolutions.Synchronization.DI` registers `TimerFactory`, `TimeUpdaterFactory`, `TimerManagerFactory` over the accepted V2 contracts, resolving `IPublisherFactory`/`ISubscriptionFactory` from `DelegatesBinder` and `IPoolCoreFactory` from `ObjectPoolsBinder` (priority 20, module "Synchronization", no resolver args, `WallClockTimerFactory` not registered); exact 27-package DI consumer; the source's 4 V1 resolves dropped (Option-A-style rework per Delegates.DI #44 / ObjectPools.DI #39).
Synchronization is locally verified on `modules/Synchronization` but is not published by this PR. Rungs 1-3 + the DI rung import the 13 contracts + the 10 implementations + the 3 plain DTOs + the 13 Time/TimerManagers files + 8 fixtures + the DI binder (Option-A-style rework per #44/#39); only Persistence-format (the stripped third-party formats, licensed) and `.Unity` remain deferred to their own owner instructions, and no third-party serializer is introduced. The mandated V1 `Delegates.NonAlloc` surface is retargeted to the accepted V2 contracts (behavior-preserving; public timer API otherwise unchanged). `eng/release-manifest.py --verify`, `python3 eng/verify-module.py modules/Synchronization`, and the existing `verify-synchronization` step validate the current manifest (99 packages, 36 steps) and package contents. Generated packages remain ignored under `artifacts/`.

FSM (Wave C item 7, D-047) is locally verified on `modules/FSM` and is not published by this PR. Rung 1 is the BCL-only `HereticalSolutions.FSM.Interfaces` contracts package (the 7-file serializable data model — 3 DTOs incl. `GuardName`, 3 enums, `STransitionProgress`); rung 2 extends that package with the 6 transition/state/machine interfaces (its first first-party edges: `Delegates.Interfaces` and `Asynchronous`), adds the `HereticalSolutions.FSM` implementation package (7 files) and the `HereticalSolutions.FSM.Concurrent` decorator package (1 file), retargets the V1 `Delegates.NonAlloc` event surface to the accepted Delegates contracts behind an erased `ISubscribable` handle (with the V1 `NonAllocSubscribableBridge` and the redundant FSM-local `INonAllocSubscribableFactory` broadcast seam dropped — the accepted `IPublisherFactory` is injected directly), and lands the 58 behavior tests for 70 module tests; there is no DI binder (D-017). `eng/release-manifest.py --verify`, `python3 eng/verify-module.py modules/FSM`, and the `verify-fsm` step validate the current manifest (99 packages, 36 steps) and package contents. Generated packages remain ignored under `artifacts/`.

TypeConversion (D-051) is locally verified on `modules/TypeConversion` and is not published by this PR. The **interfaces-only prerequisite** imports the single BCL-only `ITypeConverter.cs` verbatim as one `HereticalSolutions.TypeConversion.Interfaces` package (`net10.0`, zero first-party and zero third-party dependencies) plus an authored 9-case contract-test project, riding a NEW root-shape `verify-typeconversion` step (no `depends_on`; the package's declared closure is itself). The TypeConversion implementation (`StringConverter` and the JSON/Persistence families) and TypeDatabases remain deferred to import-order item 14 because they consume unmigrated Persistence/Repositories; only the interface lands now, to unblock the PersistenceV3 core. `eng/release-manifest.py --verify`, `python3 eng/verify-module.py modules/TypeConversion`, and the `verify-typeconversion` step validate the current manifest (99 packages, 36 steps) and package contents. Generated packages remain ignored under `artifacts/`.

Persistence (Wave C item 10, D-052; the contracts package was promoted to its own module at D-074) is locally verified on `modules/Persistence` and is not published by this PR. The **core-only rework** lands three packages (the `HereticalSolutions.Persistence.Interfaces` contracts package now lives in its own module `modules/Persistence.Interfaces`):

| Package | Declared dependencies | Contents; consumer |
|---|---|---|
| `HereticalSolutions.Persistence.Codegen.Interfaces` | (none) | The persistence-variant marker `GenerateVariantsAttribute`; namespace `HereticalSolutions.Persistence.Codegen` preserved for generator type identity; exact 1-package self-contained consumer. |
| `HereticalSolutions.Persistence` | Persistence.Interfaces, Persistence.Codegen.Interfaces, Metadata.Interfaces, Metadata, Repositories, Repositories.Interfaces, Repositories.TypeExtensions, TypeConversion.Interfaces, Logging.Interfaces, Asynchronous, Builders | The hand-rolled sequential-binary default path, the 45 variant partials, the inlined `PersistencePathExtensions`, and the four INERT Zlib/LZ4/AES/RSA converters; exact 16-package implementation consumer. |
| `HereticalSolutions.Persistence.XML` | Persistence.Interfaces, Persistence, Logging.Interfaces, Asynchronous | BCL `System.Xml` whole-object format + builder extension + surrogates; exact 17-package consumer. |

Zero third-party dependency; the core enables no format/crypto defines and the XML package enables `XML_SUPPORT` only (Zlib/LZ4/AES/RSA land inert — `Ionic.Zlib`/`K4os` are unvendored and their converter defines stay off). All serializer backends, the DI binder, `PersistenceV3.Unity`/`.Unity.Editor`, and the two codegen-dependent fixtures defer. The D-074 module-boundary promotion moves `HereticalSolutions.Persistence.Interfaces` to its own module folder `modules/Persistence.Interfaces` (three packages remain here), verified by the NEW `verify-persistence-interfaces` step (`python3 eng/verify-module.py modules/Persistence.Interfaces`), which `verify-persistence` and `verify-repositories-persistence` now depend on. `eng/release-manifest.py --verify`, `python3 eng/verify-module.py modules/Persistence`, and `verify-persistence` validate the current manifest and package contents. **D-076 (2026-12-04)** re-introduces the V1/V2 generic medium `CachedVariableMedium<TVariable>` as ONE additive file into the already-merged `HereticalSolutions.Persistence` package (`Mediums/CachedVariableMedium.cs`, byte-identical to the pin; 0 D-015 strips; 0 D-049 rewrites), carved out of the module's broad `Persistence` exclusion by a NEW `v1v2Reintroduction` `migrationChanges` entry under explicit owner ruling — this is a V1/V2 re-introduction, NOT a routine V3 import, because `PersistenceV3` deliberately replaced the generic with the closed `CachedStringMedium`/`CachedBytesMedium`/`StringMedium`, and the deferred TypeConversion serializer+JSON half (D-075) holds a `CachedVariableMedium<TTarget>` where `TTarget` is a type parameter (plus a `CachedVariableMedium<string>`) that the all-closed V3 mediums cannot supply; no new package, edge, or workflow step results, the broad exclusion and the closed mediums are left intact (deliberate overlap recorded as a known limitation for a separate consolidation decision), construction is via the class's public `(ILogger)` ctor, and **32** authored `CachedVariableMediumTests` cover the round-trip, both cast arms, the reflection `op_Addition` append path (success + no-operator + ambiguous on both the generic and non-generic overloads), the type guard (incl. the null-logger fallback), and the full interface/member surface. Generated packages remain ignored under `artifacts/`.

Rung 1 of the D-041 ladder is locally verified on `modules/ObjectPools.Interfaces` but is not published by this PR. The package is self-contained apart from its five accepted interface-only dependencies; the ObjectPools implementation and decorators are later rungs. `eng/release-manifest.py --verify`, `python3 eng/verify-module.py modules/ObjectPools.Interfaces`, and full release preflight validate the current manifest and package contents. Generated packages remain ignored under `artifacts/`.

The three Readline packages are locally verified on `modules/Readline` but are not published by this PR. The interfaces package is proven to build without the core, and the core remains container-agnostic (D-005); only the optional `.DI` package references DI.Interfaces. `eng/release-manifest.py --verify`, `python3 eng/verify-module.py modules/Readline`, and full release preflight validate the current manifest and package contents. Generated packages remain ignored under `artifacts/`.

Splines (D-064) adds three packages (a NEW `modules/Splines` module folder, core plus an optional DI binder):

| Package | Dependencies (all `0.1.0-alpha.1`) | Consumer |
|---|---|---|
| `HereticalSolutions.Splines.Interfaces` | Math | The `ISpline`/`ISpline2D`/`ISplineFactory` contracts, the `SplineNode`/`SplineSample` data carriers, and the `ETangentMode`/`EPlane2D` enums; exact 2-package interface-only consumer |
| `HereticalSolutions.Splines` | Splines.Interfaces and Math | The `Spline`/`Spline2D` implementations, `SplineOps`, `SplineFactory`, the segment evaluator, the arc-length/frame tables, the closest-point query, and the BCL-only `Serialization/` DTOs and `SplineSerializer`; exact 3-package consumer |
| `HereticalSolutions.Splines.DI` | Splines, Splines.Interfaces, and DI.Interfaces | Optional `SplinesBinder` registering `SplineFactory` as the `ISplineFactory` singleton (`priority: 10`, `module: "Splines"`, single bind target); exact 5-package consumer |

The source-linked Math/DI files are replaced by references to the merged `HereticalSolutions.Math` and `HereticalSolutions.DI.Interfaces`, and the hand-written serialization stays dependency-free; the D-015 `DI.V2`→`DI` strip and two D-049 `///` rewrites are behaviour-preserving. The three packages target `net10.0` and introduce zero third-party. The 7 pinned `Splines.Tests` fixtures (38 tests; engine-free code, Editor-coupled asmdef) are rehosted into a normal NUnit `net10.0` project; `Splines.Unity` (UPM) is deferred. It rides a NEW `verify-splines` step (`depends_on: [verify-math, verify-di]`) and no other step changes. `eng/release-manifest.py --verify` (109 packages), `python3 eng/verify-module.py modules/Splines`, and full release preflight validate the current manifest and package contents. Generated packages remain ignored under `artifacts/`.

IK (D-065) adds three packages (a NEW `modules/IK` module folder, core plus an optional DI binder):

| Package | Dependencies (all `0.1.0-alpha.1`) | Consumer |
|---|---|---|
| `HereticalSolutions.IK.Interfaces` | Math | The `IIKSolver`/`IKSolverFactory`/`IIKJointDescription` contracts, the `IKChainState`/`IKGoal`/`IKJointConstraint`/`IKSolveSettings` data carriers, and the `EJointConstraintType` enum; exact 2-package interface-only consumer |
| `HereticalSolutions.IK` | IK.Interfaces and Math | The five `IIKSolver` implementations (`FabrikSolver`/`CcdSolver`/`DampedLeastSquaresSolver`/`GradientDescentSolver`/`TwoBoneSolver`) and the shared `ForwardKinematics`/`ConstraintProjection`/`IKRotationUtils`/`RotationGoal`; exact 3-package consumer |
| `HereticalSolutions.IK.DI` | IK, IK.Interfaces, and DI.Interfaces | Optional `IKBinder` registering `DefaultIKSolverFactory` as the `IKSolverFactory` singleton (`priority: 10`, `module: "IK"`, single bind target); exact 5-package consumer |

The source-linked Math/DI files are replaced by references to the merged `HereticalSolutions.Math` and `HereticalSolutions.DI.Interfaces`, and the `System.Numerics` surface is preserved exactly; the D-015 `.V2` strips (`IK.V2`→`IK`, `IKV2Binder`→`IKBinder`, `module: "IKV2"`→`"IK"`) and the D-049 doc/cref repairs are behaviour-preserving. The three packages target `net10.0` and introduce zero third-party. The 10 pinned `IKV2.Tests` files (90 tests; engine-free code, Editor-coupled asmdef) are rehosted imported-rewired into a normal NUnit `net10.0` project; the Unity integration test and `IKV2.Unity` (UPM) are deferred. The solver count is corrected to 5 (the source's README/MIGRATION claims of three/four are wrong). It rides a NEW `verify-ik` step (`depends_on: [verify-math, verify-di]`) and no other step changes. `eng/release-manifest.py --verify` (112 packages), `python3 eng/verify-module.py modules/IK`, and full release preflight validate the current manifest and package contents. Generated packages remain ignored under `artifacts/`.

UUID.Mapping (D-069) adds two packages (a NEW `modules/UUID.Mapping` module folder; binder-less — no DI package):

| Package | Dependencies (all `0.1.0-alpha.1`) | Consumer |
|---|---|---|
| `HereticalSolutions.UUID.Mapping.Interfaces` | None | The `IUUIDRegistry<TUUID>` contract (`HasUUID`/`HasPath`, `TryGetUUIDByPath`/`TryGetPathByUUID`, `TryAdd`, `TryModifyPath`/`TryModifyUUID`, the two `TryRemove` overloads, and the `AllUUIDs`/`AllPaths` enumeration properties); exact 1-package interface-only consumer |
| `HereticalSolutions.UUID.Mapping` | UUID.Mapping.Interfaces and Repositories.Interfaces | The `UUIDRegistry<TUUID>` pure delegating wrapper over `IOneToOneMap<string, TUUID>` (path = LEFT, uuid = RIGHT) plus the `[Serializable]` `AddressDescriptor` struct; exact 5-package consumer (`UUID.Mapping`, `UUID.Mapping.Interfaces`, `Repositories.Interfaces`, `Collections.Interfaces`, `LifetimeManagement.Interfaces`) |

The engine-free code lands byte-identical from the pinned blobs (unversioned, so no D-015 strip; 0 D-049 rewrites; 0 third-party), the impl's only first-party edge is the merged `IOneToOneMap` contract reached as a bare name through `using HereticalSolutions.Repositories;` (resolved to the `Repositories.Interfaces` package, NOT the impl/factory), and the source has no DI binder/factory so no `.DI` package is authored (D-017). 15 authored NUnit `net10.0` tests inject the real merged `DictionaryOneToOneMap` and pin the LEFT/RIGHT polarity per member; the module declares proper consumer cases (unlike the sibling `UUID.Generation`, whose empty-`consumerCases` gap is noted but not inherited), and is separate from `UUID.Generation` (`import-order.md:18`). It rides a NEW `verify-uuid-mapping` step (`depends_on: [verify-repositories-interfaces]`) and no other step changes. `eng/release-manifest.py --verify` (115 packages, 42 steps), `python3 eng/verify-module.py modules/UUID.Mapping`, and full release preflight validate the current manifest and package contents. Generated packages remain ignored under `artifacts/`. It unblocks the ObjectPools `Address` decorator family (recorded only; the V2 Address decorator references `OneToOneMap` 0 times).

Relations (D-071) adds two packages (a NEW `modules/Relations` module folder; binder-less — no DI package):

| Package | Dependencies (all `0.1.0-alpha.1`) | Consumer |
|---|---|---|
| `HereticalSolutions.Relations.Interfaces` | None | The `IReadOnlyDirectedNamedGraphNode<TContents>` read surface (`Contents`, `HasRelation`/`GetRelation`/`TryGetRelation`, `AllRelationKeys`/`AllRelationValues`, `RelationsReceived`), the `IDirectedNamedGraphNode<TContents>` mutation surface (`AddRelation`/`TryAddRelation`/`AddOrReplaceRelation`/`RemoveRelation`/`TryRemoveRelation`/`ReceiveRelation`/`AbandonRelation`), and the `RelationDTO<TContents>` descriptor (`Source` + `Key`); exact 1-package interface-only consumer |
| `HereticalSolutions.Relations` | Relations.Interfaces, Repositories.Interfaces, and LifetimeManagement.Interfaces | The `DirectedNamedGraphNode<TContents>` implementation: outgoing relations in an injected `IRepository<string, IReadOnlyDirectedNamedGraphNode<TContents>>`, incoming relations mirrored on each counterpart, and `ICleanuppable` teardown; exact 5-package consumer (`Relations`, `Relations.Interfaces`, `Repositories.Interfaces`, `Collections.Interfaces`, `LifetimeManagement.Interfaces`) |

`RelationDTO<TContents>` ships in the contracts package even though it is declared in the pinned implementation folder, because `IReadOnlyDirectedNamedGraphNode.RelationsReceived` exposes it — the merged precedent is `Synchronization.Time.Interfaces/TimeUpdaterDescriptor.cs`, a concrete descriptor placed in the `.Interfaces` package because an interface exposes it (D-026 forbids a contracts→impl reference). The engine-free code lands byte-identical from the pinned blobs (unversioned, so no D-015 strip; 0 D-049 rewrites), the implementation's only first-party edges are the merged `IRepository` contract and `ICleanuppable` reached as bare names through their `using`s (resolved to the `Repositories.Interfaces`/`LifetimeManagement.Interfaces` packages, the concretes referenced 0 times), and the source has no DI binder/factory so no `.DI` package is authored (D-017). The carried sharp edge (a counterpart callback casts to `DirectedNamedGraphNode<TContents>` before `?.`, so a foreign `IReadOnlyDirectedNamedGraphNode<T>` implementation throws `InvalidCastException` while a `null` value does not) lands byte-identical and is documented consumer-facing. 37 authored NUnit `net10.0` tests inject the real merged `RepositoryFactory`/`DictionaryRepository`. It rides a NEW `verify-relations` step (`depends_on: [verify-repositories-interfaces, verify-lifetime-management]`) and no other step changes. `eng/release-manifest.py --verify` (117 packages, 43 steps), `python3 eng/verify-module.py modules/Relations`, and full release preflight validate the current manifest and package contents. Generated packages remain ignored under `artifacts/`.

Hierarchy (D-072) adds four packages (a NEW `modules/Hierarchy` module folder; binder-less — no DI package):

| Package | Dependencies (all `0.1.0-alpha.1`) | Consumer |
|---|---|---|
| `HereticalSolutions.Hierarchy.Interfaces` | None | The `IHierarchyNode<TContents>`/`IReadOnlyHierarchyNode<TContents>`/`IHierarchySubject<TValue>` contracts; exact 1-package interface-only consumer |
| `HereticalSolutions.Hierarchy` | Hierarchy.Interfaces and LifetimeManagement.Interfaces | The `HierarchyNode<TContents>` implementation and `HierarchyFactory`; exact 3-package consumer |
| `HereticalSolutions.Hierarchy.Associative.Interfaces` | Repositories.Interfaces | The `IAssociativeHierarchyNode<TKey,TContents>`/`IReadOnlyAssociativeHierarchyNode<TKey,TContents>`/`IAssociativeHierarchySubject<TKey,TValue>` contracts (keyed children in a repository contract); exact 4-package interface-only consumer |
| `HereticalSolutions.Hierarchy.Associative` | Hierarchy.Associative.Interfaces, Repositories.Interfaces, and LifetimeManagement.Interfaces | The `AssociativeHierarchyNode<TKey,TContents>` implementation and `AssociativeHierarchyFactory`; exact 5-package consumer. A **D-042-style interface retarget** moves the factory's injected seam from the excluded generation-1 concrete `RepositoryFactory` (its namespace-collision referent; the merge landed only the generation-2 descendant with its generation suffix stripped) to the merged `IRepositoryFactory` contract (field/ctor public type delta) and drops the `Repositories` impl edge, so `src` is interface-only. |

The plain family is interface-only; the associative contracts are independent of the plain contracts; the engine-free code lands with 9 of 10 blobs byte-identical (one `targetSha256` moved by the retarget; source `sha256` unchanged), unversioned, 0 D-015 strips, 0 D-049 rewrites, 0 third-party in src. `HierarchyFactory.cs` is mostly dead commented text and lands verbatim, giving one documented inside-comment version-token exemption at `HierarchyFactory.cs:4` (the four packed `.nupkg`s carry 0 `.pdb` and 0 token); the tab indentation and the pinned `IReadOnlyHierarhyNode.cs` filename typo are preserved. 62 authored NUnit `net10.0` tests inject the real merged `RepositoryFactory`/`DictionaryRepository`. It rides a NEW `verify-hierarchy` step (`depends_on: [verify-repositories-interfaces, verify-repositories, verify-lifetime-management]`) and no other step changes. `eng/release-manifest.py --verify` (121 packages, 44 steps), `python3 eng/verify-module.py modules/Hierarchy`, and full release preflight validate the current manifest and package contents. Generated packages remain ignored under `artifacts/`.


TypeDatabases (D-073) adds two packages (a NEW `modules/TypeDatabases` module folder; binder-less — no DI package):

| Package | Dependencies (all `0.1.0-alpha.1`) | Consumer |
|---|---|---|
| `HereticalSolutions.TypeDatabases.Interfaces` | None | The `ITypeDatabase<TTypeID>` contract (`HasType`/`HasTypeID`, `TryGetIDByType`/`TryGetTypeByID`, `TryAdd`/`TryRemove`, and the `AllTypes`/`AllTypeIDs` enumeration properties); exact 1-package interface-only consumer |
| `HereticalSolutions.TypeDatabases` | TypeDatabases.Interfaces, Repositories.Interfaces, and Repositories | The `HashTypeDatabase` (`ITypeDatabase<int>`, keyed by a hash of the type's full name), the `FullNameTypeDatabase` (`ITypeDatabase<string>`, keyed by `Type.FullName`), the `TypeDatabaseFactory` that sweeps every type loaded in the current application domain, and the root-namespace `HereticalSolutions.TypeHelpers.GetAllTypesInAllAssemblies` helper; exact 9-package consumer (`TypeDatabases`, `TypeDatabases.Interfaces`, `Repositories`, `Repositories.Interfaces`, `Collections.Interfaces`, `LifetimeManagement.Interfaces`, `Stateful.Interfaces`, `Logging`, `Logging.Interfaces`) |

The contracts package is BCL-only. The implementation maps each type through an injected `IOneToOneMap<Type,int>`/`IOneToOneMap<Type,string>` and therefore takes a **disclosed, UNAVOIDABLE `HereticalSolutions.Repositories` implementation edge**: `TypeDatabaseFactory` constructor-injects the concrete `OneToOneMapFactory` (`modules/Repositories/src/HereticalSolutions.Repositories/Factories/OneToOneMapFactory.cs:7`), and no `IOneToOneMapFactory` contract exists in the merged product — authoring one would change the shipped public return type of `OneToOneMapFactory.BuildDictionaryOneToOneMap<TValue1,TValue2>()` (C# has no return-type covariance for interface implementation), so it is not a worker-level option. This contrasts with Hierarchy (D-072), whose `RepositoryFactory` retarget was possible because `IRepositoryFactory` already existed. `TypeHelpers` is a selective inline: its single retained method keeps the pinned body byte-identically (including the `try`/`catch`/`continue` shape that writes loader-exception messages to stdout via `Console.WriteLine`, carried as source behaviour and disclosed consumer-facing), lands in the root `HereticalSolutions` namespace so the byte-identical `TypeDatabaseFactory.cs` call site resolves by enclosing-namespace walk-up, and the pinned class summary (which wrongly called the class an extension-method provider) is corrected under D-049. The four imported files land byte-identical (tabs preserved, source `sha256` moved 0, 0 D-015 strips, 0 third-party, no `.DI` package per D-017). 35 authored NUnit `net10.0` tests inject the real merged `DictionaryOneToOneMap` (built by the real `OneToOneMapFactory`) and pin the round-trips, duplicate-left rejection, the deterministic right-side (hash) collision and its rollback, both-sides `TryRemove`, and the null-`FullName` behaviour of both databases. It rides a NEW `verify-typedatabases` step (`depends_on: [verify-repositories-interfaces, verify-repositories]`) and no other step changes. `eng/release-manifest.py --verify` (123 packages, 45 steps), `python3 eng/verify-module.py modules/TypeDatabases`, and full release preflight validate the current manifest and package contents. Generated packages remain ignored under `artifacts/`.
