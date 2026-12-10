# HereticalSolutions.Bags

Engine-independent linked-list bags, node-pooled bags, concurrent guards, async adapters, and DI binding.

## Packages

| Package | Contents | First-party dependencies |
|---|---|---|
| `HereticalSolutions.Bags.Interfaces` | Bag and factory contracts | LifetimeManagement.Interfaces |
| `HereticalSolutions.Bags` | Plain linked-list bag and factory | Bags.Interfaces, LifetimeManagement.Interfaces |
| `HereticalSolutions.Bags.NonAlloc` | Per-bag node-pooled linked-list bag and factory | Bags.Interfaces, Allocations.Interfaces, LifetimeManagement.Interfaces |
| `HereticalSolutions.Bags.Concurrent` | Lock-guarded bag and factory | Bags, Bags.Interfaces, Bags.NonAlloc, LifetimeManagement.Interfaces |
| `HereticalSolutions.Bags.Async.Interfaces` | Async bag and factory contracts | Bags.Interfaces, LifetimeManagement.Interfaces |
| `HereticalSolutions.Bags.Async` | In-memory async bag and factory | Bags, Bags.Interfaces, Bags.NonAlloc, Bags.Async.Interfaces, LifetimeManagement.Interfaces |
| `HereticalSolutions.Bags.DI` | Bags binder | Bags, Bags.Interfaces, DI.Interfaces |

All packages are version `0.1.0-alpha.1`, target `net10.0`, and have no third-party runtime dependencies.

## Example

```csharp
using HereticalSolutions.Bags.Factories;

IBag<int> bag = new BagFactory().BuildLinkedListBag<int>();
bag.Push(42);
bag.Pop(42);

IBag<int> pooled = new NonAllocBagFactory()
    .BuildNonAllocLinkedListBag<int>();
```

`NonAllocBagFactory` uses a per-bag internal stack node pool. Removed nodes are reset before recycling, and independent bags never share nodes. The V1 general object-pool framework is not required.

## Scope and migration

Source `BagsV2` maps to unversioned target `Bags` and `HereticalSolutions.Bags[.Async|.Concurrent|.DI]`. V1 ObjectPools and its configurable factories are replaced inside NonAlloc rather than imported. `BagsV2Binder` becomes `BagsBinder` and uses the accepted DI abstraction. Source `.Interfaces` and implementation packages remain separate.

## Verification

```sh
eng/verify-bags.sh
```

Builds all seven packages, runs 37 source tests plus a DI binder regression, inspects package/provenance, and validates interfaces, plain, NonAlloc, concurrent, async interface/implementation, and DI consumers with exact dependency closures.

See the [module dossier](../../docs/migration/modules/bags.md) and [verification evidence](../../docs/migration/modules/bags-verification.md).
