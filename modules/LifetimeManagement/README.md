# HereticalSolutions.LifetimeManagement

Engine-independent lifetime contracts, state machines, hierarchical synchronization, and factories.

## Packages

| Package | Contents | Dependencies |
|---|---|---|
| `HereticalSolutions.LifetimeManagement.Interfaces` | Lifecycle/synchronization contracts and `ESynchronizationFlags` | None |
| `HereticalSolutions.LifetimeManagement` | `Lifetime`, `HierarchicalLifetime`, constants, and `LifetimeFactory` | LifetimeManagement.Interfaces |

Both are version `0.1.0-alpha.1`, target `net10.0`, and have no third-party runtime dependencies.

## Example

```csharp
using HereticalSolutions.LifetimeManagement;
using HereticalSolutions.LifetimeManagement.Factories;

var parent = LifetimeFactory.BuildLifetime();
var child = LifetimeFactory.BuildHierarchicalLifetime(parent);
parent.Initialize(); // Synchronized child initializes too.
child.Detach();      // Subsequent parent teardown no longer tears down child.
```

Cleanup and teardown always propagate while attached; setup and initialize honor their respective synchronization flags. No DI binder is required for these simple lifetime classes and static factories.

## Scope

The V1-dependent NonAlloc family, Unity/NaughtyAttributes integration, and TODO variants are excluded. This package contains no `.meta`, asmdef, Unity, pool, delegate, or hierarchy-framework dependencies.

## Verification

```sh
eng/verify-lifetime-management.sh
```

Builds both packages, runs focused lifecycle/hierarchy tests, inspects package/provenance data, and validates interface-only and hierarchical-lifetime consumers with exact dependency closures.

See the [module dossier](../../docs/migration/modules/lifetime-management.md) and [verification evidence](../../docs/migration/modules/lifetime-management-verification.md).
