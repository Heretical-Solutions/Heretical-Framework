# HereticalSolutions.Allocations

Engine-independent allocation descriptors, contexts, callback/factory helpers, and synchronous/Async delegate adapters for Heretical Framework.

## Packages

| Package | Purpose | Dependencies |
|---|---|---|
| `HereticalSolutions.Allocations.Interfaces` | Allocation descriptors, rules, and synchronous callback/context contracts | None |
| `HereticalSolutions.Allocations` | Synchronous contexts, callbacks, factories, and allocation delegates | Allocations.Interfaces |
| `HereticalSolutions.Allocations.Async.Interfaces` | Async callback and context contracts | Allocations.Interfaces and Asynchronous |
| `HereticalSolutions.Allocations.Async` | Async contexts, callbacks, factories, and delegates | Allocations.Interfaces, Allocations.Async.Interfaces, and Asynchronous |

All four are version `0.1.0-alpha.1`, target `net10.0`, and have no third-party runtime dependencies. Asynchronous transitively supplies Logging.Interfaces. Packages are unpublished pre-release candidates.

## Naming and scope

The source `AllocationsV2` family maps to the unversioned target module `Allocations`. Target namespaces and package/assembly IDs remove the `.V2` generation segment. Original source paths/hashes and transformed target hashes are recorded in `migration.json`.

The module preserves the current `AllocationDescriptor`/`AllocationContext` behavior and includes all 52 source tests. V1 allocation modules, Unity/Zenject adapters, `.meta` files, asmdefs, and the discarded `Core` assembly are excluded.

## Verification

```sh
eng/verify-allocations.sh
```

The command validates prerequisites, builds all four packages, runs 52 tests, inspects package contents/dependencies/provenance, and executes synchronous, Async interface-only, and Async implementation consumers with exact dependency closures.

See the [module dossier](../../docs/migration/modules/allocations.md) and [verification evidence](../../docs/migration/modules/allocations-verification.md).
