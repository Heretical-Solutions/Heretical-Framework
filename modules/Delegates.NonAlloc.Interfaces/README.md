# HereticalSolutions.Delegates.NonAlloc.Interfaces

Engine-independent non-allocating delegate contracts for the Heretical Framework.

## Package

- Package ID: `HereticalSolutions.Delegates.NonAlloc.Interfaces`
- Package version: `0.1.0-alpha.1` (initial pre-release; unpublished)
- Target frameworks: `net10.0`
- Runtime third-party dependencies: none
- First-party dependencies: none
- License: MIT

Contains the invokable wrapper contracts (`IInvokableNoArgs`,
`IInvokableSingleArg`, `IInvokableMultipleArgs`,
`IInvokableSingleArgGeneric<TValue>`), the non-allocating publisher contract
(`INonAllocSubscribable`), the subscription contract (`INonAllocSubscription`),
and the subscription activation/termination context contract
(`INonAllocSubscriptionContext<TInvokable>`).

The namespace `HereticalSolutions.Delegates.NonAlloc` is preserved verbatim
from the source (no generation suffix existed). The source folder carried no
XML documentation, so the contracts land byte-identically and ship without
`///` documentation.

> Note: the sibling `HereticalSolutions.Delegates.Interfaces` package declares
> same-shaped simple names (`IInvokableNoArgs`, `IInvokableSingleArg`) in the
> `HereticalSolutions.Delegates` namespace. The fully qualified names differ
> (`HereticalSolutions.Delegates.NonAlloc.*` vs `HereticalSolutions.Delegates.*`)
> and the packages never reference each other, but a consumer importing both
> namespaces must fully qualify the colliding simple names.

## Dependencies

None. The package is BCL-only (`System.Type`,
`System.Collections.Generic.IEnumerable<T>`, `object`, `bool`, `void`) and has
zero first-party, Unity, native, or third-party dependencies. It does not
contain the V1 `Delegates.NonAlloc` implementations, the NonAlloc satellite
families (`.Async`, `.Async.Interfaces`, `.Concurrent`), Unity integration,
`.meta` files, or asmdefs.

## Build and test

From the repository root, with the pinned SDK:

```bash
python3 eng/verify-module.py modules/Delegates.NonAlloc.Interfaces
```

This performs a locked restore, a Release build, the 11 contract tests, the
package pack/content inspection, provenance verification, and an
interface-only consumer whose exact closure is this package alone.