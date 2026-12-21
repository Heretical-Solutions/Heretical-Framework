# HereticalSolutions.ObjectPools.Configurable.Interfaces

Engine-independent contracts for Heretical Framework configurable object pools.

## Package

- Package ID: `HereticalSolutions.ObjectPools.Configurable.Interfaces`
- Package version: `0.1.0-alpha.1` (initial pre-release; unpublished)
- Target frameworks: `net10.0`
- Runtime dependencies: `HereticalSolutions.Allocations.Interfaces` at `0.1.0-alpha.1`
- License: MIT

Contains the configurable pool contract surface: `IAllocationContextResizable<T>`,
the contract for resizing a container using an `IAllocationContext<T>` (allocation
descriptor, delegate, and callback) supplied at resize time instead of the pool's
own captured context. It does not contain the pool, factory, or builder
implementations (those live in `HereticalSolutions.ObjectPools.Configurable`),
the async configurable variant (`Object pools.Configurable.Async` and its
interfaces folder are separate deferred scopes), Unity integration, `.meta` files,
or asmdefs.

## Example

```csharp
using HereticalSolutions.Allocations;
using HereticalSolutions.ObjectPools;

// `pool` comes from the ObjectPools.Configurable implementation package.
IAllocationContextResizable<int> pool = ...;
IAllocationContext<int> growth = new AllocationContext<int>(
    new AllocationDescriptor
    {
        Rule = EAllocationAmountRule.ADD_PREDEFINED_AMOUNT,
        Amount = 4,
    },
    () => new object());

pool.Resize(growth);
```

## Scope

This package is the contracts boundary of the ObjectPools.Configurable family
(D-026/D-027): the source contracts folder
`Assets/Scripts/Framework/Object pools.Configurable.Interfaces/` is imported as
its own module. The source folder names use spaces; the target module, package,
and namespace identifiers use the product's dot convention
(`HereticalSolutions.ObjectPools.Configurable.Interfaces`, contract namespace
`HereticalSolutions.ObjectPools`). The source carries no generation suffix, so
the D-015 suffix removal is a no-op for identifiers; the only source identifier
transform is the `HereticalSolutions.Allocations.V2` using normalized to the
landed `HereticalSolutions.Allocations` namespace. Original identifiers remain
only in `sourcePath`/provenance (see the dossier). The implementation, the async
configurable sibling family, and the superseded V1 pool families are separate
migration candidates. There is no DI binder in the source contracts
(D-017 binder-less).