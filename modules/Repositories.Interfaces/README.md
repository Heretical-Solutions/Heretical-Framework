# HereticalSolutions.Repositories.Interfaces

Engine-independent repository contracts for Heretical Framework.

## Package

- Package ID: `HereticalSolutions.Repositories.Interfaces`
- Package version: `0.1.0-alpha.1` (initial pre-release; unpublished)
- Target frameworks: `net10.0`
- Runtime dependencies: `HereticalSolutions.Collections.Interfaces`, `HereticalSolutions.LifetimeManagement.Interfaces`
- License: MIT

Contains the backing-agnostic `IReadOnlyRepository<TKey, TValue>`/`IRepository<TKey, TValue>` contracts, the `Type`-keyed `IReadOnlyInstanceRepository`/`IInstanceRepository` registry contracts, and the `IRepositoryFactory`/`IBPlusTreeRepositoryFactory`/`IConcurrentRepositoryFactory` factory contracts. It does not contain repository implementations, async/concurrent/type-extension satellites, DI composition, Unity integration, `.meta` files, asmdefs, or the discarded `Core` assembly.

`IRepository<TKey, TValue>` extends the read-only surface with the mutable CRUD members and the `ICleanuppable`/`IDisposable` lifecycle bases; `IBPlusTreeRepositoryFactory`'s provided-backing overload exposes `HereticalSolutions.Collections.IBPlusTreeMap<TKey, TValue>`, which is why this package depends on `HereticalSolutions.Collections.Interfaces`.

This package is the module-boundary promotion of the contracts previously packaged inside `modules/Repositories`; the implementation, async, concurrent, type-extension, and DI packages remain in the `HereticalSolutions.Repositories` module and depend on this contract package.

## Example

```csharp
using HereticalSolutions.Repositories;

// Implementation factories arrive in the HereticalSolutions.Repositories package.
IReadOnlyRepository<string, int> view = /* a repository */;
if (view.TryGet("key", out int value))
{
    // ...
}
```

## Scope

The `.Interfaces` package keeps the base `HereticalSolutions.Repositories` / `HereticalSolutions.Repositories.Factories` namespaces, matching the merged Collections convention where a `.Interfaces` package keeps the contract namespace.

## Verification

Run from the product repository root:

```sh
python3 eng/verify-module.py modules/Repositories.Interfaces
```

Builds both target frameworks, runs the authored contract tests, inspects package/provenance, and compiles a contracts-only consumer with the exact declared closure.

See the [module dossier](../../docs/migration/modules/repositories-interfaces.md) and [verification evidence](../../docs/migration/modules/repositories-interfaces-verification.md).
