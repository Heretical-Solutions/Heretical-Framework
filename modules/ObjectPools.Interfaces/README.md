# HereticalSolutions.ObjectPools.Interfaces

Engine-independent contracts for Heretical Framework object pools.

## Package

- Package ID: `HereticalSolutions.ObjectPools.Interfaces`
- Package version: `0.1.0-alpha.1` (initial pre-release; unpublished)
- Target frameworks: `net10.0`
- Runtime dependencies: `HereticalSolutions.Allocations.Async.Interfaces`, `HereticalSolutions.Allocations.Interfaces`, `HereticalSolutions.Asynchronous`, `HereticalSolutions.Logging.Interfaces`, `HereticalSolutions.Metadata.Interfaces`
- License: MIT

Contains the `IPool<T>`/`IAsyncPool<T>` surfaces, resizable/lease/storage/synchronization contracts and internal lease surfaces, the pool policy model (`PoolPolicy`, `PoolPolicyBuilder`, `GrowthRule`, `AllocationAmount`, and the policy enums), factory contracts, pop-argument helpers, and the pool exception hierarchy. It does not contain pool implementations, decorators, Collections, DI composition, Unity integration, `.meta` files, asmdefs, or the discarded `Core` assembly.

This package is rung 1 of the ObjectPools/Collections ladder (decision D-041). `HereticalSolutions.Collections` consumes `IPool<T>` at rung 2, the ObjectPools implementation and its `Lease/` files follow at rung 3, and binder composition is deferred to `HereticalSolutions.ObjectPools.DI` at rung 5.

## Example

```csharp
using HereticalSolutions.ObjectPools;

var policy = new PoolPolicyBuilder()
    .WithInitialPopulation(AllocationAmount.Fixed(4))
    .WithGrowth(GrowthRule.Double())
    .Build();

// Pool implementations arrive in the ObjectPools implementation package (rung 3).
```

## Scope

The source namespace `HereticalSolutions.ObjectPools.V2` is normalized to `HereticalSolutions.ObjectPools` (D-015); original `V2` names remain only in `sourcePath`/provenance. The excluded V1 metadata contract `IStronglyTypedMetadata` is replaced by the accepted `IMetadata` contract per D-030. `Policy/PoolPolicyBuilder.cs` remains part of this contracts assembly as authored.

## Verification

Run from the product repository root:

```sh
python3 eng/verify-module.py modules/ObjectPools.Interfaces
```

Builds both target frameworks, runs the authored contract tests, inspects package/provenance, and compiles an interface-only consumer with the exact declared closure and no pool implementation package.

See the [module dossier](../../docs/migration/modules/objectpools-interfaces.md) and [verification evidence](../../docs/migration/modules/objectpools-interfaces-verification.md).
