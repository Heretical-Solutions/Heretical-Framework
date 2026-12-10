# Heretical Solutions Collections

Engine-independent collections for engine-free .NET: a pooled-node B+ tree set and map with allocation-free struct enumerators, and a bounded circular buffer. The implementation builds its nodes through the accepted `HereticalSolutions.ObjectPools.Interfaces` `IPool<T>` contract and depends on `HereticalSolutions.LifetimeManagement.Interfaces` for `ICleanuppable`; no logging, allocations, DI, native, or third-party runtime dependency is required.

## Packages

- `HereticalSolutions.Collections.Interfaces`: `IBPlusTree<T>`/`IBPlusTreeMap<TKey, TValue>` and their `BPlusTreeEnumerable<T>`/`BPlusTreeMapKeyEnumerable<TKey, TValue>`/`BPlusTreeMapValueEnumerable<TKey, TValue>` struct enumerators, the `BPlusTreeNode<T>`/`BPlusTreeMapNode<TKey, TValue>` pooled node types, `ICircularBuffer<T>`, and `ICollectionFactory`. It depends on LifetimeManagement.Interfaces at `0.1.0-alpha.1`.
- `HereticalSolutions.Collections`: `BPlusTree<T>`, `BPlusTreeMap<TKey, TValue>`, and `CircularBuffer<T>`. It depends on Collections.Interfaces, LifetimeManagement.Interfaces, and ObjectPools.Interfaces at `0.1.0-alpha.1`.

Both packages target `net10.0`; tests target `net10.0`. The packages are independent of the Unity source repository and contain no `.meta` or asmdef files. Source `HereticalSolutions.Collections.V2` namespaces are normalized to the accepted unversioned `HereticalSolutions.Collections` namespace. The source node types live in the contracts package because the source `CollectionsV2.Interfaces` folder had no assembly boundary and its struct enumerators expose the concrete node types in their public signatures; the nodes are therefore de-facto contract surface (D-041 rung 2).

## Behavior contracts

- `BPlusTree<T>` and `BPlusTreeMap<TKey, TValue>` are pooled-node B+ trees. Every structural operation takes nodes from the injected `IPool<T>` and returns freed nodes on merge and clear, so steady-state insert/remove/enumerate allocate nothing beyond the pool's own growth. Enumeration (`All`/`AllKeys`/`AllValues`) is a struct enumerable that walks the leaf chain without allocating.
- The trees deduplicate only through `TryInsert`. `BPlusTree<T>.Insert` keeps duplicates; `BPlusTreeMap<TKey, TValue>.TryInsert` keeps the original value and reports `false` for a present key. An injected `IComparer<T>` (defaulting to `Comparer<T>.Default`) fixes ordering; enumeration follows that ordering.
- `BPlusTreeMap<TKey, TValue>` pins each value to its key across splits, merges, and borrows.
- `CircularBuffer<T>` is a bounded, single-threaded ring over a caller-supplied array. It never grows; `TryProduce` reports `false` when full, `TryConsume` reports `false` when empty, and vacated slots are cleared so consumed references are not retained.

## Deferred scope (D-041)

- `CollectionFactory` (the source factory that wires a concrete V1 configurable stack pool) arrives at rung 3, where it is rewired onto `IPoolCoreFactory` and `PoolPolicy`. Its pure contract `ICollectionFactory` ships here.
- The DI binder arrives at rung 4; no placeholder binder is provided (D-017).
- The `Concurrent` and `Unmanaged` satellites and their test fixtures are separate, unmigrated scopes.

## Verification

From the Framework repository root:

```bash
python3 eng/verify-module.py modules/Collections
```

The verifier performs locked restore, both-TFM Release builds, NUnit tests, package/provenance inspection, and isolated interface-only and implementation consumers using only local packages. See `docs/migration/modules/collections-verification.md` for actual results and `docs/migration/modules/collections.md` for the approved migration scope. Unity/UPM, live CI, publication, and real-feed verification are not included.
