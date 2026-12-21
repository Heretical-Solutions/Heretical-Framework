# HereticalSolutions.ObjectPools.Configurable

Engine-independent configurable object pools: allocation-context-driven
containers that grow on empty pops through a caller-supplied allocation policy.

## Package

- `HereticalSolutions.ObjectPools.Configurable`: the four configurable pools —
  `ConfigurableStackPool<T>`, `ConfigurableQueuePool<T>`,
  `ConfigurableLinkedListPool<T>`, `ConfigurablePackedArrayPool<T>` — plus their
  four factories (`ConfigurableStackPoolFactory`, `ConfigurableQueuePoolFactory`,
  `ConfigurablePackedArrayPoolFactory`, `ConfigurableLinkedListPoolFactory`).
  Every pool implements `IPool<T>`, `IResizable`,
  `IAllocationContextResizable<T>`, `ICleanuppable`, and `IDisposable`: an empty
  `Pop()` grows the container through the pool's captured additional-allocation
  context, `Resize(IAllocationContext<T>)` grows it through a caller-supplied
  context, `Cleanup()`/`Dispose()` cascade to elements implementing the
  respective contract, and `TryPop(out T)` retrieves without throwing or
  growing. It depends on `HereticalSolutions.ObjectPools.Configurable.Interfaces`,
  `HereticalSolutions.ObjectPools.Interfaces`, `HereticalSolutions.Allocations`,
  `HereticalSolutions.Allocations.Interfaces`,
  `HereticalSolutions.LifetimeManagement.Interfaces`, and
  `HereticalSolutions.Logging.Interfaces` at `0.1.0-alpha.1`.

The package targets `net10.0`; tests target `net10.0`. It is independent of the
Unity source repository and contains no `.meta` or asmdef files.

## Example

```csharp
using HereticalSolutions.Allocations;
using HereticalSolutions.ObjectPools.Configurable.Factories;

var factory = new ConfigurableStackPoolFactory(loggerResolver);
var pool = factory.BuildConfigurableStackPool<int>(
    new AllocationContext<int>(
        new AllocationDescriptor { Rule = EAllocationAmountRule.ADD_PREDEFINED_AMOUNT, Amount = 8 },
        () => new int()),
    new AllocationContext<int>(
        new AllocationDescriptor { Rule = EAllocationAmountRule.DOUBLE_AMOUNT, Amount = 0 },
        () => new int()));

int element = pool.Pop();   // grows by doubling when empty
pool.Push(element);
```

## Migration notes

- Source folder names use spaces (`Object pools.Configurable`); target
  identifiers use the product's dot convention. The source carries no generation
  suffix, so the D-015 suffix removal is a no-op for identifiers; the only
  source identifier transform in the imported files is the
  `HereticalSolutions.Allocations.V2` using normalized to the landed
  `HereticalSolutions.Allocations` namespace (D-015). Original identifiers
  remain only in `sourcePath`/provenance (see the dossier).
- `Builders/ConfigurablePoolBuilder.cs` is NOT imported: it extends the
  superseded V1 `PoolBuilder<T>`/`PoolBuilderContext<T>` build pipeline
  (`Object pools/Builders/`), which D-007 excludes and which has no landed
  counterpart (the product builder is `ObjectPoolBuilder<T>` over
  `PoolCoreFactory`). Its four extension methods merely select among the four
  landed factories, and the family's known consumers (the Delegates.NonAlloc
  factories) use the factories directly. The file remains available at the pin
  for a future builder-pipeline decision.
- The landed `IPool<T>` contract (ObjectPools.Interfaces) declares
  `TryPop(out T)` — retrieve without throwing and without growing — which the
  V1-era configurable pools predate. Each pool implements it minimally against
  its own container (`Stack.TryPop`, queue/list peek-then-take, packed-array
  index guard) with no behavior change to `Pop()`/`Push()`.
- No `unsafe`, P/Invoke, native, or Unity code exists in any imported file;
  `AllowUnsafeBlocks` is not enabled. Zero third-party dependencies.

## Deferred scope

- `Object pools.Configurable.Async` and `Object pools.Configurable.Async.Interfaces`
  (the async configurable siblings) are separate deferred scopes.
- `Builders/ConfigurablePoolBuilder.cs` (see above) defers with any future
  V1-builder-pipeline decision.

## Verification

From the Framework repository root:

```bash
python3 eng/verify-module.py modules/ObjectPools.Configurable.Interfaces
python3 eng/verify-module.py modules/ObjectPools.Configurable
```

The verifier performs locked restore, Release builds, NUnit tests, package/provenance
inspection, and isolated consumers using only local packages. Unity/UPM, live CI,
publication, and real-feed verification are not included.