# HereticalSolutions.Builders

The engine-independent `ABuilder<TContext>` base class for Heretical Framework fluent builders.

## Package

- Package ID: `HereticalSolutions.Builders`
- Package version: `0.1.0-alpha.1` (initial pre-release; unpublished)
- Target frameworks: `net10.0`
- Runtime dependencies: none
- License: MIT

`ABuilder<TContext>` exposes the current context and a virtual `Cleanup()` method that resets it to `default`. Derived builders own their construction and lifecycle APIs.

There is no `.Interfaces` package: the source has no separate interface contract, only this abstract base class. No `.Abstractions` or `.Contracts` suffix is introduced.

## Example

```csharp
using HereticalSolutions.Builders;

public sealed class ExampleBuilder : ABuilder<string>
{
    public ExampleBuilder Configure(string value)
    {
        context = value;
        return this;
    }
}
```

## Scope

Downstream builders in ObjectPools, Persistence, Messaging, FSM, and other modules are owned by those modules and are not imported here. This package contains no Unity code, `.meta` files, asmdefs, or `Core` assembly.

## Verification

```sh
eng/verify-builders.sh
```

Builds both target frameworks, runs focused base-class tests, inspects package/provenance, and executes a clean package consumer with no runtime dependencies.

See the [module dossier](../../docs/migration/modules/builders.md) and [verification evidence](../../docs/migration/modules/builders-verification.md).
