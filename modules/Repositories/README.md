# Heretical Solutions Repositories

Engine-independent repositories for engine-free .NET: a backing-agnostic key/value store contract (dictionary and B+ tree backings), a `Type`-keyed instance registry with strongly-typed generic sugar, and the factory contracts that build them. Nothing here depends on Unity, on a native runtime, or on a DI container.

## Packages

- `HereticalSolutions.Repositories.Interfaces`: `IReadOnlyRepository<TKey, TValue>`/`IRepository<TKey, TValue>`, `IReadOnlyInstanceRepository`/`IInstanceRepository`, and the `IRepositoryFactory`/`IBPlusTreeRepositoryFactory`/`IConcurrentRepositoryFactory` contracts. It depends on Collections.Interfaces (`IBPlusTreeMap` appears in `IBPlusTreeRepositoryFactory`'s provided-backing overload) and LifetimeManagement.Interfaces (`ICleanuppable`/`IDisposable` lifecycle bases) at `0.1.0-alpha.1`.
- `HereticalSolutions.Repositories`: `DictionaryRepository<TKey, TValue>`, `BPlusTreeRepository<TKey, TValue>`, `DictionaryInstanceRepository`, `RepositoryFactory`, and `BPlusTreeRepositoryFactory`. It depends on Repositories.Interfaces, Collections.Interfaces, LifetimeManagement.Interfaces, Stateful.Interfaces (`IGenericClonable<T>`), and Logging at `0.1.0-alpha.1`.
- `HereticalSolutions.Repositories.Async.Interfaces`: `IAsyncReadOnlyRepository<TKey, TValue>`/`IAsyncRepository<TKey, TValue>`, `IAsyncReadOnlyInstanceRepository`/`IAsyncInstanceRepository`, and `IAsyncRepositoryFactory`. It depends only on LifetimeManagement.Interfaces (`ICleanuppable`/`IDisposable` lifecycle bases) at `0.1.0-alpha.1` and references no core repository type.
- `HereticalSolutions.Repositories.Async`: `AsyncRepository<TKey, TValue>`, `AsyncDictionaryInstanceRepository`, and `AsyncRepositoryFactory` — in-memory async adapters that complete synchronously, honour the cancellation token before each operation, and delegate lifetime to the wrapped synchronous repository. It depends on Repositories.Async.Interfaces, Repositories.Interfaces, and Repositories at `0.1.0-alpha.1`.
- `HereticalSolutions.Repositories.Concurrent`: `ConcurrentRepository<TKey, TValue>`, `ConcurrentDictionaryInstanceRepository`, and `ConcurrentRepositoryFactory` — per-instance lock-guarded wrappers over any synchronous backing. It depends on Repositories.Interfaces, Repositories, and LifetimeManagement.Interfaces at `0.1.0-alpha.1`. The factory keeps the base `HereticalSolutions.Repositories.Factories` namespace because it implements `IConcurrentRepositoryFactory` from the core contracts.
- `HereticalSolutions.Repositories.TypeExtensions`: `RepositoryTypeExtensions` — `Type`-key probes over `IReadOnlyRepository<Type, TValue>` (exact type, generic type definition, interfaces, then base types; first hit wins). It depends only on Repositories.Interfaces at `0.1.0-alpha.1`.
- `HereticalSolutions.Repositories.DI`: the optional `RepositoriesBinder` registering `RepositoryFactory`/`IRepositoryFactory` through the accepted DI contracts. It depends on Repositories, Repositories.Interfaces, and DI.Interfaces at `0.1.0-alpha.1`.

All packages target `net10.0`; tests target `net10.0`. The packages are independent of the Unity source repository and contain no `.meta` or asmdef files. Source `HereticalSolutions.Repositories.V2` namespaces are normalized to the accepted unversioned `HereticalSolutions.Repositories` namespace (and the `.Async`, `.Async.Factories`, `.Concurrent`, `.TypeExtensions`, and base `.Factories` sub-namespaces), and the `.Interfaces` packages keep the base/contract namespace, matching the merged Collections convention.

The B+ tree backing consumes the accepted `HereticalSolutions.Collections.Interfaces` contracts only. `BPlusTreeRepositoryFactory` injects `ICollectionFactory`, not a concrete collection factory, so the implementation package never references the Collections implementation package and pulls in no pooling, allocation, or storage machinery of its own.

## Behavior contracts

- `IRepository<TKey, TValue>` normalizes CRUD across backings: `Add` throws `ArgumentException` on a duplicate key, `Update`/`Remove`/`Get`/the indexer getter throw `KeyNotFoundException` on an absent key, `TryAdd`/`TryUpdate`/`TryRemove`/`TryGet` report absence with `false`, and `AddOrUpdate`/the indexer setter upsert. The B+ tree backing guards every write with a search or remove first because the underlying tree's `Insert` does not deduplicate keys, so its semantics are identical to the dictionary backing.
- `IReadOnlyRepository<TKey, TValue>` is the portable read surface (`Has`/`Get`/`TryGet`); `Count`/`Keys`/`Values` are permitted to throw `NotSupportedException` on non-in-memory backings. `Keys`/`Values` are lazy live views with no ordering promise — the B+ tree backing enumerates in ascending key order as an implementation property.
- `IInstanceRepository` keys by **exact** `Type`; registering under an interface or base type requires passing that `Type` explicitly, and lookup by interface/base type is what the `HereticalSolutions.Repositories.TypeExtensions` helper is for. Values are stored as `object`, so value types box.
- `Cleanup()` and `Dispose()` cascade into contained values that are `ICleanuppable`/`IDisposable` and then clear the repository; keys are never cascaded. Do not store values whose lifetime is managed elsewhere.
- `RepositoryFactory` and `BPlusTreeRepositoryFactory` take an optional `ILoggerResolver` used only to format exception messages on throwing paths; happy-path reads and writes never log, and a null resolver keeps the exact message text.
- Shallow clones (`IGenericClonable<IRepository<…>>`/`IGenericClonable<IReadOnlyRepository<…>>`/`IGenericClonable<IInstanceRepository>`) copy the mapping into a fresh backing store and do not clone values.

## Deferred scope

- `RepositoriesV2.Persistence` (`RepositoryVisitor`) is separate: it aliases `HereticalSolutions.Persistence.V3` contracts, and Persistence is unmigrated. Neither Persistence nor Persistence.Interfaces is pulled forward.
- No DI binder is provided for the `Async`, `Concurrent`, or `TypeExtensions` satellites; none exists in source, and inventing one would not add a composition surface (D-017). A binder would be a later DI rung if a real surface appears.
- The V1 `Repositories`/`Repositories.Interfaces`/`Repositories.Concurrent`/`Repositories.Type extensions` families remain parked legacy and are not imported (D-007).

## Verification

From the Framework repository root:

```bash
python3 eng/verify-module.py modules/Repositories
```

The verifier performs locked restore, both-TFM Release builds, NUnit tests, package/provenance inspection, and isolated interface-only, implementation, async-contract, async-implementation, concurrent, type-extension, and DI consumers using only local packages. See `docs/migration/modules/repositories-verification.md` for actual results and `docs/migration/modules/repositories.md` for the approved migration scope. Unity/UPM, live CI, publication, and real-feed verification are not included.
